import { Component, inject } from '@angular/core';
import { AppearanceMenu } from './appearance/appearance-menu';
import { Navigation, View } from './core/navigation';
import { DuelView } from './records/duel-view';
import { TrackView } from './records/track-view';
import { SessionList } from './sessions/session-list';
import { TelemetryView } from './telemetry/telemetry-view';

@Component({
  selector: 'app-root',
  imports: [SessionList, TelemetryView, TrackView, DuelView, AppearanceMenu],
  template: `
    <header>
      <h1>GPBikes Stats</h1>
      <nav class="tabs" aria-label="View">
        @for (tab of tabs; track tab.view) {
          <button
            type="button"
            [attr.aria-pressed]="navigation.view() === tab.view"
            (click)="navigation.open(tab.view)"
          >
            {{ tab.label }}
          </button>
        }
      </nav>
      <app-appearance-menu />
    </header>
    <main>
      @switch (navigation.view()) {
        @case ('sessions') {
          <app-session-list />
        }
        @case ('telemetry') {
          <app-telemetry-view />
        }
        @case ('track') {
          <app-track-view />
        }
        @case ('duel') {
          <app-duel-view />
        }
      }
    </main>
  `,
  styles: `
    header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
      padding: 12px 24px;
      border-bottom: 1px solid var(--line);
    }
    h1 {
      margin: 0 auto 0 0;
      font-size: 1.125rem;
      font-weight: 600;
    }
    .tabs {
      display: flex;
      border: 1px solid var(--line);
      border-radius: 6px;
      overflow: hidden;
    }
    .tabs button {
      border: 0;
      border-radius: 0;
      background: transparent;
      padding: 6px 14px;
    }
    .tabs button[aria-pressed='true'] {
      background: var(--panel);
      box-shadow: inset 0 -2px var(--b);
    }
    main {
      padding: 16px 24px;
    }
  `,
})
export class App {
  protected readonly navigation = inject(Navigation);
  protected readonly tabs: { view: View; label: string }[] = [
    { view: 'sessions', label: 'Sessions' },
    { view: 'telemetry', label: 'Telemetry' },
    { view: 'track', label: 'Track' },
    { view: 'duel', label: 'Compare bikes' },
  ];
}
