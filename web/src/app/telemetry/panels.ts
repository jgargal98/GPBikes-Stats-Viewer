import { LapData } from './lap-data';

export type Series = Float32Array | Float64Array;

/** A chart of one channel, or of a series derived from a lap. */
export interface Panel {
  id: string;
  label: string;
  /** Channel shown as it is. */
  key?: string;
  /** Series derived from the lap; null when the lap lacks what it needs. */
  calc?: (lap: LapData) => Series | null;
  /** Fixed ends of the value axis; free when missing. */
  min?: number;
  max?: number;
  decimals: number;
  /** Holds states (gear): drawn as steps. */
  stepped?: boolean;
  /** Shows a difference between laps: its scale follows A and B, not the grey laps. */
  difference?: boolean;
  height: 'tall' | 'mid' | 'short';
}

/** A tab of charts. */
export interface PanelGroup {
  id: string;
  label: string;
  panels: Panel[];
  /** Shows the ECU settings and how long each aid acted above the charts. */
  ecuSummary?: boolean;
}

/** ECU bits of the plugin's ECU channel: which aid is acting. */
export const EcuBit = { tractionControl: 1, engineBrake: 2, antiWheelie: 4 } as const;

export const speedPanel: Panel = {
  id: 'speed',
  label: 'Speed km/h',
  key: 'speed',
  decimals: 0,
  height: 'tall',
};
export const deltaPanel: Panel = {
  id: 'delta',
  label: 'Delta s (B − A)',
  decimals: 3,
  difference: true,
  height: 'short',
};
export const speedDeltaPanel: Panel = {
  id: 'speed-delta',
  label: 'Speed delta km/h (A − B)',
  decimals: 1,
  difference: true,
  height: 'short',
};

/** The charts under speed and delta, by tab. Tabs and charts with no data are left out. */
export const groups: PanelGroup[] = [
  {
    id: 'riding',
    label: 'Riding',
    panels: [
      // What the rider asks: the throttle the engine gets also has the ECU's auto-blip on
      // downshifts and its cuts, which the electronics tab shows
      {
        id: 'thr',
        label: 'Throttle % (rider)',
        calc: riderThrottle,
        min: 0,
        max: 100,
        decimals: 0,
        height: 'mid',
      },
      { id: 'fb', label: 'Front brake bar', key: 'fb', min: 0, decimals: 1, height: 'mid' },
      { id: 'rb', label: 'Rear brake bar', key: 'rb', min: 0, decimals: 1, height: 'mid' },
      {
        id: 'gear',
        label: 'Gear',
        key: 'gear',
        min: 0,
        decimals: 0,
        stepped: true,
        height: 'short',
      },
    ],
  },
  {
    id: 'rider',
    label: 'Rider & chassis',
    panels: [
      { id: 'lean', label: 'Lean angle °', key: 'lean', decimals: 0, height: 'mid' },
      { id: 'steer', label: 'Steering °', key: 'steer', decimals: 1, height: 'mid' },
      { id: 'lat', label: 'Lateral G', key: 'lat', decimals: 2, height: 'mid' },
      { id: 'lon', label: 'Longitudinal G', key: 'lon', decimals: 2, height: 'mid' },
      {
        id: 'fsusp',
        label: 'Front suspension % of travel',
        key: 'fsusp',
        decimals: 0,
        height: 'mid',
      },
      {
        id: 'rsusp',
        label: 'Rear suspension % of travel',
        key: 'rsusp',
        decimals: 0,
        height: 'mid',
      },
      {
        id: 'pitch',
        label: 'Pitch ° (wheelie / stoppie)',
        key: 'pitch',
        decimals: 1,
        height: 'mid',
      },
    ],
  },
  // Each aid shown by what it does: how much throttle it takes away, and the rear wheel
  // slip both work around
  {
    id: 'electronics',
    label: 'Engine & electronics',
    ecuSummary: true,
    panels: [
      { id: 'rpm', label: 'Engine rpm', key: 'rpm', decimals: 0, height: 'mid' },
      // The game gives the clutch as 0 = fully engaged, so 100% is the lever fully pulled
      {
        id: 'clutch',
        label: 'Clutch % (0 = engaged)',
        key: 'clutch',
        min: 0,
        max: 100,
        decimals: 0,
        height: 'mid',
      },
      {
        id: 'tc-cut',
        label: 'Throttle taken by traction control %',
        calc: (l) => aidCut(l, EcuBit.tractionControl),
        min: 0,
        decimals: 0,
        height: 'mid',
      },
      {
        id: 'aw-cut',
        label: 'Throttle taken by anti-wheelie %',
        calc: (l) => aidCut(l, EcuBit.antiWheelie),
        min: 0,
        decimals: 0,
        height: 'mid',
      },
      {
        id: 'slip',
        label: 'Rear wheel slip % (+ spinning, − held back by engine braking)',
        calc: rearSlip,
        decimals: 1,
        height: 'mid',
      },
    ],
  },
  {
    id: 'tyres',
    label: 'Tyres & fuel',
    panels: [
      {
        id: 'tyre-front',
        label: 'Front tyre tread °C (average)',
        calc: (l) => average(l, 'tfl', 'tfm', 'tfr'),
        decimals: 0,
        height: 'mid',
      },
      {
        id: 'tyre-rear',
        label: 'Rear tyre tread °C (average)',
        calc: (l) => average(l, 'trl', 'trm', 'trr'),
        decimals: 0,
        height: 'mid',
      },
      { id: 'fuel', label: 'Fuel l', key: 'fuel', decimals: 2, height: 'mid' },
    ],
  },
];

