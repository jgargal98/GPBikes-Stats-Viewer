import { TestBed } from '@angular/core/testing';
import { Observable, Subject, of } from 'rxjs';
import { SessionsApi } from '../api/sessions-api';
import { SessionDto } from '../api/types';
import { HostEvents, HostMessage } from '../core/host-events';
import { SessionList } from './session-list';

const misano: SessionDto = {
  eventName: '2026-12-03_12-11-17.jsonl',
  track: 'Misano',
  bike: 'Yamaha YZF-R1M 2021',
  start: '2026-12-03T12:11:17',
  plugin: 'gpbstats 1.1',
  supported: true,
  runs: 2,
  timedLaps: 3,
  bestLap: 100.417,
  crashes: 1,
};

/** An API that serves a list the test controls and records deletions. */
class FakeApi {
  sessions: SessionDto[] = [misano];
  deleted: string[] = [];

  list(): Observable<SessionDto[]> {
    return of(this.sessions);
  }

  delete(eventName: string): Observable<void> {
    this.deleted.push(eventName);
    this.sessions = this.sessions.filter((s) => s.eventName !== eventName);
    return of(undefined);
  }
}

describe('SessionList', () => {
  let api: FakeApi;
  let host: Subject<HostMessage>;

  beforeEach(() => {
    api = new FakeApi();
    host = new Subject<HostMessage>();
    TestBed.configureTestingModule({
      providers: [
        { provide: SessionsApi, useValue: api },
        { provide: HostEvents, useValue: { sessionsChanged: host.asObservable() } },
      ],
    });
  });

  async function render() {
    const fixture = TestBed.createComponent(SessionList);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  /** Each row's cells, text only. */
  function rows(page: HTMLElement): string[][] {
    return [...page.querySelectorAll('tbody tr')].map((r) =>
      [...r.querySelectorAll('td')].map((c) => c.textContent?.trim() ?? ''),
    );
  }

  function button(page: HTMLElement, label: string): HTMLButtonElement {
    const found = [...page.querySelectorAll('button')].find((b) => b.textContent?.trim() === label);
    if (!found) {
      throw new Error(`No "${label}" button`);
    }
    return found;
  }

  it('lists the sessions with their best lap', async () => {
    const { page } = await render();

    expect(rows(page)).toEqual([
      ['03/12/2026 12:11', 'Misano', 'Yamaha YZF-R1M 2021', '2', '3', '1:40.417', '1', 'Delete'],
    ]);
  });

  it('asks before deleting and deletes on confirmation', async () => {
    const { fixture, page } = await render();

    button(page, 'Delete').click();
    await fixture.whenStable();
    expect(page.textContent).toContain('Send both files to the Recycle Bin?');
    expect(api.deleted).toEqual([]);

    button(page, 'Delete').click();
    await fixture.whenStable();
    expect(api.deleted).toEqual(['2026-12-03_12-11-17.jsonl']);
    expect(page.textContent).toContain('No sessions yet');
  });

  it('does not delete when cancelled', async () => {
    const { fixture, page } = await render();

    button(page, 'Delete').click();
    await fixture.whenStable();
    button(page, 'Cancel').click();
    await fixture.whenStable();

    expect(api.deleted).toEqual([]);
    expect(page.textContent).not.toContain('Recycle Bin');
  });

  it('reloads when the window reports a change in the folder', async () => {
    const { fixture, page } = await render();

    api.sessions = [
      misano,
      { ...misano, eventName: '2026-12-04_10-00-00.jsonl', start: '2026-12-04T10:00:00' },
    ];
    host.next({ type: 'sessions-changed' });
    await fixture.whenStable();

    expect(rows(page).length).toBe(2);
  });
});
