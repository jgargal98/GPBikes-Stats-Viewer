import { TrackMapDto } from '../../api/types';
import { LapData } from '../lap-data';
import { timeDelta } from '../panels';
import { Zoom } from '../telemetry-state';
import { BrakeZone, brakeZones, pairZones, ramp, shiftPoints, topIndex } from './lap-marks';

/** What the map colours the lap by. */
export type MapMode = 'delta' | 'line' | 'brake' | 'speed' | 'gear';

/** Lap shown by the speed and gear views: A, B, or both against each other. */
export type MapLap = 'a' | 'b' | 'both';

/** Scale and shift of the enlarged map: screen = k * fitted + t. */
export interface MapTransform {
  k: number;
  tx: number;
  ty: number;
}

export const fitted: MapTransform = { k: 1, tx: 0, ty: 0 };

export interface Stroke {
  d: string;
  colour: string;
  width: number;
  /** Outside the zoomed stretch. */
  faded?: boolean;
}

export interface Label {
  x: number;
  y: number;
  text: string;
  colour: string;
  kind: 'sector' | 'gear' | 'zone' | 'axis';
}

export interface Mark {
  shape: 'diamond' | 'circle' | 'dot' | 'triangle';
  x: number;
  y: number;
  colour: string;
}

export interface Bar {
  x1: number;
  y1: number;
  x2: number;
  y2: number;
  kind: 'sector' | 'finish' | 'trap';
}

/** Everything the map draws, in screen coordinates. */
export interface MapScene {
  ribbon: { edge: string; sectors: string[]; width: number } | null;
  strokes: Stroke[];
  bars: Bar[];
  marks: Mark[];
  labels: Label[];
  /** Screen position of a point of lap A. */
  at: (i: number) => [number, number];
  /** Braking zones of A paired with B's, in brake view. */
  zones: { a: BrakeZone; b: BrakeZone | null }[];
  speedRange: [number, number] | null;
}

export interface SceneInput {
  map: TrackMapDto | undefined;
  a: LapData;
  b: LapData | undefined;
  mode: MapMode;
  lap: MapLap;
  zoom: Zoom;
  width: number;
  height: number;
  transform: MapTransform;
}

// How much faster or slower counts as level, and the gap at which the colour is full
const evenTime = 0.005;
const evenSpeed = 2;
const fullSpeedGap = 25;

