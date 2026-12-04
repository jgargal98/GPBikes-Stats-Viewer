import { Type, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
import { DuelDto, RecordsDto, TrackRecordsDto } from '../api/types';
import { HostEvents, HostMessage } from '../core/host-events';
import { Navigation } from '../core/navigation';
import { SelectedTrack } from '../core/selected-track';
import { TelemetryState } from '../telemetry/telemetry-state';
import { DuelView } from './duel-view';
import { RecordsApi } from './records-api';
import { TrackView } from './track-view';

const summary: RecordsDto = {
  source: 'records.ini',
  count: 3,
  tracks: ['Monza'],
  latestTrack: 'Monza',
  categories: ['MotoGP', 'Stock superbike', 'Other'],
  bikes: [
    { id: 'MGP_M1', name: 'MGP M1', category: 'MotoGP' },
    { id: 'R1', name: 'R1', category: 'Stock superbike' },
    { id: 'RSV4', name: 'RSV4', category: 'Stock superbike' },
  ],
};

const monza: TrackRecordsDto = {
  track: 'Monza',
  laps: [
    { bike: 'MGP_M1', name: 'MGP M1', category: 'MotoGP', time: 100, setAt: 0 },
    { bike: 'R1', name: 'R1', category: 'Stock superbike', time: 107.609, setAt: 0 },
    { bike: 'RSV4', name: 'RSV4', category: 'Stock superbike', time: 108, setAt: 0 },
  ],
  ladder: [
    { bike: 'MGP_M1', name: 'MGP M1', category: 'MotoGP', time: 100, setAt: 0 },
    { bike: 'R1', name: 'R1', category: 'Stock superbike', time: 107.609, setAt: 0 },
  ],
  defaultA: 'MGP_M1',
  defaultB: 'R1',
};

/** Serves fixed records and records what the views ask for. */
class FakeApi {
  duels: [string, string][] = [];
  categories: [string, string | null][] = [];
  summary = () => of(summary);
  track = () => of(monza);
  duel = (a: string, b: string) => {
    this.duels.push([a, b]);
    const result: DuelDto = {
      a,
      b,
      tracks: [{ track: 'Monza', timeA: 100, timeB: 107.609, difference: -7.609 }],
      winsA: 1,
      winsB: 0,
      averageDifference: -7.609,
      relativeDifference: -0.0707,
      tracksA: 1,
      tracksB: 1,
    };
    return of(result);
  };
  setCategory = (bike: string, category: string | null) => {
    this.categories.push([bike, category]);
    return of(undefined);
  };
}

describe('records views', () => {
  let api: FakeApi;
  let telemetryTrack: ReturnType<typeof signal<string | null>>;

  beforeEach(() => {
    api = new FakeApi();
    telemetryTrack = signal<string | null>(null);
    TestBed.configureTestingModule({
      providers: [
        { provide: RecordsApi, useValue: api },
        { provide: HostEvents, useValue: { recordsChanged: new Subject<HostMessage>() } },
        // The track open in Telemetry, which the Track tab shows until another is picked
        { provide: TelemetryState, useValue: { track: telemetryTrack } },
      ],
    });
  });

  async function render<T>(component: Type<T>) {
    const fixture = TestBed.createComponent(component);
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  it('shows the fastest bike of the newest track and a rung per category', async () => {
    const { page } = await render(TrackView);

    expect(page.querySelector('h2')?.textContent).toContain(
      'Monza: fastest is the MGP M1, 1:40.000',
    );
    expect([...page.querySelectorAll('.rung .t')].map((t) => t.textContent?.trim())).toEqual([
      '1:40.000',
      '1:47.609',
    ]);
  });

  it('shows the track open in Telemetry and shares the one picked here', async () => {
    api.track = (name?: string) => of({ ...monza, track: name ?? 'Monza' });
    telemetryTrack.set('monza ');
    const { page } = await render(TrackView);
    expect(page.querySelector('h2')?.textContent).toContain('Monza:');

    const select = page.querySelector('.controls select') as HTMLSelectElement;
    select.value = 'Monza';
    select.dispatchEvent(new Event('change'));
    expect(TestBed.inject(SelectedTrack).name()).toBe('Monza');
  });

  it('filters the table by category with gaps within it', async () => {
    const { fixture, page } = await render(TrackView);

    const chip = [...page.querySelectorAll('.chips button')].find(
      (b) => b.textContent?.trim() === 'Stock superbike',
    );
    (chip as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    const rows = [...page.querySelectorAll('tbody tr')].map((r) =>
      [...r.querySelectorAll('td')].slice(0, 5).map((c) => c.textContent?.trim()),
    );
    expect(rows).toEqual([
      ['1', 'R1', 'Stock superbike', '1:47.609', '—'],
      ['2', 'RSV4', 'Stock superbike', '1:48.000', '+0.391'],
    ]);
  });

  it('opens the comparison against a bike picked on the ladder', async () => {
    const { fixture, page } = await render(TrackView);

    (page.querySelectorAll('.rung')[1] as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(TestBed.inject(Navigation).view()).toBe('duel');
    expect(api.duels.at(-1)).toEqual(['MGP_M1', 'R1']);
  });

  it('saves a category picked by hand', async () => {
    const { page } = await render(TrackView);

    const select = page.querySelector('.cats select') as HTMLSelectElement;
    select.value = 'Other';
    select.dispatchEvent(new Event('change'));

    expect(api.categories).toEqual([['MGP_M1', 'Other']]);
  });

  it('compares the suggested pair and names the faster bike', async () => {
    const { page } = await render(DuelView);

    expect(page.querySelector('h2')?.textContent?.replace(/\s+/g, ' ')).toContain(
      'MGP M1 is faster by 7.609 s per lap on average',
    );
    expect(page.querySelector('.score')?.textContent?.replace(/\s+/g, ' ')).toContain('−7.1%');
  });
});
