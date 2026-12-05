import { Injectable, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Observable, forkJoin, shareReplay } from 'rxjs';
import { HostEvents } from '../core/host-events';
import { SelectedTrack, sameTrack } from '../core/selected-track';
import { LapData } from './lap-data';
import {
  GhostMode,
  LapEntry,
  Pick,
  ghostIds,
  lapEntries,
  pickId,
  setups,
  withSetup,
} from './lap-list';
import { groups } from './panels';
import { TelemetryApi } from './telemetry-api';

/** Stretch of the lap shown, in metres from the finish line; null shows it all. */
export type Zoom = readonly [number, number] | null;

/** Counts of equal-length sectors the rider can pick where the game recorded no splits. */
export const sectorCounts = [3, 4, 5, 6, 8];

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

  /** Equal-length sectors where the game recorded no splits. */
  readonly sectors = signal(4);
  private readonly trackParams = computed(() => {
    const track = this.track();
    return track ? { track, sectors: this.sectors() } : undefined;
  });

  readonly laps = rxResource({
    params: () => this.trackParams(),
    stream: ({ params }) => this.api.laps(params.track, params.sectors),
  });

  /** The track as the map draws it; missing when the track has no clean lap. */
  readonly map = rxResource({
    params: () => this.trackParams(),
    stream: ({ params }) => this.api.map(params.track, params.sectors),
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
  /** Each bike's ideal laps on the track, which open as A or B too. */
  readonly ideals = computed(() =>
    (this.laps.value()?.idealLaps ?? []).map((ideal) => ({ ideal })),
  );

  private readonly pickedA = signal<string | null>(null);
  /** 'none' when the rider looks at lap A alone. */
  private readonly pickedB = signal<string | null>(null);
  readonly a = computed(() => this.resolveA(this.offered()));
  readonly b = computed(() => this.resolveB(this.offered(), this.a()));

  readonly ghostMode = signal<GhostMode>('none');
  readonly group = signal(groups[0].id);
  /** Whole lap again on another track or sector split. */
  readonly zoom = linkedSignal<Zoom>(() => {
    this.trackParams();
    return null;
  });
  /** Point of the lap under the cursor, shared by the charts and the map. */
  readonly cursor = linkedSignal<number | null>(() => {
    this.track();
    return null;
  });

  readonly lapA = rxResource({
    params: () => this.lapParams(this.a()),
    stream: ({ params }) => this.lap(params.id),
  });
  readonly lapB = rxResource({
    params: () => this.lapParams(this.b()),
    stream: ({ params }) => this.lap(params.id),
  });
  readonly ghosts = rxResource({
    params: () => {
      const ids = ghostIds(this.offered(), this.ghostMode(), this.a(), this.b());
      return this.trackParams() && ids.length ? { ids } : undefined;
    },
    stream: ({ params }) => forkJoin(params.ids.map((id) => this.lap(id))),
  });

  /** Corners of lap A, and how A and B ride them. */
  readonly corners = rxResource({
    params: () => {
      const [track, a, b] = [this.trackParams(), this.a(), this.b()];
      return track && a ? { ...track, a: pickId(a), b: b ? pickId(b) : null } : undefined;
    },
    stream: ({ params }) => this.api.corners(params.track, params.a, params.b, params.sectors),
  });

  /** Every crash on the track. */
  readonly crashes = rxResource({
    params: () => this.trackParams(),
    stream: ({ params }) => this.api.crashes(params.track, params.sectors),
  });

  /** Laps already read, by id, so moving between laps does not read them again. */
  private cache = new Map<string, Observable<LapData>>();

  constructor() {
    // A session recorded or deleted changes the laps; a lap's own data does not change
    // unless its file is rewritten, so the cache starts again too
    inject(HostEvents).sessionsChanged.subscribe(() => {
      this.cache = new Map();
      this.tracks.reload();
      this.reloadTrack();
    });
  }

  /** Laps A and B start again from the track's suggestion, since lap ids are per track. */
  pickTrack(track: string): void {
    this.selected.pick(track);
  }

  pickA(id: string): void {
    this.showSetupOf(id);
    this.pickedA.set(id);
  }

  pickB(id: string): void {
    this.showSetupOf(id);
    this.pickedB.set(id);
  }

  // A lap picked from a table may be of a setup the filter hides: the filter then goes
  private showSetupOf(id: string): void {
    if (
      !this.offered().some((e) => e.lap.id === id) &&
      this.entries().some((e) => e.lap.id === id)
    ) {
      this.setup.set(null);
    }
  }

  /** Lap A becomes B and B becomes A; with nothing to compare there is nothing to swap. */
  swap(): void {
    const [a, b] = [this.a(), this.b()];
    if (a && b) {
      this.pickedA.set(pickId(b));
      this.pickedB.set(pickId(a));
    }
  }

  pickSetup(setup: string | null): void {
    this.setup.set(setup);
  }

  /** Leaves a lap out of bests and ideal laps, or counts it again. */
  setExcluded(lapId: string, excluded: boolean): void {
    this.api.setExcluded(lapId, excluded).subscribe(() => this.choicesChanged());
  }

  /**
   * Flips a sector against what it does now: counted becomes left out and the other way
   * round. A choice that agrees with the automatic verdict is dropped.
   */
  toggleSector(lapId: string, sector: number, auto: boolean, choice: boolean | null): void {
    const leftOut = !(choice ?? auto);
    const sectors = this.laps.value()?.sectorBoundaries.length ?? 1;
    this.api
      .setSector(lapId, sectors - 1, sector, leftOut === auto ? null : leftOut)
      .subscribe(() => this.choicesChanged());
  }

  // Bests, ideal laps and crash references follow the choices; ridden laps do not change
  private choicesChanged(): void {
    for (const key of [...this.cache.keys()].filter((k) => k.includes('ideal'))) {
      this.cache.delete(key);
    }
    this.reloadTrack();
    for (const lap of [this.lapA, this.lapB]) {
      lap.reload();
    }
  }

  private reloadTrack(): void {
    this.laps.reload();
    this.map.reload();
    this.corners.reload();
    this.crashes.reload();
  }

  // A lap picked stays while it is offered; otherwise the track's suggestion, and when the
  // setup picked leaves that out, the fastest valid lap of the setup
  private resolveA(offered: LapEntry[]): Pick | undefined {
    const find = (id: string | null | undefined) => this.find(offered, id);
    return (
      find(this.pickedA()) ??
      find(this.laps.value()?.defaultA) ??
      fastest(offered.filter((e) => e.lap.counts)) ??
      fastest(offered)
    );
  }

  private resolveB(offered: LapEntry[], a: Pick | undefined): Pick | undefined {
    if (this.pickedB() === 'none') {
      return undefined;
    }
    const others = offered.filter((e) => e !== a);
    const picked = this.find(others, this.pickedB());
    return (
      (picked && picked !== a ? picked : undefined) ??
      others.find((e) => e.lap.id === this.laps.value()?.defaultB) ??
      fastest(others)
    );
  }

  // A ridden lap among those offered, or one of the track's ideal laps
  private find(offered: LapEntry[], id: string | null | undefined): Pick | undefined {
    return offered.find((e) => e.lap.id === id) ?? this.ideals().find((i) => i.ideal.id === id);
  }

  private lapParams(pick: Pick | undefined) {
    return this.trackParams() && pick ? { id: pickId(pick) } : undefined;
  }

  private lap(id: string): Observable<LapData> {
    const { track, sectors } = this.trackParams()!;
    // An ideal lap depends on the sector split; a ridden one does not
    const key = `${track}\n${id.startsWith('ideal') ? sectors : ''}\n${id}`;
    let lap = this.cache.get(key);
    if (!lap) {
      lap = this.api.lap(track, id, sectors).pipe(shareReplay(1));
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