/** The map of lap A (and B) for the view picked, fitted to the size given. */
export function mapScene(input: SceneInput): MapScene {
  const { map, a, b, zoom, width: w, height: h } = input;
  const mode = input.mode === 'delta' && !b ? 'speed' : input.mode;
  const lap = b ? input.lap : 'a';
  const n = a.points;
  const [ax, ay] = [a.channels['x'] ?? new Float32Array(n), a.channels['y'] ?? new Float32Array(n)];
  const [v0, v1] = zoom
    ? [clampIndex(Math.round(zoom[0] / a.step), n), clampIndex(Math.round(zoom[1] / a.step), n)]
    : [0, n - 1];
  const inView = (i: number) => !zoom || (i >= v0 && i <= v1);

  const project = projection(ax, ay, v0, v1, !!zoom, w, h, input.transform);
  const at = (i: number) => project(ax[clampIndex(i, n)], ay[clampIndex(i, n)]);
  const onScreen = ([x, y]: [number, number]) => x > -30 && x < w + 30 && y > -30 && y < h + 30;
  // Unit normal to the track, so A and B marks sit on either side of the line
  const normal = (i: number): [number, number] => {
    const [[px, py], [qx, qy]] = [at(i - 3), at(i + 3)];
    const l = Math.hypot(qx - px, qy - py) || 1;
    return [-(qy - py) / l, (qx - px) / l];
  };
  const clampX = (x: number, margin = 14) => Math.max(margin, Math.min(w - margin, x));
  const clampY = (y: number) => Math.max(14, Math.min(h - 6, y));

  const scene: MapScene = {
    ribbon: null,
    strokes: [],
    bars: [],
    marks: [],
    labels: [],
    at,
    zones: [],
    speedRange: null,
  };
  const boundaries = map?.sectorBoundaries ?? [0, 1];
  const centre = map && map.centreX.length === n ? map : null;
  const centreAt = (i: number) => (centre ? project(centre.centreX[i], centre.centreY[i]) : at(i));

  // The track as a band, each sector in alternating shades
  if (centre) {
    const band = (from: number, to: number) => path(from, to, 2, centreAt);
    const width = Math.max(3, 2 * centre.halfWidth * project.scale);
    scene.ribbon = {
      edge: band(0, n - 1),
      width,
      sectors: boundaries
        .slice(0, -1)
        .map((f, k) => band(Math.round(f * (n - 1)), Math.round(boundaries[k + 1] * (n - 1)))),
    };
  }

  // The laps themselves
  const zoomed = !!zoom;
  if (mode === 'line') {
    for (const [lapData, colour] of [
      [b, 'var(--b)'],
      [a, 'var(--a)'],
    ] as const) {
      if (lapData) {
        scene.strokes.push(...lapLine(lapData, project, colour, zoomed));
      }
    }
  } else {
    const shown = lap === 'b' && b ? b : a;
    const delta = b ? timeDelta(a, b) : null;
    const speeds = shown.channels['speed'];
    if (mode === 'speed' && lap !== 'both' && speeds) {
      scene.speedRange = [Math.min(...speeds), Math.max(...speeds)];
    }
    const seg = Math.max(1, Math.round((mode === 'delta' ? 50 : 10) / a.step));
    // Colour and width of the stretch from point i
    const style = (i: number): [string, number] => {
      if (mode === 'delta' && delta) {
        const gain = delta[i + seg] - delta[i];
        return [Math.abs(gain) < evenTime ? 'var(--even)' : gain > 0 ? 'var(--a)' : 'var(--b)', 4];
      }
      if (mode === 'speed' && lap === 'both' && b) {
        const dv = (a.channels['speed']?.[i] ?? 0) - (b.channels['speed']?.[i] ?? 0);
        const side = dv > 0 ? 'var(--a)' : 'var(--b)';
        return [
          Math.abs(dv) < evenSpeed ? 'var(--even)' : mix(Math.abs(dv) / fullSpeedGap, side),
          4,
        ];
      }
      if (mode === 'speed' && scene.speedRange && speeds) {
        const [low, high] = scene.speedRange;
        return [ramp((speeds[i] - low) / (high - low || 1)), 4];
      }
      return ['var(--track-line)', 6];
    };
    for (let i = 0; i + seg < n; i += seg) {
      const [colour, width] = style(i);
      scene.strokes.push({
        d: path(i, i + seg, 1, at),
        colour,
        width: zoomed ? width + 2 : width,
        faded: zoomed && (i + seg < v0 || i > v1),
      });
    }
  }

  if (mode === 'brake') {
    const [za, zb] = [brakeZones(a), b ? brakeZones(b) : []];
    scene.zones = pairZones(za, zb, a.step);
    const marks = (zones: BrakeZone[], colour: string, side: number) => {
      for (const z of zones.filter((z) => inView(z.start))) {
        scene.marks.push({
          shape: 'diamond',
          ...offset(at(z.start), normal(z.start), side * 9),
          colour,
        });
        if (z.gas >= 0 && inView(z.gas)) {
          scene.marks.push({
            shape: 'circle',
            ...offset(at(z.gas), normal(z.gas), side * 9),
            colour,
          });
        }
      }
    };
    marks(za, 'var(--a)', 1);
    marks(zb, 'var(--b)', -1);
    za.forEach((z, k) => {
      const p = at(z.start);
      if (inView(z.start) && onScreen(p)) {
        const { x, y } = offset(p, normal(z.start), 24);
        scene.labels.push({
          x: clampX(x, 10),
          y: clampY(y + 4),
          text: String(k + 1),
          colour: 'var(--text)',
          kind: 'zone',
        });
      }
    });
  }

  if (mode === 'gear') {
    const gears = (lapData: LapData, colour: string, side: number) => {
      for (const s of shiftPoints(lapData).filter((s) => inView(s.i))) {
        const p = at(s.i);
        if (!onScreen(p)) {
          continue;
        }
        const { x, y } = offset(p, normal(s.i), side * 12);
        scene.marks.push({ shape: 'dot', x: p[0], y: p[1], colour });
        scene.labels.push({
          x: clampX(x, 8),
          y: clampY(y + 4),
          text: String(s.gear),
          colour,
          kind: 'gear',
        });
      }
    };
    if (lap !== 'b') {
      gears(a, 'var(--a)', 1);
    }
    if (b && lap !== 'a') {
      gears(b, 'var(--b)', -1);
    }
  }

  // A bar across the track where each sector ends; the finish line keeps the S/F label
  const halfPx = (centre ? centre.halfWidth * project.scale : 5) + 5;
  boundaries.slice(0, -1).forEach((f, k) => {
    const i = Math.round(f * (n - 1));
    const p = centreAt(i);
    if (!inView(i) || !onScreen(p)) {
      return;
    }
    const nrm = normal(i);
    scene.bars.push({ ...across(p, nrm, halfPx), kind: k ? 'sector' : 'finish' });
    const { x, y } = offset(p, nrm, halfPx + 12);
    scene.labels.push({
      x: clampX(x),
      y: clampY(y + 4),
      text: k ? `S${k}` : 'S/F',
      colour: 'var(--text)',
      kind: 'sector',
    });
  });

  if (map?.speedTrap != null) {
    const i = clampIndex(Math.round(map.speedTrap / a.step), n);
    const p = at(i);
    if (inView(i) && onScreen(p)) {
      const nrm = normal(i);
      scene.bars.push({ ...across(p, nrm, 11), kind: 'trap' });
      const { x, y } = offset(p, nrm, -26);
      scene.labels.push({
        x: clampX(x, 20),
        y: clampY(y + 4),
        text: 'Trap',
        colour: 'var(--muted)',
        kind: 'axis',
      });
    }
  }

  // Each lap's top speed on its side of the line
  if (mode !== 'brake' && mode !== 'gear') {
    for (const [lapData, colour, side] of [
      [a, 'var(--a)', 1],
      [b, 'var(--b)', -1],
    ] as const) {
      if (!lapData) {
        continue;
      }
      const i = topIndex(lapData);
      const p = at(i);
      if (!inView(i) || !onScreen(p)) {
        continue;
      }
      const nrm = normal(i);
      scene.marks.push({ shape: 'triangle', ...offset(p, nrm, side * 14), colour });
      const label = offset(p, nrm, side * 34);
      scene.labels.push({
        x: clampX(label.x, 16),
        y: clampY(label.y + 4),
        text: (lapData.channels['speed']?.[i] ?? 0).toFixed(0),
        colour,
        kind: 'gear',
      });
    }
  }

  return scene;
}

