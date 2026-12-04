import {
  ConditionsDto,
  TelemetryLapDto,
  TelemetryRunDto,
  TelemetrySessionDto,
  TrackLapsDto,
} from '../api/types';
import { dateTime, lapTime } from '../shared/format';

/** A lap with the session and run it belongs to. */
export interface LapEntry {
  lap: TelemetryLapDto;
  run: TelemetryRunDto;
  session: TelemetrySessionDto;
}

/** Laps drawn in grey behind A and B. */
export type GhostMode = 'none' | 'best' | 'session';

/** A session in the lap pickers, with a heading per run (an exit from the pits). */
export interface PickerSession {
  label: string;
  runs: { label: string; laps: LapEntry[] }[];
}

/** Every lap of the track: sessions newest first, runs and laps as ridden. */
export function lapEntries(track: TrackLapsDto | undefined): LapEntry[] {
  return (track?.sessions ?? []).flatMap((session) =>
    session.runs.flatMap((run) => run.laps.map((lap) => ({ lap, run, session }))),
  );
}

/** Name of the setup a run used; the game's default setup has none. */
export function setupName(conditions: ConditionsDto): string {
  return conditions.setup ?? 'Default';
}

/** Setups ridden on the track, in the order they first appear. */
export function setups(entries: LapEntry[]): string[] {
  return [...new Set(entries.map((e) => setupName(e.run.conditions)))];
}

/** Laps ridden with a setup; null keeps them all. */
export function withSetup(entries: LapEntry[], setup: string | null): LapEntry[] {
  return setup === null ? entries : entries.filter((e) => setupName(e.run.conditions) === setup);
}

/** The pickers' groups: one per session, each run with its conditions. */
export function pickerSessions(entries: LapEntry[]): PickerSession[] {
  const sessions = new Map<TelemetrySessionDto, Map<TelemetryRunDto, LapEntry[]>>();
  for (const entry of entries) {
    const runs = sessions.get(entry.session) ?? new Map<TelemetryRunDto, LapEntry[]>();
    sessions.set(entry.session, runs);
    runs.set(entry.run, [...(runs.get(entry.run) ?? []), entry]);
  }
  return [...sessions].map(([session, runs]) => ({
    label: `${session.bike} · ${dateTime(session.start)}`,
    runs: [...runs].map(([run, laps]) => ({ label: runLabel(run), laps })),
  }));
}

/** e.g. "Run 2 · practice · sunny, air 24 °C, track 31 °C · setup Monza (modified)". */
export function runLabel(run: TelemetryRunDto): string {
  const c = run.conditions;
  const setup = `setup ${setupName(c)}${c.setupModified ? ' (modified)' : ''}`;
  return [
    `Run ${run.number}`,
    c.session.toLowerCase(),
    `${c.weather.toLowerCase()}, air ${c.airTemperature.toFixed(0)} °C, track ${c.trackTemperature.toFixed(0)} °C`,
    setup,
  ].join(' · ');
}

/** e.g. "L4 · 1:47.609 · cut short". */
export function lapLabel(lap: TelemetryLapDto): string {
  const flags = [
    lap.invalid ? 'invalid' : '',
    lap.cutShort ? 'cut short' : '',
    lap.crashed ? 'crash' : '',
  ];
  return [`L${lap.number}`, lapTime(lap.time), ...flags.filter(Boolean)].join(' · ');
}

/** e.g. "R1 · L4 · 1:47.609". */
export function lapName(entry: LapEntry): string {
  return `${entry.session.bike} · L${entry.lap.number} · ${lapTime(entry.lap.time)}`;
}

/**
 * Laps drawn in grey behind A and B: the five fastest without a crash among those
 * offered, or the rest of A's session.
 */
export function ghostIds(
  entries: LapEntry[],
  mode: GhostMode,
  a: LapEntry | undefined,
  b: LapEntry | undefined,
): string[] {
  const others = entries.filter((e) => e !== a && e !== b);
  switch (mode) {
    case 'best':
      return others
        .filter((e) => !e.lap.crashed)
        .sort((x, y) => x.lap.time - y.lap.time)
        .slice(0, 5)
        .map((e) => e.lap.id);
    case 'session':
      return others.filter((e) => e.session === a?.session).map((e) => e.lap.id);
    default:
      return [];
  }
}
