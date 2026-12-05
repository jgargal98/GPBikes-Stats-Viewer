import { ChangeDetectionStrategy, Component, computed, inject, linkedSignal } from '@angular/core';
import { CornerRideDto } from '../../api/types';
import { dateTime } from '../../shared/format';
import { Pick, idealName, isIdeal } from '../lap-list';
import { TelemetryState } from '../telemetry-state';

/** A lap's row for the corner picked. */
interface RideRow {
  side: 'a' | 'b';
  name: string;
  /** Session start time, to tell laps of different sessions apart. */
  tag: string | null;
  ride: CornerRideDto;
  fastest: boolean;
  gap: number | null;
}

/**
 * The corners of lap A, each with what B gains or loses there, and for the corner picked how
 * laps A and B ride it. Picking a corner zooms the charts and map onto it.
 */
@Component({
  selector: 'app-corner-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './corner-table.html',
  styleUrls: ['./tables.css', './corner-table.css'],
})
export class CornerTable {
  protected readonly state = inject(TelemetryState);

  private readonly data = computed(() =>
    this.state.corners.hasValue() ? this.state.corners.value() : undefined,
  );
  private readonly step = computed(() => this.state.laps.value()?.step ?? 2);

  /** Corner picked; back to the first when lap A changes and has fewer corners. */
  protected readonly picked = linkedSignal<number, number>({
    source: () => this.data()?.corners.length ?? 0,
    computation: (count, previous) => (previous && previous.value < count ? previous.value : 0),
  });

  /** Each corner's button: where it is and B's time minus A's through it. */
  protected readonly buttons = computed(() => {
    const data = this.data();
    if (!data) {
      return [];
    }
    return data.corners.map((c, k) => ({
      label: `${k + 1} · ${((c.min * this.step()) / 1000).toFixed(2)} km`,
      gap: data.b ? data.b[k].time - data.a[k].time : null,
    }));
  });

  /** The corners where A loses most to B. */
  protected readonly summary = computed(() => {
    const buttons = this.buttons();
    if (!this.data()?.b) {
      return null;
    }
    const worst = buttons
      .map((b, k) => ({ k, gap: b.gap ?? 0 }))
      .filter((b) => b.gap < -0.005)
      .sort((x, y) => x.gap - y.gap)
      .slice(0, 3);
    return worst.length
      ? `A loses most to B in ${worst.map((w) => `corner ${w.k + 1} (${Math.abs(w.gap).toFixed(2)} s)`).join(', ')}.`
      : 'A is quicker than B in every corner.';
  });

  protected readonly rows = computed(() => {
    const [data, k] = [this.data(), this.picked()];
    if (!data || !data.corners[k]) {
      return [];
    }
    const rides: [Pick | undefined, CornerRideDto | undefined, 'a' | 'b'][] = [
      [this.state.a(), data.a[k], 'a'],
      [this.state.b(), data.b?.[k], 'b'],
    ];
    const rows = rides
      .filter(([pick, ride]) => pick && ride)
      .map(([pick, ride, side]) => ({ pick: pick!, ride: ride!, side }));
    const best = Math.min(...rows.map((r) => r.ride.time));
    return rows.map(({ pick, ride, side }): RideRow => ({
      side,
      name: isIdeal(pick) ? idealName(pick.ideal) : `L${pick.lap.number}`,
      tag: isIdeal(pick) ? null : dateTime(pick.session.start).slice(-5),
      ride,
      fastest: rows.length > 1 && ride.time === best,
      gap: ride.time === best ? null : ride.time - best,
    }));
  });

  protected pick(k: number): void {
    this.picked.set(k);
    const c = this.data()?.corners[k];
    if (c) {
      this.state.zoom.set([c.from * this.step(), c.to * this.step()]);
    }
  }

  protected metres(i: number | null): string {
    return i === null ? '—' : (i * this.step()).toFixed(0);
  }

  protected signed(v: number): string {
    return `${v > 0 ? '+' : v < 0 ? '−' : ''}${Math.abs(v).toFixed(2)}`;
  }
}