type Project = ((x: number, y: number) => [number, number]) & { scale: number };

// Fits the stretch [v0, v1] of the lap into the map, with some room around a zoomed stretch
function projection(
  xs: Float32Array,
  ys: Float32Array,
  v0: number,
  v1: number,
  zoomed: boolean,
  w: number,
  h: number,
  t: MapTransform,
): Project {
  let [x0, x1, y0, y1] = [Infinity, -Infinity, Infinity, -Infinity];
  for (let i = v0; i <= v1; i++) {
    [x0, x1, y0, y1] = [
      Math.min(x0, xs[i]),
      Math.max(x1, xs[i]),
      Math.min(y0, ys[i]),
      Math.max(y1, ys[i]),
    ];
  }
  if (zoomed) {
    const m = Math.max(x1 - x0, y1 - y0) * 0.12 + 15;
    [x0, x1, y0, y1] = [x0 - m, x1 + m, y0 - m, y1 + m];
  }
  let s = Math.min((w - 24) / (x1 - x0 || 1), (h - 24) / (y1 - y0 || 1));
  let ox = (w - (x1 - x0) * s) / 2;
  let oy = (h - (y1 - y0) * s) / 2;
  // The enlarged map scales the projection itself, so lines and labels keep their size
  s *= t.k;
  ox = ox * t.k + t.tx;
  oy = h - t.k * h + t.k * oy - t.ty;
  const project = ((x: number, y: number): [number, number] => [
    ox + (x - x0) * s,
    h - (oy + (y - y0) * s),
  ]) as Project;
  project.scale = s;
  return project;
}

// A lap's own line, red where both tyres left the track and kerbs
function lapLine(lap: LapData, project: Project, colour: string, zoomed: boolean): Stroke[] {
  const [xs, ys, off] = [lap.channels['x'], lap.channels['y'], lap.channels['off']];
  if (!xs || !ys) {
    return [];
  }
  const width = zoomed ? 2.4 : 1.5;
  const strokes: Stroke[] = [];
  let [d, current] = ['', -1];
  for (let i = 0; i < lap.points; i++) {
    const o = off?.[i] ?? 0;
    const [px, py] = project(xs[i], ys[i]);
    const point = `${px.toFixed(1)},${py.toFixed(1)}`;
    if (o !== current) {
      if (d) {
        strokes.push(offStroke(`${d}L${point}`, current, colour, width));
      }
      [d, current] = [`M${point}`, o];
    } else {
      d += `L${point}`;
    }
  }
  if (d) {
    strokes.push(offStroke(d, current, colour, width));
  }
  return strokes;
}

function offStroke(d: string, off: number, colour: string, width: number): Stroke {
  return off ? { d, colour: 'var(--danger)', width: width + 1 } : { d, colour, width };
}

// Path through the points from..to, every `every` points and always the last one
function path(
  from: number,
  to: number,
  every: number,
  at: (i: number) => [number, number],
): string {
  let d = '';
  for (let i = from; i <= to; i += every) {
    const [x, y] = at(i);
    d += `${i > from ? 'L' : 'M'}${x.toFixed(1)},${y.toFixed(1)}`;
  }
  const [x, y] = at(to);
  return `${d}L${x.toFixed(1)},${y.toFixed(1)}`;
}

function offset([x, y]: [number, number], [nx, ny]: [number, number], by: number) {
  return { x: x + nx * by, y: y + ny * by };
}

function across([x, y]: [number, number], [nx, ny]: [number, number], half: number) {
  return { x1: x - nx * half, y1: y - ny * half, x2: x + nx * half, y2: y + ny * half };
}

// Stronger colour for a bigger gap, from grey
function mix(f: number, colour: string): string {
  return `color-mix(in srgb, ${colour} ${Math.round(25 + 75 * Math.min(1, f))}%, var(--even))`;
}

function clampIndex(i: number, n: number): number {
  return Math.max(0, Math.min(n - 1, i));
}
