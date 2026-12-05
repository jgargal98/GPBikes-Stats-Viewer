import { Component, input, output } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
import {
  CornerRideDto,
  CornersDto,
  CrashDto,
  CrashValuesDto,
  TelemetryTrackDto,
} from '../api/types';
import { BrakeZone } from './map/lap-marks';
import { HostEvents, HostMessage } from '../core/host-events';
import { SelectedTrack } from '../core/selected-track';
import { ChartLine, LapChart } from './lap-chart';
import { decodeLap } from './lap-data';
import { Panel } from './panels';
import { TelemetryApi } from './telemetry-api';
import { Zoom } from './telemetry-state';
import { TelemetryView } from './telemetry-view';
import { TrackMap } from './map/track-map';
import { encodeLap, monzaLaps } from './telemetry-testing';

/** Stands in for the uPlot chart, which needs a real canvas. */
@Component({ selector: 'app-lap-chart', template: '' })
class FakeChart {
  readonly panel = input.required<Panel>();
  readonly x = input.required<Float64Array>();
  readonly lines = input.required<ChartLine[]>();
  readonly zoom = input<Zoom>(null);
  readonly zoomChange = output<Zoom>();
  readonly palette = input('');
  readonly cursor = input<number | null>(null);
  readonly cursorChange = output<number | null>();
}

// Laps of three points; each lap's time and speed grow with how slow it is
const lapTimes: Record<string, number> = {
  'm1-1': 100,
  'm1-2': 101,
  'r1-1': 107,
  'r1-2': 106,
  'r1-3': 105.5,
  'ideal|Monza|R1': 104,
};

class FakeApi {
  read: string[] = [];
  map = () =>
    of({
      venue: 'Monza',
      step: 2,
      centreX: [0, 1, 2],
      centreY: [0, 0, 0],
      centreSource: 'game',
      halfWidth: 5,
      surfaceData: true,
      sectorBoundaries: [0, 0.5, 1],
      speedTrap: null,
    });
  opened: string[] = [];
  tracks = () =>
    of<TelemetryTrackDto[]>([
      { venue: 'Monza', laps: 5, lastRidden: null },
      { venue: 'Misano', laps: 0, lastRidden: null },
    ]);
  laps = (track: string) => {
    this.opened.push(track);
    return of(monzaLaps);
  };
  lap = (_track: string, id: string) => {
    this.read.push(id);
    const t = lapTimes[id];
    return of(
      decodeLap(
        encodeLap(id, [0, t / 200, t / 100], {
          speed: [t, t + 10, t + 20],
          thr: [0, 100, 100],
          gear: [2, 3, 3],
        }),
      ),
    );
  };
  // One corner over the whole lap, ridden 0.5 s quicker by B
  corners = (_track: string, a: string, b: string | null) =>
    of<CornersDto>({
      corners: [{ min: 1, fast: false, from: 0, to: 2 }],
      a: [ride(lapTimes[a])],
      b: b === null ? null : [ride(lapTimes[b])],
    });
  crashes = () =>
    of<CrashDto[]>([
      {
        lapId: 'r1-2',
        lapNumber: 2,
        eventName: '2026-12-03_12-00-00',
        run: 1,
        at: 3,
        sector: 2,
        values: crashValues(150),
        clean: crashValues(140),
        cleanLaps: 3,
        flags: {
          speed: true,
          gear: false,
          peakLean: false,
          peakBrake: false,
          frontLock: false,
          rearSpin: false,
          rearAir: false,
        },
      },
    ]);
  excluded: [string, boolean][] = [];
  setExcluded = (lapId: string, excluded: boolean) => {
    this.excluded.push([lapId, excluded]);
    return of(undefined);
  };
  sectorChoices: [string, number, number, boolean | null][] = [];
  setSector = (lapId: string, count: number, sector: number, leftOut: boolean | null) => {
    this.sectorChoices.push([lapId, count, sector, leftOut]);
    return of(undefined);
  };
}

function ride(time: number): CornerRideDto {
  return {
    brakeOn: 0,
    brakeSpeed: 200,
    peakBrake: 9,
    rearAir: 0,
    minSpeed: 90,
    gear: 2,
    exitSpeed: 150,
    time: time / 10,
    fell: false,
  };
}

function crashValues(speed: number): CrashValuesDto {
  return {
    speed,
    gear: 3,
    throttle: 10,
    lean: 40,
    peakLean: 45,
    peakBrake: 5,
    frontLock: -5,
    rearSpin: 2,
    rearAir: 0,
  };
}

/** A line's values rounded past float32 noise. */
const values = (line: ChartLine) => [...line.values].map((v) => Math.round(v * 1e4) / 1e4);

