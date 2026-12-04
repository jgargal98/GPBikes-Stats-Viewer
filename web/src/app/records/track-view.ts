import { Component, computed, inject, signal } from '@angular/core';
import { RankedBestDto } from '../api/types';
import { Navigation } from '../core/navigation';
import { day, gap, lapTime, selected } from '../shared/format';
import { ladderBars, lapRows } from './records-math';
import { RecordsState } from './records-state';

/** One track's personal bests: the fastest of each category, then every bike. */
@Component({
  selector: 'app-track-view',
  templateUrl: './track-view.html',
  styleUrl: './records.css',
})
export class TrackView {
  protected readonly state = inject(RecordsState);
  private readonly navigation = inject(Navigation);

  /** Category filter of the table; null shows every bike. */
  protected readonly category = signal<string | null>(null);

  protected readonly records = computed(() => this.state.trackRecords.value());
  protected readonly bars = computed(() => ladderBars(this.records()?.ladder ?? []));
  /** Categories present on this track, in the app's order. */
  protected readonly categories = computed(() => {
    const present = new Set(this.records()?.laps.map((l) => l.category));
    return (this.state.summary.value()?.categories ?? []).filter((c) => present.has(c));
  });
  protected readonly rows = computed(() => {
    const category = this.categories().includes(this.category() ?? '') ? this.category() : null;
    return lapRows(this.records()?.laps ?? [], category);
  });

  protected readonly lapTime = lapTime;
  protected readonly gap = gap;
  protected readonly day = day;
  protected readonly selected = selected;

  protected pickTrack(track: string): void {
    this.category.set(null);
    this.state.pickTrack(track);
  }

  /** A ladder row opens the comparison against that bike. */
  protected compareWith(rung: RankedBestDto): void {
    if (rung.bike !== this.state.bikeA()) {
      this.state.pickB(rung.bike);
    }
    this.navigation.open('duel');
  }
}
