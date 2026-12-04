import { Injectable, signal } from '@angular/core';

/**
 * The track the rider picked last, in the Telemetry or the Track tab, so both show the same
 * one. Tracks are matched by name, ignoring case and spaces around it, since telemetry and
 * records.ini name them the same way.
 */
@Injectable({ providedIn: 'root' })
export class SelectedTrack {
  readonly name = signal<string | null>(null);

  pick(name: string): void {
    this.name.set(name);
  }
}

/** The track in a list that has the given name, if any. */
export function sameTrack<T>(
  tracks: readonly T[],
  name: string | null,
  nameOf: (t: T) => string,
): T | undefined {
  const key = name?.trim().toLowerCase();
  return key === undefined ? undefined : tracks.find((t) => nameOf(t).trim().toLowerCase() === key);
}
