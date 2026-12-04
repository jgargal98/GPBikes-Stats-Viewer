import { LapData } from '../lap-data';

/** A braking zone: where the front brake comes on and goes off, the slowest point, and where the throttle opens again. */
export interface BrakeZone {
  start: number;
  end: number;
  apex: number;
  /** Point where the throttle is back at 30%; -1 if it never is. */
  gas: number;
  entry: number;
  min: number;
  maxBrake: number;
}

/** A gear change, with quick sequences folded into the gear finally engaged. */
export interface ShiftPoint {
  i: number;
  gear: number;
  up: boolean;
}

/** Braking zones of a lap; a zone ends once the brake has stayed off for 40 m. */
export function brakeZones(lap: LapData): BrakeZone[] {
  const { fb, speed, thr } = lap.channels;
  if (!fb || !speed || !thr) {
    return [];
  }
  const n = fb.length;
  const peak = fb.reduce((m, v) => Math.max(m, v), 0);
  const on = Math.max(0.5, peak * 0.1);
  const gap = Math.round(40 / lap.step);
  const zones: BrakeZone[] = [];
  let i = 0;
  while (i < n) {
    if (fb[i] < on) {
      i++;
      continue;
    }
    const start = i;
    let [end, quiet] = [i, 0];
    while (i < n && quiet < gap) {
      if (fb[i] >= on) {
        [end, quiet] = [i, 0];
      } else {
        quiet++;
      }
      i++;
    }
    let apex = start;
    for (let k = start; k <= Math.min(n - 1, end + gap * 3); k++) {
      if (speed[k] < speed[apex]) {
        apex = k;
      }
    }
    let gas = -1;
    for (let k = apex; k < n; k++) {
      if (thr[k] >= 30) {
        gas = k;
        break;
      }
    }
    let maxBrake = 0;
    for (let k = start; k <= end; k++) {
      maxBrake = Math.max(maxBrake, fb[k]);
    }
    zones.push({ start, end, apex, gas, entry: speed[start], min: speed[apex], maxBrake });
  }
  return zones;
}

/** Each zone of lap A with lap B's nearest brake point within 150 m. */
export function pairZones(
  a: BrakeZone[],
  b: BrakeZone[],
  step: number,
): { a: BrakeZone; b: BrakeZone | null }[] {
  const limit = 150 / step;
  return a.map((za) => {
    let nearest: BrakeZone | null = null;
    for (const zb of b) {
      const d = Math.abs(zb.start - za.start);
      if (d < limit && (!nearest || d < Math.abs(nearest.start - za.start))) {
        nearest = zb;
      }
    }
    return { a: za, b: nearest };
  });
}

/** Gear changes; changes within 30 m of each other count as one, to the final gear. */
export function shiftPoints(lap: LapData): ShiftPoint[] {
  const gears = lap.channels['gear'];
  if (!gears) {
    return [];
  }
  const near = Math.round(30 / lap.step);
  const out: ShiftPoint[] = [];
  let previous = Math.round(gears[0]);
  for (let i = 1; i < gears.length; i++) {
    const gear = Math.round(gears[i]);
    if (gear === previous) {
      continue;
    }
    const last = out.at(-1);
    if (last && i - last.i <= near) {
      last.gear = gear;
    } else {
      out.push({ i, gear, up: gear > previous });
    }
    previous = gear;
  }
  return out.filter((s) => s.gear > 0);
}

/** Index of a lap's top speed. */
export function topIndex(lap: LapData): number {
  const speed = lap.channels['speed'];
  let top = 0;
  for (let i = 1; speed && i < speed.length; i++) {
    if (speed[i] > speed[top]) {
      top = i;
    }
  }
  return top;
}

const rampStops = ['#3b0f70', '#8c2981', '#de4968', '#fe9f6d', '#fcfdbf'];

/** Colour of a 0..1 value on the speed ramp, slow (dark purple) to fast (pale yellow). */
export function ramp(f: number): string {
  const x = Math.max(0, Math.min(1, f)) * (rampStops.length - 1);
  const i = Math.min(rampStops.length - 2, Math.floor(x));
  const t = x - i;
  const rgb = (c: string) => [1, 3, 5].map((k) => parseInt(c.slice(k, k + 2), 16));
  const [p, q] = [rgb(rampStops[i]), rgb(rampStops[i + 1])];
  return `rgb(${p.map((v, k) => Math.round(v + (q[k] - v) * t)).join(',')})`;
}

/** The ramp as a CSS gradient, for the legend. */
export const rampGradient = `linear-gradient(90deg, ${rampStops.join(', ')})`;
