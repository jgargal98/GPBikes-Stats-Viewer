import { Injectable, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Observable, forkJoin, shareReplay } from 'rxjs';
import { HostEvents } from '../core/host-events';
import { SelectedTrack, sameTrack } from '../core/selected-track';
import { LapData } from './lap-data';
import { GhostMode, LapEntry, ghostIds, lapEntries, setups, withSetup } from './lap-list';
import { groups } from './panels';
import { TelemetryApi } from './telemetry-api';

/** Stretch of the lap shown, in metres from the finish line; null shows it all. */
export type Zoom = readonly [number, number] | null;

/**
 * What the Telemetry tab shows: the track, laps A and B, the grey laps behind them, the
 * chart tab and the zoom. Until the rider picks them, the track is the last ridden one and
 * the laps are the track's suggested pair.
 */
@Injectable({ providedIn: 'root' })
export class TelemetryState {
  private readonly api = inject(TelemetryApi);

  readonly tracks = rxResource({ stream: () => this.api.tracks() });

  private readonly selected = inject(SelectedTrack);
  /** The track picked here or in the Track tab, else the one ridden last. */
  readonly track = computed(() => {
    const tracks = this.tracks.value() ?? [];
    return (sameTrack(tracks, this.selected.name(), (t) => t.venue) ?? tracks[0])?.venue ?? null;
  });
  readonly laps = rxResource({
    params: () => this.track() ?? undefined,
    stream: ({ params }) => this.api.laps(params),
  });

  /** The track as the map draws it; missing when the track has no clean lap. */
  readonly map = rxResource({
    params: () => this.track() ?? undefined,
    stream: ({ params }) => this.api.map(params),
  });

  /** Every lap of the track and those of the setup picked, which the pickers offer. */
  readonly entries = computed(() => lapEntries(this.laps.value()));
  readonly setups = computed(() => setups(this.entries()));
  /** Setup filter; back to every setup on another track. */
  readonly setup = linkedSignal<string | null>(() => {
    this.track();
    return null;
  });
  readonly offered = computed(() => withSetup(this.entries(), this.setup()));

  private readonly pickedA = signal<string | null>(null);
  /** 'none' when the rider looks at lap A alone. */
  private readonly pickedB = signal<string | null>(null);
  readonly a = computed(() => this.resolveA(this.offered()));
  readonly b = computed(() => this.resolveB(this.offered(), this.a()));

  readonly ghostMode = signal<GhostMode>('none');
  readonly group = signal(groups[0].id);
  /** Whole lap again on another track. */
  readonly zoom = linkedSignal<Zoom>(() => {
    this.track();
    return null;
  });
  /** Point of the lap under the cursor, shared by the charts and the map. */
  readonly cursor = linkedSignal<number | null>(() => {
    this.track();
    return null;
  });

  readonly lapA = rxResource({
    params: () => this.lapParams(this.a()),
    stream: ({ params }) => this.lap(params.track, params.id),
  });
  readonly lapB = rxResource({
    params: () => this.lapParams(this.b()),
    stream: ({ params }) => this.lap(params.track, params.id),
  });
  readonly ghosts = rxResource({
    params: () => {
      const ids = ghostIds(this.offered(), this.ghostMode(), this.a(), this.b());
      const track = this.track();
      return track && ids.length ? { track, ids } : undefined;
    },
    stream: ({ params }) => forkJoin(params.ids.map((id) => this.lap(params.track, id))),
  });

  /** Laps already read, by track and id, so moving between laps does not read them again. */
  private cache = new Map<string, Observable<LapData>>();

  constructor() {
    // A session recorded or deleted changes the laps; a lap's own data does not change
    // unless its file is rewritten, so the cache starts again too
    inject(HostEvents).sessionsChanged.subscribe(() => {
      this.cache = new Map();
      this.tracks.reload();
      this.laps.reload();
      this.map.reload();
    });
  }

  /** Laps A and B start again from the track's suggestion, since lap ids are per track. */
  pickTrack(track: string): void {
    this.selected.pick(track);
  }

  pickA(id: string): void {
    this.pickedA.set(id);
  }

  pickB(id: string): void {
    this.pickedB.set(id);
  }

  pickSetup(setup: string | null): void {
    this.setup.set(setup);
  }

  // A lap picked stays while it is offered; otherwise the track's suggestion, and when the
  // setup picked leaves that out, the fastest valid lap of the setup
  private resolveA(offered: LapEntry[]): LapEntry | undefined {
    const find = (id: string | null | undefined) => offered.find((e) => e.lap.id === id);
    return (
      find(this.pickedA()) ??
      find(this.laps.value()?.defaultA) ??
      fastest(offered.filter((e) => e.lap.counts)) ??
      fastest(offered)
    );
  }

  private resolveB(offered: LapEntry[], a: LapEntry | undefined): LapEntry | undefined {
    if (this.pickedB() === 'none') {
      return undefined;
    }
    const others = offered.filter((e) => e !== a);
    const find = (id: string | null | undefined) => others.find((e) => e.lap.id === id);
    return find(this.pickedB()) ?? find(this.laps.value()?.defaultB) ?? fastest(others);
  }

  private lapParams(entry: LapEntry | undefined) {
    const track = this.track();
    return track && entry ? { track, id: entry.lap.id } : undefined;
  }

  private lap(track: string, id: string): Observable<LapData> {
    const key = `${track}\n${id}`;
    let lap = this.cache.get(key);
    if (!lap) {
      lap = this.api.lap(track, id).pipe(shareReplay(1));
      this.cache.set(key, lap);
    }
    return lap;
  }
}

function fastest(entries: LapEntry[]): LapEntry | undefined {
  return entries.reduce<LapEntry | undefined>(
    (f, e) => (!f || e.lap.time < f.lap.time ? e : f),
    undefined,
  );
}
