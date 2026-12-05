import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { lapTime } from '../../shared/format';
import { LapEntry, pickId, pickerSessions } from '../lap-list';
import { TelemetryState } from '../telemetry-state';

/** A lap's row: its sector times and how each counts. */
interface LapRow {
  entry: LapEntry;
  cells: SectorCell[];
  /** Purple (best of any bike), green (best of its bike) or plain. */
  lapClass: string;
  offMetres: number | null;
}

interface SectorCell {
  time: number | null;
  /** Cannot set a best: cut, off track, left out by hand or the lap excluded. */
  bad: boolean;
  best: 'pb' | 'ob' | '';
  /** The rider's choice overrides the automatic verdict. */
  chosen: boolean;
  /** Can be clicked to count it or leave it out. */
  toggles: boolean;
  title: string;
}

/** A bike's ideal lap row. */
interface IdealRow {
  bike: string;
  label: string;
  times: (number | null)[];
  time: number | null;
  /** Time left on the table: the bike's best lap minus the ideal. */
  gain: number | null;
  id: string | null;
}

/**
 * Every lap of the track by sector, grouped by session and run like the lap pickers, with
 * each bike's two ideal laps at the bottom. A sector time can be counted or left out by
 * hand, and a whole lap excluded.
 */
@Component({
  selector: 'app-sector-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './sector-table.html',
  styleUrls: ['./tables.css', './sector-table.css'],
})
export class SectorTable {
  protected readonly state = inject(TelemetryState);
  protected readonly lapTime = lapTime;

  protected readonly sectorCount = computed(
    () => (this.state.laps.value()?.sectorBoundaries.length ?? 1) - 1,
  );

  protected readonly sectorNumbers = computed(() =>
    [...Array(this.sectorCount()).keys()].map((k) => k + 1),
  );

  /** Best time of each sector among the sectors that count. */
  private readonly best = computed(() => {
    const entries = this.state.entries();
    return [...Array(this.sectorCount()).keys()].map((k) => minOf(entries, k));
  });

  /** Per bike: its best clean time in each sector, its best lap, and the sum of the sectors. */
  private readonly own = computed(() => {
    const byBike = new Map<string, LapEntry[]>();
    for (const e of this.state.entries()) {
      byBike.set(e.session.bike, [...(byBike.get(e.session.bike) ?? []), e]);
    }
    return new Map(
      [...byBike].map(([bike, laps]) => {
        const sectors = [...Array(this.sectorCount()).keys()].map((k) => minOf(laps, k));
        const clean = laps.filter((e) => e.lap.counts);
        const lap = Math.min(...(clean.length ? clean : laps).map((e) => e.lap.time));
        const ideal = sectors.every((v) => v !== null)
          ? sectors.reduce<number>((t, v) => t + (v ?? 0), 0)
          : null;
        return [bike, { sectors, lap, ideal }];
      }),
    );
  });

  /** Best lap of any bike among the laps that count. */
  private readonly bestLap = computed(() =>
    Math.min(
      ...this.state
        .entries()
        .filter((e) => e.lap.counts)
        .map((e) => e.lap.time),
    ),
  );

  /** Sessions and runs as the lap pickers list them, each lap as a row. */
  protected readonly sessions = computed(() =>
    pickerSessions(this.state.entries()).map((s) => ({
      label: s.label,
      runs: s.runs.map((r) => r.laps.map((e) => this.row(e))),
    })),
  );

  protected readonly ideals = computed(() => {
    const rows: IdealRow[] = [];
    for (const [bike, own] of this.own()) {
      const id = this.state.ideals().find((i) => i.ideal.bike === bike && !i.ideal.slices);
      rows.push({
        bike,
        label: 'Ideal lap, sectors',
        times: own.sectors,
        time: own.ideal,
        gain: own.ideal === null ? null : own.lap - own.ideal,
        id: id ? pickId(id) : null,
      });
      const slices = this.state.ideals().find((i) => i.ideal.bike === bike && i.ideal.slices);
      if (slices) {
        rows.push({
          bike,
          label: 'Ideal lap, 100 m slices',
          times: slices.ideal.sectorTimes,
          time: slices.ideal.time,
          gain: Number.isFinite(own.lap) ? own.lap - slices.ideal.time : null,
          id: slices.ideal.id,
        });
      }
    }
    return rows;
  });

  protected readonly a = computed(() => this.idOf(this.state.a()));
  protected readonly b = computed(() => this.idOf(this.state.b()));

  protected toggle(row: LapRow, k: number): void {
    const lap = row.entry.lap;
    if (row.cells[k].toggles) {
      this.state.toggleSector(lap.id, k, lap.autoBadSectors[k], lap.sectorChoices[k]);
    }
  }

  protected exclude(row: LapRow): void {
    this.state.setExcluded(row.entry.lap.id, !row.entry.lap.excluded);
  }

  protected coverage(row: LapRow): string {
    return (row.entry.lap.minCoverage * 100).toFixed(1);
  }

  private row(entry: LapEntry): LapRow {
    const lap = entry.lap;
    const own = this.own().get(entry.session.bike);
    const cells = lap.sectorTimes.map((time, k): SectorCell => {
      const bad = lap.badSectors[k];
      const choice = lap.sectorChoices[k];
      return {
        time,
        bad,
        best:
          bad || time === null
            ? ''
            : time === this.best()[k]
              ? 'pb'
              : time === own?.sectors[k]
                ? 'ob'
                : '',
        chosen: choice !== null,
        toggles: !lap.excluded && time !== null,
        title: sectorTitle(entry, k),
      };
    });
    return {
      entry,
      cells,
      lapClass: lap.time === this.bestLap() ? 'pb' : lap.time === own?.lap ? 'ob' : '',
      offMetres: lap.offMetres >= 6 ? lap.offMetres : null,
    };
  }

  private idOf(pick: ReturnType<TelemetryState['a']>): string | null {
    return pick ? pickId(pick) : null;
  }
}

// Fastest time of sector k among the laps where it counts
function minOf(laps: LapEntry[], k: number): number | null {
  const times = laps
    .filter((e) => !e.lap.badSectors[k])
    .map((e) => e.lap.sectorTimes[k])
    .filter((t): t is number => t !== null);
  return times.length ? Math.min(...times) : null;
}

// Why a sector does or does not count, and what a click does
function sectorTitle(entry: LapEntry, k: number): string {
  const lap = entry.lap;
  if (lap.sectorTimes[k] === null) {
    return 'Track position jumped ahead: part of this sector was cut';
  }
  const choice = lap.sectorChoices[k];
  if (lap.badSectors[k]) {
    const why = lap.excluded
      ? 'Lap excluded'
      : choice === true
        ? 'Left out by you'
        : lap.shortSectors[k]
          ? 'Part of the track was cut'
          : 'Both tyres off the track in this sector';
    return `${why}: does not count for bests or the ideal lap.${lap.excluded ? '' : ' Click to count it'}`;
  }
  return `${choice === false ? 'Counted by you although it went off. ' : ''}Click to leave this sector out of bests and the ideal lap`;
}
