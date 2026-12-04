import { TrackMapDto } from '../../api/types';
import { LapData } from '../lap-data';
import { fitted, mapScene } from './map-scene';

// A square track of 400 m, a point every 2 m
const points = 200;
function squareLap(time: (i: number) => number, off: (i: number) => number = () => 0): LapData {
  const x: number[] = [];
  const y: number[] = [];
  for (let i = 0; i < points; i++) {
    const d = (i * 2) % 400;
    const [side, along] = [Math.floor(d / 100), d % 100];
    x.push([along, 100, 100 - along, 0][side]);
    y.push([0, along, 100, 100 - along][side]);
  }
  const f = (g: (i: number) => number) => Float32Array.from({ length: points }, (_, i) => g(i));
  return {
    id: 'x',
    points,
    step: 2,
    trackLength: 400,
    time: f(time),
    channels: {
      x: Float32Array.from(x),
      y: Float32Array.from(y),
      speed: f((i) => 100 + i / 10),
      off: f(off),
    },
  };
}

const map: TrackMapDto = {
  venue: 'Square',
  step: 2,
  centreX: [],
  centreY: [],
  centreSource: 'laps',
  halfWidth: 5,
  surfaceData: true,
  sectorBoundaries: [0, 0.5, 1],
  speedTrap: 200,
};

const base = {
  map,
  mode: 'delta',
  lap: 'both',
  zoom: null,
  width: 400,
  height: 300,
  transform: fitted,
} as const;

describe('mapScene', () => {
  it('fits the lap into the map with a margin', () => {
    const scene = mapScene({ ...base, a: squareLap((i) => i), b: undefined });
    const xs = [0, 50, 100, 150].map((i) => scene.at(i));

    for (const [x, y] of xs) {
      expect(x).toBeGreaterThanOrEqual(12);
      expect(x).toBeLessThanOrEqual(388);
      expect(y).toBeGreaterThanOrEqual(12);
      expect(y).toBeLessThanOrEqual(288);
    }
  });

  it('colours each stretch by the lap gaining time there', () => {
    // B loses time in the first half and gains it back in the second
    const scene = mapScene({
      ...base,
      a: squareLap((i) => i),
      b: squareLap((i) => (i < 100 ? i * 1.1 : 110 + (i - 100) * 0.9)),
    });

    expect(scene.strokes[0].colour).toBe('var(--a)');
    expect(scene.strokes.at(-1)?.colour).toBe('var(--b)');
  });

  it('shows speed for a single lap, since there is no delta', () => {
    const scene = mapScene({ ...base, a: squareLap((i) => i), b: undefined });

    expect(scene.speedRange?.map((v) => Math.round(v))).toEqual([100, 120]);
  });

  it('draws the off-track stretch of a lap in red', () => {
    const scene = mapScene({
      ...base,
      mode: 'line',
      a: squareLap(
        (i) => i,
        (i) => (i >= 40 && i < 50 ? 1 : 0),
      ),
      b: undefined,
    });

    expect(scene.strokes.map((s) => s.colour)).toEqual(['var(--a)', 'var(--danger)', 'var(--a)']);
  });

  it('marks the finish line, each sector end and the speed trap', () => {
    const scene = mapScene({ ...base, a: squareLap((i) => i), b: undefined });

    expect(scene.bars.map((b) => b.kind)).toEqual(['finish', 'sector', 'trap']);
    expect(scene.labels.filter((l) => l.kind === 'sector').map((l) => l.text)).toEqual([
      'S/F',
      'S1',
    ]);
  });

  it('fades what lies outside a zoom', () => {
    const scene = mapScene({
      ...base,
      mode: 'speed',
      a: squareLap((i) => i),
      b: undefined,
      zoom: [0, 100],
    });

    expect(scene.strokes[0].faded).toBe(false);
    expect(scene.strokes.at(-1)?.faded).toBe(true);
  });
});
