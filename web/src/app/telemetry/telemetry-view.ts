import { Component, computed, inject } from '@angular/core';
import { gap, lapTime, selected } from '../shared/format';
import { ecuSettings } from './ecu';
import { ChartLine, LapChart } from './lap-chart';
import { LapData } from './lap-data';
import { GhostMode, Pick, isIdeal, lapName, pickId, pickTime, pickerSessions } from './lap-list';
import { LapPicker } from './lap-picker';
import { CornerTable } from './tables/corner-table';
import { CrashTable } from './tables/crash-table';
import { SectorTable } from './tables/sector-table';
import { BrakeZone } from './map/lap-marks';
import { TrackMap } from './map/track-map';
import {
  EcuBit,
  Panel,
  Series,
  aidSeconds,
  deltaPanel,
  groups,
  lapStats,
  seriesOf,
  speedDelta,
  speedDeltaPanel,
  speedPanel,
  timeDelta,
} from './panels';
import { TelemetryState, Zoom, sectorCounts } from './telemetry-state';

/** Telemetry of a track: two laps compared along the lap distance, chart by chart. */
@Component({
  selector: 'app-telemetry-view',
  imports: [LapChart, LapPicker, TrackMap, SectorTable, CornerTable, CrashTable],
  host: {
    // An ideal lap takes purple, as the best times do in the sector table
    '[style.--a]': "idealA() ? 'var(--ideal)' : null",
    '[style.--b]': "idealB() ? 'var(--ideal)' : null",
  },
  templateUrl: './telemetry-view.html',
  styleUrl: './telemetry-view.css',
})
export class TelemetryView {
  protected readonly state = inject(TelemetryState);

  protected readonly sessions = computed(() => pickerSessions(this.state.offered()));
  protected readonly idealA = computed(() => !!this.state.a() && isIdeal(this.state.a()!));
  protected readonly idealB = computed(() => !!this.state.b() && isIdeal(this.state.b()!));
  /** Changes when laps A or B turn purple, so the charts draw with the new colours. */
  protected readonly palette = computed(() => `${this.idealA()}|${this.idealB()}`);
  protected readonly sectorCounts = sectorCounts;
  protected readonly lapA = computed(() => this.state.lapA.value());
  /** Lap B's data, once it matches the lap picked (none when comparing nothing). */
  protected readonly lapB = computed(() => (this.state.b() ? this.state.lapB.value() : undefined));
  private readonly ghosts = computed(() =>
    this.state.ghostMode() === 'none' ? [] : (this.state.ghosts.value() ?? []),
  );

  /** The map's data; none when the track has no clean lap to model it from. */
  protected readonly map = computed(() =>
    this.state.map.hasValue() ? this.state.map.value() : undefined,
  );

  /** A zoom on each sector, from the map's sector boundaries. */
  protected readonly sectorZooms = computed(() => {
    const [a, bounds] = [this.lapA(), this.map()?.sectorBoundaries];
    if (!a || !bounds) {
      return [];
    }
    const length = (a.points - 1) * a.step;
    return bounds.slice(1).map((to, k) => ({
      label: `S${k + 1}`,
      zoom: [bounds[k] * length, to * length] as const,
    }));
  });

  /** Distance of each point from the finish line, metres. */
  protected readonly x = computed(() => {
    const a = this.lapA();
    return a ? Float64Array.from({ length: a.points }, (_, i) => i * a.step) : null;
  });

  /** The chart tabs with data for laps A or B, and the one open. */
  protected readonly groups = computed(() =>
    groups.filter((g) => g.panels.some((p) => this.hasData(p))),
  );
  protected readonly group = computed(
    () => this.groups().find((g) => g.id === this.state.group()) ?? this.groups()[0],
  );

  protected readonly speed = computed(() => this.valueLines(speedPanel));
  /** The open tab's charts; recomputed only when the laps change, not on zoom. */
  protected readonly charts = computed(() =>
    (this.group()?.panels ?? [])
      .filter((p) => this.hasData(p))
      .map((panel) => ({ panel, lines: this.valueLines(panel) })),
  );

  /**
   * B's time minus A's, and each grey lap's. When zoomed they start again from zero at
   * the left edge, so they show what is gained or lost inside the stretch.
   */
  protected readonly delta = computed(() => {
    const [a, b] = [this.lapA(), this.lapB()];
    if (!a || !b) {
      return null;
    }
    const base = baseIndex(this.state.zoom(), a);
    return [
      ...this.ghosts().map((g) => ({
        values: rebase(timeDelta(a, g), base),
        colour: 'ghost' as const,
      })),
      { values: rebase(timeDelta(a, b), base), colour: 'text' as const },
    ];
  });
  protected readonly speedDelta = computed(() => {
    const [a, b] = [this.lapA(), this.lapB()];
    const values = a && b ? speedDelta(a, b) : null;
    return values ? [{ values, colour: 'text' as const }] : null;
  });

