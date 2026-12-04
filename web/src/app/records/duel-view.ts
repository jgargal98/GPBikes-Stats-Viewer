import { Component, computed, inject } from '@angular/core';
import { DuelTrackDto } from '../api/types';
import { gap, lapTime, selected } from '../shared/format';
import { duelBar } from './records-math';
import { RecordsState } from './records-state';

/** Two bikes compared over every track where both have a personal best. */
@Component({
  selector: 'app-duel-view',
  templateUrl: './duel-view.html',
  styleUrl: './records.css',
})
export class DuelView {
  protected readonly state = inject(RecordsState);

  protected readonly duel = computed(() => this.state.duel.value());
  protected readonly nameOf = computed(() => {
    const names = new Map(this.state.summary.value()?.bikes.map((b) => [b.id, b.name]));
    return (id: string | null) => (id ? (names.get(id) ?? id) : '');
  });

  protected readonly lapTime = lapTime;
  protected readonly gap = gap;
  protected readonly selected = selected;
  protected readonly Math = Math;

  protected bar(track: DuelTrackDto) {
    return duelBar(track, this.duel()?.tracks ?? []);
  }
}
