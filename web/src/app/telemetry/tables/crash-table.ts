import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { CrashDto, CrashValuesDto } from '../../api/types';
import { LapEntry, pickId, pickerSessions } from '../lap-list';
import { TelemetryState } from '../telemetry-state';

/** One value of a crash, highlighted when it stands out from the laps that got through. */
interface CrashCell {
  text: string;
  warn: boolean;
  /** The clean laps' value, shown on hover. */
  title: string | null;
}

interface CrashRow {
  crash: CrashDto;
  entry: LapEntry;
  cells: CrashCell[];
}

type Value = keyof CrashValuesDto;

// Columns after Lap, Km and Sector: the value, its format and its flag
const columns: { value: Value; decimals: number; flag: keyof CrashDto['flags'] | null }[] = [
  { value: 'speed', decimals: 0, flag: 'speed' },
  { value: 'gear', decimals: 0, flag: 'gear' },
  { value: 'throttle', decimals: 0, flag: null },
  { value: 'peakLean', decimals: 0, flag: 'peakLean' },
  { value: 'peakBrake', decimals: 1, flag: 'peakBrake' },
  { value: 'frontLock', decimals: 0, flag: 'frontLock' },
  { value: 'rearSpin', decimals: 0, flag: 'rearSpin' },
  { value: 'rearAir', decimals: 0, flag: 'rearAir' },
];

/**
 * Every crash on the track against the laps without a crash at the same place. "Show" puts
 * the crash lap as A against the best clean lap and zooms onto the crash.
 */
@Component({
  selector: 'app-crash-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './crash-table.html',
  styleUrls: ['./tables.css'],
})
export class CrashTable {
  protected readonly state = inject(TelemetryState);
  private readonly document = inject(DOCUMENT);

  /** Crashes grouped by session and run, as the lap pickers list the laps. */
  protected readonly sessions = computed(() => {
    const crashes = this.state.crashes.hasValue() ? (this.state.crashes.value() ?? []) : [];
    return pickerSessions(this.state.entries())
      .map((s) => ({
        label: s.label,
        runs: s.runs
          .map((r) =>
            r.laps.flatMap((entry) =>
              crashes
                .filter((c) => c.lapId === entry.lap.id)
                .map((crash) => this.row(crash, entry)),
            ),
          )
          .filter((rows) => rows.length > 0),
      }))
      .filter((s) => s.runs.length > 0);
  });

  protected readonly a = computed(() => (this.state.a() ? pickId(this.state.a()!) : null));
  protected readonly b = computed(() => (this.state.b() ? pickId(this.state.b()!) : null));

  /** The crash lap as A, the fastest clean lap that counts as B, zoomed from 300 m before the fall. */
  protected show(row: CrashRow): void {
    const best = this.state
      .entries()
      .filter((e) => !e.lap.crashed && e.lap.counts)
      .sort((x, y) => x.lap.time - y.lap.time)[0];
    this.state.pickA(row.entry.lap.id);
    if (best) {
      this.state.pickB(best.lap.id);
    }
    const laps = this.state.laps.value();
    const length = laps ? laps.length : Infinity;
    this.state.zoom.set([Math.max(0, row.crash.at - 300), Math.min(length, row.crash.at + 60)]);
    // The charts are at the top of the page
    this.document.defaultView?.scrollTo({ top: 0, behavior: 'smooth' });
  }

  private row(crash: CrashDto, entry: LapEntry): CrashRow {
    return {
      crash,
      entry,
      cells: columns.map(({ value, decimals, flag }) => {
        const format = (v: number | null) => (v === null ? '—' : Math.abs(v).toFixed(decimals));
        const clean = crash.clean?.[value] ?? null;
        return {
          // Lock is negative slip; it reads as a percentage of locking
          text: format(crash.values[value]),
          warn: flag !== null && crash.flags[flag],
          title: clean === null ? null : `Laps without a crash here: ${format(clean)}`,
        };
      }),
    };
  }
}
