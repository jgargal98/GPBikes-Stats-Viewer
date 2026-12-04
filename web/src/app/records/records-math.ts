import { DuelTrackDto, RankedBestDto } from '../api/types';

/**
 * Bar lengths (0-100) for the fastest-per-category ladder. The scale starts a bit below the
 * fastest time, so the differences are visible instead of every bar being nearly full.
 */
export function ladderBars(ladder: RankedBestDto[]): number[] {
  if (ladder.length === 0) {
    return [];
  }
  const times = ladder.map((r) => r.time);
  const low = Math.min(...times);
  const high = Math.max(...times);
  const floor = low - (high - low || low * 0.05) * 1.5;
  return times.map((t) => ((t - floor) / (high - floor)) * 100);
}

/** A row of the bests table: the best, its position and its gap to the first row shown. */
export interface LapRow {
  best: RankedBestDto;
  position: number;
  gap: number | null;
}

/** The bests of one category (or all, with null), with positions and gaps among them. */
export function lapRows(laps: RankedBestDto[], category: string | null): LapRow[] {
  const shown = laps.filter((l) => category === null || l.category === category);
  return shown.map((best, i) => ({
    best,
    position: i + 1,
    gap: i === 0 ? null : best.time - shown[0].time,
  }));
}

/** Where a duel bar sits on a 0-100 track centred at 50: left of centre when A is faster. */
export function duelBar(
  track: DuelTrackDto,
  all: DuelTrackDto[],
): { left: number; width: number; aFaster: boolean } {
  const largest = Math.max(...all.map((t) => Math.abs(t.difference))) || 1;
  const width = (Math.abs(track.difference) / largest) * 50;
  const aFaster = track.difference < 0;
  return { left: aFaster ? 50 - width : 50, width, aFaster };
}
