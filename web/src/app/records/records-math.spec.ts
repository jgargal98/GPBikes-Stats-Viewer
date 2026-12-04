import { DuelTrackDto, RankedBestDto } from '../api/types';
import { duelBar, ladderBars, lapRows } from './records-math';

const best = (bike: string, category: string, time: number): RankedBestDto => ({
  bike,
  name: bike,
  category,
  time,
  setAt: 0,
});

describe('ladderBars', () => {
  it('gives the slowest a full bar and starts the scale below the fastest', () => {
    const bars = ladderBars([best('a', 'X', 75), best('b', 'Y', 77), best('c', 'Z', 80)]);

    expect(bars[2]).toBe(100);
    // Scale from 75 - 5 * 1.5 = 67.5 to 80
    expect(bars[0]).toBeCloseTo(60);
    expect(bars[1]).toBeCloseTo(76);
  });

  it('still draws a bar with a single category', () => {
    expect(ladderBars([best('a', 'X', 100)])).toEqual([100]);
  });
});

describe('lapRows', () => {
  const laps = [best('a', 'X', 75), best('b', 'Y', 77), best('c', 'X', 80)];

  it('gives positions and gaps to the first row', () => {
    expect(lapRows(laps, null).map((r) => [r.position, r.gap])).toEqual([
      [1, null],
      [2, 2],
      [3, 5],
    ]);
  });

  it('counts positions and gaps within the category shown', () => {
    expect(lapRows(laps, 'X').map((r) => [r.best.bike, r.position, r.gap])).toEqual([
      ['a', 1, null],
      ['c', 2, 5],
    ]);
  });
});

describe('duelBar', () => {
  const track = (difference: number): DuelTrackDto => ({
    track: 't',
    timeA: 0,
    timeB: 0,
    difference,
  });
  const all = [track(-2), track(1)];

  it('draws A faster to the left of centre, scaled to the largest difference', () => {
    expect(duelBar(all[0], all)).toEqual({ left: 0, width: 50, aFaster: true });
  });

  it('draws B faster to the right of centre', () => {
    expect(duelBar(all[1], all)).toEqual({ left: 50, width: 25, aFaster: false });
  });
});
