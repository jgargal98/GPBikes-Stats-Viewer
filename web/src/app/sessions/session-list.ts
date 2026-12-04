import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SessionsApi } from '../api/sessions-api';
import { SessionDto } from '../api/types';
import { HostEvents } from '../core/host-events';
import { dateTime, lapTime } from '../shared/format';

/** The sessions in the plugin's folder, kept up to date as new ones are recorded. */
@Component({
  selector: 'app-session-list',
  templateUrl: './session-list.html',
  styleUrl: './session-list.css',
})
export class SessionList {
  private readonly api = inject(SessionsApi);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly sessions = signal<SessionDto[]>([]);
  protected readonly loaded = signal(false);
  protected readonly error = signal<string | null>(null);
  /** The session whose deletion is waiting for confirmation. */
  protected readonly confirming = signal<string | null>(null);

  protected readonly lapTime = lapTime;
  protected readonly dateTime = dateTime;

  constructor() {
    this.load();
    inject(HostEvents)
      .sessionsChanged.pipe(takeUntilDestroyed())
      .subscribe(() => this.load());
  }

  protected askDelete(session: SessionDto): void {
    this.confirming.set(session.eventName);
  }

  protected cancelDelete(): void {
    this.confirming.set(null);
  }

  protected confirmDelete(session: SessionDto): void {
    this.confirming.set(null);
    this.api
      .delete(session.eventName)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.load(),
        error: () => this.error.set(`Could not delete the session of ${dateTime(session.start)}.`),
      });
  }

  private load(): void {
    this.api
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (sessions) => {
          this.sessions.set(sessions);
          this.error.set(null);
          this.loaded.set(true);
        },
        error: () => this.error.set('Could not read the sessions folder.'),
      });
  }
}
