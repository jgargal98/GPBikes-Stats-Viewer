import { Injectable, signal } from '@angular/core';

export type View = 'sessions' | 'telemetry' | 'track' | 'duel';

/** Which tab is open; views can switch it, e.g. a bike picked on a track opens the comparison. */
@Injectable({ providedIn: 'root' })
export class Navigation {
  readonly view = signal<View>('sessions');

  open(view: View): void {
    this.view.set(view);
  }
}