/** Stands in for the map, which needs a real layout. */
@Component({ selector: 'app-track-map', template: '' })
class FakeMap {
  readonly map = input<unknown>();
  readonly a = input.required<unknown>();
  readonly b = input<unknown>();
  readonly zoom = input<Zoom>(null);
  readonly cursor = input<number | null>(null);
  readonly zonePicked = output<BrakeZone>();
}

describe('TelemetryView', () => {
  let api: FakeApi;

  beforeEach(() => {
    api = new FakeApi();
    TestBed.configureTestingModule({
      providers: [
        { provide: TelemetryApi, useValue: api },
        { provide: HostEvents, useValue: { sessionsChanged: new Subject<HostMessage>() } },
      ],
    });
    TestBed.overrideComponent(TelemetryView, {
      remove: { imports: [LapChart, TrackMap] },
      add: { imports: [FakeChart, FakeMap] },
    });
  });

  async function render() {
    const fixture = TestBed.createComponent(TelemetryView);
    await fixture.whenStable();
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    const charts = () =>
      fixture.debugElement
        .queryAll((d) => d.componentInstance instanceof FakeChart)
        .map((d) => d.componentInstance as FakeChart);
    const update = async () => {
      await fixture.whenStable();
      fixture.detectChanges();
    };
    return { fixture, page, charts, update };
  }

  it('compares the suggested pair, with the gap between them', async () => {
    const { page } = await render();

    const headline = page.querySelector('h2')?.textContent?.replace(/\s+/g, ' ');
    expect(headline).toContain('MGP_M1 · L1 · 1:40.000 – R1 · L3 · 1:45.500');
    expect(page.querySelector('h2 small')?.textContent).toBe('B +5.500 s');
  });

  it('draws speed, both deltas and the riding charts with data', async () => {
    const { charts } = await render();

    expect(charts().map((c) => c.panel().id)).toEqual([
      'speed',
      'delta',
      'speed-delta',
      'thr',
      'gear',
    ]);
    const delta = charts()[1].lines();
    expect(values(delta[0])).toEqual([0, 0.0275, 0.055]);
    expect(
      charts()[0]
        .lines()
        .map((l) => l.colour),
    ).toEqual(['b', 'a']);
  });

  it('starts the time delta again from zero at the left edge of a zoom', async () => {
    const { charts, update } = await render();

    charts()[0].zoomChange.emit([2, 4]);
    await update();

    expect(values(charts()[1].lines()[0])).toEqual([-0.0275, 0, 0.0275]);
    expect(charts().every((c) => c.zoom()?.[0] === 2)).toBe(true);
  });

  it('offers only the laps of the setup picked and falls back to its fastest', async () => {
    const { page, update } = await render();

    const setup = page.querySelector('.controls label:nth-child(2) select') as HTMLSelectElement;
    setup.value = 'soft';
    setup.dispatchEvent(new Event('change'));
    await update();

    const options = [
      ...page.querySelectorAll('app-lap-picker')[0].querySelectorAll('option:not([disabled])'),
    ];
    expect(options.map((o) => o.textContent?.trim())).toEqual([
      'L1 · 1:47.000',
      'L2 · 1:46.000 · crash',
      // Ideal laps are offered whatever the setup
      'R1 · sectors · 1:44.000',
    ]);
    expect(page.querySelector('h2')?.textContent).toContain(
      'R1 · L2 · 1:46.000 – R1 · L1 · 1:47.000',
    );
  });

  it('draws the best laps in grey behind A and B', async () => {
    const { page, charts, update } = await render();

    const also = page.querySelector('.controls label:nth-child(3) select') as HTMLSelectElement;
    also.value = 'best';
    also.dispatchEvent(new Event('change'));
    await update();

    expect(
      charts()[0]
        .lines()
        .map((l) => l.colour),
    ).toEqual(['ghost', 'ghost', 'b', 'a']);
    expect(
      charts()[1]
        .lines()
        .map((l) => l.colour),
    ).toEqual(['ghost', 'ghost', 'text']);
  });

  it('zooms every chart onto a sector and the map follows the cursor', async () => {
    const { page, charts, fixture, update } = await render();

    const s2 = [...page.querySelectorAll('.sectors button')].find(
      (b) => b.textContent?.trim() === 'S2',
    );
    (s2 as HTMLButtonElement).click();
    await update();
    expect(charts().every((c) => c.zoom()?.[0] === 2 && c.zoom()?.[1] === 4)).toBe(true);

    charts()[0].cursorChange.emit(1);
    await update();
    const map = fixture.debugElement.query((d) => d.componentInstance instanceof FakeMap)
      .componentInstance as FakeMap;
    expect(map.cursor()).toBe(1);

    // The same sector button again shows the whole lap
    (s2 as HTMLButtonElement).click();
    await update();
    expect(charts()[0].zoom()).toBeNull();
    expect(charts().every((c) => c.cursor() === 1)).toBe(true);
  });

  it('swaps laps A and B', async () => {
    const { page, update } = await render();

    (page.querySelector('button.swap') as HTMLButtonElement).click();
    await update();

    expect(page.querySelector('h2')?.textContent).toContain(
      'R1 · L3 · 1:45.500 – MGP_M1 · L1 · 1:40.000',
    );
  });

  it('opens an ideal lap as lap B, in purple', async () => {
    const { page, fixture, update } = await render();

    const b = page.querySelectorAll('app-lap-picker select')[1] as HTMLSelectElement;
    b.value = 'ideal|Monza|R1';
    b.dispatchEvent(new Event('change'));
    await update();

    expect(page.querySelector('h2')?.textContent).toContain('R1 ideal · 1:44.000');
    expect((fixture.nativeElement as HTMLElement).style.getPropertyValue('--b')).toBe(
      'var(--ideal)',
    );
    expect(api.read).toContain('ideal|Monza|R1');
  });

  it("lists every lap by sector with the best times and each bike's ideal laps", async () => {
    const { page } = await render();

    const table = [...page.querySelectorAll('app-sector-table tr')].map((r) =>
      [...r.querySelectorAll('td')].map((c) => c.textContent?.trim()).join(' '),
    );
    expect(table).toContain('R1 · 03/12/2026 12:00');
    expect(table).toContain('back to the pits');
    // The best lap of any bike is purple, the best sector times too
    const best = [...page.querySelectorAll('app-sector-table td.pb')].map((c) =>
      c.textContent?.trim(),
    );
    expect(best).toEqual(['50.000', '50.000', '1:40.000']);
    expect(table.some((r) => r?.startsWith('Ideal lap, sectors R1 52.750 52.750 1:45.500'))).toBe(
      true,
    );
  });

  it('leaves a lap out and flips a sector by hand', async () => {
    const { page, update } = await render();

    const row = [...page.querySelectorAll('app-sector-table tbody tr')].find((r) =>
      r.textContent?.includes('L3'),
    )!;
    (row.querySelectorAll('td.sector')[1] as HTMLElement).click();
    [...row.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Exclude')!.click();
    await update();

    expect(api.sectorChoices).toEqual([['r1-3', 2, 1, true]]);
    expect(api.excluded).toEqual([['r1-3', true]]);
  });

  it('shows how A and B ride the corner picked and where A loses most', async () => {
    const { page, charts, update } = await render();

    expect(page.querySelector('app-corner-table .summary')?.textContent).toContain(
      'A is quicker than B in every corner.',
    );
    expect(page.querySelector('app-corner-table .picker button')?.textContent).toContain('+0.55');
    (page.querySelector('app-corner-table .picker button') as HTMLButtonElement).click();
    await update();

    const rows = [...page.querySelectorAll('app-corner-table tbody tr')].map((r) =>
      r.textContent?.replace(/\s+/g, ' ').trim(),
    );
    expect(rows[0]).toContain('A L1');
    expect(rows[1]).toContain('+0.550');
    expect(charts()[0].zoom()).toEqual([0, 4]);
  });

  it('lists crashes, flags what stands out and shows one against the best clean lap', async () => {
    const { page, charts, update } = await render();

    const cells = [...page.querySelectorAll('app-crash-table tbody td')];
    const speed = cells.find((c) => c.textContent?.trim() === '150')!;
    expect(speed.classList).toContain('warn');
    expect(speed.getAttribute('title')).toBe('Laps without a crash here: 140');

    (page.querySelector('app-crash-table button') as HTMLButtonElement).click();
    await update();
    expect(page.querySelector('h2')?.textContent).toContain(
      'R1 · L2 · 1:46.000 – MGP_M1 · L1 · 1:40.000',
    );
    expect(charts()[0].zoom()).toEqual([0, 6]);
  });

  it('opens the last ridden track, then the one picked in the Track tab', async () => {
    const { update } = await render();
    expect(api.opened).toEqual(['Monza']);

    TestBed.inject(SelectedTrack).pick('MISANO');
    await update();
    expect(api.opened.at(-1)).toBe('Misano');
  });

  it('compares nothing when lap B is set to none', async () => {
    const { page, charts, update } = await render();

    const b = page.querySelectorAll('app-lap-picker select')[1] as HTMLSelectElement;
    b.value = 'none';
    b.dispatchEvent(new Event('change'));
    await update();

    expect(charts().map((c) => c.panel().id)).toEqual(['speed', 'thr', 'gear']);
    expect(api.read).toContain('m1-1');
  });
});