  /** B's lap time minus A's. */
  protected readonly gapB = computed(() => {
    const [a, b] = [this.state.a(), this.state.b()];
    return a && b ? pickTime(b) - pickTime(a) : null;
  });

  protected readonly stats = computed(() => {
    const row = (pick: Pick | undefined, lap: LapData | undefined, colour: 'a' | 'b') =>
      pick && lap
        ? {
            colour,
            pick,
            time: pickTime(pick),
            speedTrap: isIdeal(pick) ? null : pick.lap.speedTrap,
            stats: lapStats(lap),
          }
        : null;
    return [row(this.state.a(), this.lapA(), 'a'), row(this.state.b(), this.lapB(), 'b')].filter(
      (r) => r !== null,
    );
  });

  protected readonly ecu = computed(() => {
    const row = (pick: Pick | undefined, lap: LapData | undefined, colour: 'a' | 'b') =>
      pick && lap
        ? {
            colour,
            name: lapName(pick),
            // An ideal lap is stitched from several laps, so it has no settings of its own
            settings: isIdeal(pick) ? null : ecuSettings(pick.lap.ecuStart, pick.lap.ecuEnd),
            seconds: [EcuBit.tractionControl, EcuBit.engineBrake, EcuBit.antiWheelie].map((bit) =>
              aidSeconds(lap, bit),
            ),
          }
        : null;
    return [row(this.state.a(), this.lapA(), 'a'), row(this.state.b(), this.lapB(), 'b')].filter(
      (r) => r !== null,
    );
  });

  protected readonly deltaPanel = deltaPanel;
  protected readonly speedPanel = speedPanel;
  protected readonly speedDeltaPanel = speedDeltaPanel;
  protected readonly lapName = lapName;
  protected readonly lapTime = lapTime;
  protected readonly gap = gap;
  protected readonly selected = selected;

  protected idOf(pick: Pick | undefined): string | undefined {
    return pick ? pickId(pick) : undefined;
  }

  protected pickSetup(value: string): void {
    this.state.pickSetup(value === '' ? null : value);
  }

  protected pickGhosts(value: string): void {
    this.state.ghostMode.set(value as GhostMode);
  }

  protected zoomTo(zoom: Zoom): void {
    this.state.zoom.set(zoom);
  }

  /** A sector button zooms onto it; the same button again shows the whole lap. */
  protected zoomToSector(zoom: Zoom): void {
    this.state.zoom.set(this.isZoom(zoom) ? null : zoom);
  }

  /** A braking zone picked on the map: zoom from 120 m before it to 120 m after the throttle opens. */
  protected showZone(zone: BrakeZone): void {
    const a = this.lapA();
    if (!a) {
      return;
    }
    const end = zone.gas >= 0 ? zone.gas * a.step : zone.start * a.step + 150;
    this.state.zoom.set([
      Math.max(0, zone.start * a.step - 120),
      Math.min((a.points - 1) * a.step, end + 120),
    ]);
    this.state.cursor.set(zone.start);
  }

  protected pickSectors(value: string): void {
    this.state.sectors.set(Number(value));
  }

  protected isZoom(zoom: Zoom): boolean {
    const current = this.state.zoom();
    return !!current && !!zoom && current[0] === zoom[0] && current[1] === zoom[1];
  }

  // Lines of a value chart: the grey laps first so that B and then A are drawn on top
  private valueLines(panel: Panel): ChartLine[] {
    const line = (values: Series | null, colour: ChartLine['colour']) =>
      values ? [{ values, colour }] : [];
    return [
      ...this.ghosts().flatMap((g) => line(seriesOf(panel, g), 'ghost')),
      ...line(seriesOf(panel, this.lapB()), 'b'),
      ...line(seriesOf(panel, this.lapA()), 'a'),
    ];
  }

  private hasData(panel: Panel): boolean {
    return !!(seriesOf(panel, this.lapA()) ?? seriesOf(panel, this.lapB()));
  }
}

/** Index of the zoom's left edge; 0 for the whole lap. */
function baseIndex(zoom: Zoom, lap: LapData): number {
  return zoom ? Math.max(0, Math.min(lap.points - 1, Math.round(zoom[0] / lap.step))) : 0;
}

function rebase(values: Float64Array, base: number): Float64Array {
  const shift = values[base];
  return base === 0 || shift === 0 ? values : values.map((v) => v - shift);
}
