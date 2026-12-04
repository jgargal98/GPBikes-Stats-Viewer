import { LapData } from '../lap-data';
import { brakeZones, pairZones, ramp, shiftPoints, topIndex } from './lap-marks';

function lap(channels: Record<string, number[]>): LapData {
  const points = Object.values(channels)[0].length;
  return {
    id: 'x',
    points,
    step: 2,
    trackLength: 2 * points,
    time: new Float32Array(points),
    channels: Object.fromEntries(
      Object.entries(channels).map(([k, v]) => [k, Float32Array.from(v)]),
    ),
  };
}

// 100 points (200 m): brake from 10 to 20, slowest at 25, throttle back at 30
const braking = lap({
  fb: Array.from({ length: 100 }, (_, i) => (i >= 10 && i <= 20 ? 10 : 0)),
  speed: Array.from({ length: 100 }, (_, i) => 100 + Math.abs(i - 25)),
  thr: Array.from({ length: 100 }, (_, i) => (i >= 30 ? 100 : 0)),
});

describe('lap marks', () => {
  it('finds a braking zone with its slowest point and where the throttle opens', () => {
    expect(brakeZones(braking)).toEqual([
      { start: 10, end: 20, apex: 25, gas: 30, entry: 115, min: 100, maxBrake: 10 },
    ]);
  });

  it('pairs each zone of A with the nearest of B within 150 m', () => {
    const [a] = brakeZones(braking);
    const near = { ...a, start: 15 };
    const far = { ...a, start: 95 };

    expect(pairZones([a], [far, near], 2)).toEqual([{ a, b: near }]);
    expect(pairZones([a], [{ ...a, start: 90 }], 2)).toEqual([{ a, b: null }]);
  });

  it('folds quick gear changes into the gear finally engaged', () => {
    const gears = lap({ gear: [3, 3, 4, 4, 5, ...Array(30).fill(5), 4, 4] });

    expect(shiftPoints(gears)).toEqual([
      { i: 2, gear: 5, up: true },
      { i: 35, gear: 4, up: false },
    ]);
  });

  it('finds the top speed and colours speeds from dark to pale', () => {
    expect(topIndex(braking)).toBe(99);
    expect(ramp(0)).toBe('rgb(59,15,112)');
    expect(ramp(1)).toBe('rgb(252,253,191)');
  });
});