const derived = new WeakMap<LapData, Map<string, Series | null>>();

/** A panel's series for a lap; null when the lap has no data for it (missing or all zero). */
export function seriesOf(panel: Panel, lap: LapData | null | undefined): Series | null {
  if (!lap) {
    return null;
  }
  let values: Series | null | undefined;
  if (panel.key) {
    values = lap.channels[panel.key];
  } else {
    // Derived series are worked out once per lap
    const cache = derived.get(lap) ?? new Map<string, Series | null>();
    derived.set(lap, cache);
    if (!cache.has(panel.id)) {
      cache.set(panel.id, panel.calc?.(lap) ?? null);
    }
    values = cache.get(panel.id);
  }
  return values?.some((v) => v !== 0) ? values : null;
}

/** Time gained or lost along the lap: B's time minus A's at each point. */
export function timeDelta(a: LapData, b: LapData): Float64Array {
  return Float64Array.from(a.time, (t, i) => b.time[i] - t);
}

/** A's speed minus B's at each point. */
export function speedDelta(a: LapData, b: LapData): Float64Array | null {
  const [sa, sb] = [a.channels['speed'], b.channels['speed']];
  return sa && sb ? Float64Array.from(sa, (v, i) => v - sb[i]) : null;
}

/** Seconds of the lap in which an ECU aid was acting. */
export function aidSeconds(lap: LapData, bit: number): number | null {
  const ecu = lap.channels['ecu'];
  if (!ecu) {
    return null;
  }
  let seconds = 0;
  for (let i = 0; i + 1 < lap.points; i++) {
    if (ecu[i] & bit) {
      seconds += lap.time[i + 1] - lap.time[i];
    }
  }
  return seconds;
}

/** Top and lowest speed, and the share of the lap at full throttle (98% or more). */
export function lapStats(
  lap: LapData,
): { top: number; lowest: number; fullThrottle: number } | null {
  const [speed, thr] = [lap.channels['speed'], lap.channels['thr']];
  if (!speed || !thr || lap.points === 0) {
    return null;
  }
  let [top, lowest, full] = [-Infinity, Infinity, 0];
  for (let i = 0; i < lap.points; i++) {
    top = Math.max(top, speed[i]);
    lowest = Math.min(lowest, speed[i]);
    full += thr[i] >= 98 ? 1 : 0;
  }
  return { top, lowest, fullThrottle: (full / lap.points) * 100 };
}

// The rider's throttle; the applied one for logs that lack it
function riderThrottle(lap: LapData): Series | null {
  return lap.channels['inthr'] ?? lap.channels['thr'] ?? null;
}

// Throttle asked minus applied, only where the given aid is acting, so quickshifter cuts
// on upshifts do not count as traction control
function aidCut(lap: LapData, bit: number): Series | null {
  const { inthr, thr, ecu } = lap.channels;
  if (!inthr || !thr || !ecu) {
    return null;
  }
  return Float64Array.from(inthr, (v, i) => (ecu[i] & bit ? Math.max(0, v - thr[i]) : 0));
}

// Clamped to ±50%: a crash sends it far off and would flatten the chart. Below 20 km/h
// the ratio means nothing.
function rearSlip(lap: LapData): Series | null {
  const { rw, speed } = lap.channels;
  if (!rw || !speed) {
    return null;
  }
  return Float64Array.from(rw, (w, i) =>
    speed[i] > 20 ? Math.max(-50, Math.min(50, ((w * 3.6 - speed[i]) / speed[i]) * 100)) : 0,
  );
}

function average(lap: LapData, a: string, b: string, c: string): Series | null {
  const [x, y, z] = [lap.channels[a], lap.channels[b], lap.channels[c]];
  return x && y && z ? Float64Array.from(x, (v, i) => (v + y[i] + z[i]) / 3) : null;
}
