// Test helpers shared by the telemetry specs

import { TelemetryLapDto, TelemetryRunDto, TrackLapsDto } from '../api/types';

/** Builds a lap the way the app's LapBinary.Encode does. */
export function encodeLap(
  id: string,
  time: number[],
  channels: Record<string, number[]>,
): ArrayBuffer {
  const header = new TextEncoder().encode(
    JSON.stringify({
      id,
      points: time.length,
      step: 2,
      trackLength: 2 * time.length,
      channels: Object.keys(channels),
    }),
  );
  const headerLength = Math.ceil(header.length / 4) * 4;
  const arrays = [time, ...Object.values(channels)];
  const buffer = new ArrayBuffer(4 + headerLength + 4 * time.length * arrays.length);
  const view = new DataView(buffer);
  view.setInt32(0, headerLength, true);
  new Uint8Array(buffer, 4, headerLength).fill(32).set(header);
  let at = 4 + headerLength;
  for (const values of arrays) {
    for (const v of values) {
      view.setFloat32(at, v, true);
      at += 4;
    }
  }
  return buffer;
}

/** A lap as the laps endpoint lists it. */
export function lapDto(
  id: string,
  number: number,
  time: number,
  extra: Partial<TelemetryLapDto> = {},
): TelemetryLapDto {
  return {
    id,
    number,
    time,
    invalid: false,
    crashed: false,
    cutShort: false,
    counts: true,
    // Two sectors of half the lap each
    sectorTimes: [time / 2, time / 2],
    badSectors: [false, false],
    autoBadSectors: [false, false],
    shortSectors: [false, false],
    sectorChoices: [null, null],
    excluded: false,
    offMetres: 0,
    minCoverage: 1,
    ecuStart: null,
    ecuEnd: null,
    speedTrap: null,
    ...extra,
  };
}

/** A run with its conditions. */
export function runDto(
  number: number,
  setup: string | null,
  laps: TelemetryLapDto[],
): TelemetryRunDto {
  return {
    number,
    start: null,
    conditions: {
      session: 'Testing',
      weather: 'Sunny',
      airTemperature: 24,
      trackTemperature: 31.4,
      setup,
      setupModified: false,
    },
    laps,
  };
}

/**
 * Monza with two sessions: the newest on the R1 (setups "soft" then "hard"), the older on
 * the M1. A is the M1's 1:40, B the R1's fastest.
 */
export const monzaLaps: TrackLapsDto = {
  venue: 'Monza',
  length: 6,
  step: 2,
  sectorBoundaries: [0, 0.5, 1],
  officialSectors: true,
  sessions: [
    {
      eventName: '2026-12-03_12-00-00',
      start: '2026-12-03T12:00:00',
      bike: 'R1',
      runs: [
        runDto(1, 'soft', [lapDto('r1-1', 1, 107), lapDto('r1-2', 2, 106, { crashed: true })]),
        runDto(2, 'hard', [lapDto('r1-3', 3, 105.5)]),
      ],
    },
    {
      eventName: '2026-12-02_10-00-00',
      start: '2026-12-02T10:00:00',
      bike: 'MGP_M1',
      runs: [runDto(1, null, [lapDto('m1-1', 1, 100), lapDto('m1-2', 2, 101)])],
    },
  ],
  idealLaps: [
    { id: 'ideal|Monza|R1', bike: 'R1', slices: false, time: 104, sectorTimes: [52, 52] },
  ],
  defaultA: 'm1-1',
  defaultB: 'r1-3',
};
