import { LapData } from './lap-data';
import { EcuBit, aidSeconds, groups, seriesOf, speedDelta, timeDelta } from './panels';

function lap(time: number[], channels: Record<string, number[]>): LapData {
  return {
    id: 'x',
    points: time.length,
    step: 2,
    trackLength: 2 * time.length,
    time: Float32Array.from(time),
    channels: Object.fromEntries(
      Object.entries(channels).map(([k, v]) => [k, Float32Array.from(v)]),
    ),
  };
}

const panel = (id: string) => groups.flatMap((g) => g.panels).find((p) => p.id === id)!;

describe('panels', () => {
  it('leaves out a channel the lap lacks or that is all zero', () => {
    const l = lap([0, 1], { thr: [0, 50], fb: [0, 0] });

    expect(seriesOf(panel('thr'), l)).not.toBeNull();
    expect(seriesOf(panel('fb'), l)).toBeNull();
    expect(seriesOf(panel('rb'), l)).toBeNull();
  });

  it('shows the rider’s throttle, without the auto-blip on downshifts', () => {
    const l = lap([0, 1], { inthr: [0, 0], thr: [0, 18] });

    expect(seriesOf(panel('thr'), l)).toBeNull();
    expect(seriesOf(panel('thr'), lap([0, 1], { thr: [0, 18] }))).not.toBeNull();
  });

  it('counts the throttle traction control takes only while it acts', () => {
    const l = lap([0, 1, 2], {
      inthr: [100, 100, 100],
      thr: [60, 70, 100],
      ecu: [EcuBit.tractionControl, EcuBit.antiWheelie, 0],
    });

    expect([...(seriesOf(panel('tc-cut'), l) ?? [])]).toEqual([40, 0, 0]);
    expect([...(seriesOf(panel('aw-cut'), l) ?? [])]).toEqual([0, 30, 0]);
    expect(aidSeconds(l, EcuBit.antiWheelie)).toBe(1);
  });

  it('gives B’s time and A’s speed relative to the other lap', () => {
    const a = lap([0, 1, 2], { speed: [100, 120, 140] });
    const b = lap([0, 1.5, 2.25], { speed: [100, 110, 150] });

    expect([...timeDelta(a, b)]).toEqual([0, 0.5, 0.25]);
    expect([...(speedDelta(a, b) ?? [])]).toEqual([0, 10, -10]);
  });
});
