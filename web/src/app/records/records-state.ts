import { Injectable, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { HostEvents } from '../core/host-events';
import { SelectedTrack, sameTrack } from '../core/selected-track';
import { TelemetryState } from '../telemetry/telemetry-state';
import { RecordsApi } from './records-api';

/**
 * What the Track and Compare bikes tabs share: the records, the track shown and the two
 * bikes compared. Until the rider picks them, the track is the one of the newest best and
 * the bikes are the track's suggested pair.
 */
@Injectable({ providedIn: 'root' })
export class RecordsState {
  private readonly api = inject(RecordsApi);

  readonly summary = rxResource({ stream: () => this.api.summary() });

  private readonly selected = inject(SelectedTrack);
  private readonly telemetry = inject(TelemetryState);
  /**
   * The track picked here or in the Telemetry tab; else the one open in Telemetry (the
   * last ridden), else the one of the newest best.
   */
  readonly track = computed(() => {
    const tracks = this.summary.value()?.tracks ?? [];
    const name = (t: string) => t;
    return (
      sameTrack(tracks, this.selected.name(), name) ??
      sameTrack(tracks, this.telemetry.track(), name) ??
      this.summary.value()?.latestTrack ??
      null
    );
  });
  readonly trackRecords = rxResource({
    params: () => this.track() ?? undefined,
    stream: ({ params }) => this.api.track(params),
  });

  private readonly pickedA = signal<string | null>(null);
  private readonly pickedB = signal<string | null>(null);
  readonly bikeA = computed(() => this.pickedA() ?? this.trackRecords.value()?.defaultA ?? null);
  readonly bikeB = computed(() => this.pickedB() ?? this.trackRecords.value()?.defaultB ?? null);
  readonly duel = rxResource({
    params: () => {
      const [a, b] = [this.bikeA(), this.bikeB()];
      return a && b && a !== b ? { a, b } : undefined;
    },
    stream: ({ params }) => this.api.duel(params.a, params.b),
  });

  constructor() {
    // A new best written by the game shows up without reopening anything
    inject(HostEvents).recordsChanged.subscribe(() => this.reload());
  }

  pickTrack(track: string): void {
    this.selected.pick(track);
  }

  pickA(bike: string): void {
    this.pickedA.set(bike);
  }

  pickB(bike: string): void {
    this.pickedB.set(bike);
  }

  setCategory(bike: string, category: string | null): void {
    this.api.setCategory(bike, category).subscribe(() => this.reload());
  }

  private reload(): void {
    this.summary.reload();
    this.trackRecords.reload();
    this.duel.reload();
  }
}
