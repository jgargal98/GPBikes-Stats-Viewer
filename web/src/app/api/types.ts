// Generated from app/src/GpbStats.Api/Dtos.cs by ApiTypesTests: do not edit by hand.

export interface SessionDto {
  eventName: string;
  track: string;
  bike: string;
  start: string | null;
  plugin: string | null;
  supported: boolean;
  runs: number;
  timedLaps: number;
  bestLap: number | null;
  crashes: number;
}

export interface BikeDto {
  id: string;
  name: string;
  category: string;
}

export interface RecordsDto {
  source: string | null;
  count: number;
  tracks: string[];
  latestTrack: string | null;
  categories: string[];
  bikes: BikeDto[];
}

export interface RankedBestDto {
  bike: string;
  name: string;
  category: string;
  time: number;
  setAt: number;
}

export interface TrackRecordsDto {
  track: string;
  laps: RankedBestDto[];
  ladder: RankedBestDto[];
  defaultA: string | null;
  defaultB: string | null;
}

export interface DuelTrackDto {
  track: string;
  timeA: number;
  timeB: number;
  difference: number;
}

export interface DuelDto {
  a: string;
  b: string;
  tracks: DuelTrackDto[];
  winsA: number;
  winsB: number;
  averageDifference: number;
  relativeDifference: number;
  tracksA: number;
  tracksB: number;
}

export interface CategoryChoiceDto {
  category: string | null;
}

export interface AppearanceDto {
  theme: string;
  textSize: string;
}

export interface TelemetryTrackDto {
  venue: string;
  laps: number;
  lastRidden: string | null;
}

export interface ConditionsDto {
  session: string;
  weather: string;
  airTemperature: number;
  trackTemperature: number;
  setup: string | null;
  setupModified: boolean;
}

export interface EcuDto {
  map: string | null;
  tc: number;
  eb: number;
  aw: number;
}

export interface TrackMapDto {
  venue: string;
  step: number;
  centreX: number[];
  centreY: number[];
  centreSource: string;
  halfWidth: number;
  surfaceData: boolean;
  sectorBoundaries: number[];
  speedTrap: number | null;
}

export interface TelemetryLapDto {
  id: string;
  number: number;
  time: number;
  invalid: boolean;
  crashed: boolean;
  cutShort: boolean;
  counts: boolean;
  sectorTimes: (number | null)[];
  badSectors: boolean[];
  autoBadSectors: boolean[];
  shortSectors: boolean[];
  sectorChoices: (boolean | null)[];
  excluded: boolean;
  offMetres: number;
  minCoverage: number;
  ecuStart: EcuDto | null;
  ecuEnd: EcuDto | null;
  speedTrap: number | null;
}

export interface TelemetryRunDto {
  number: number;
  start: string | null;
  conditions: ConditionsDto;
  laps: TelemetryLapDto[];
}

export interface TelemetrySessionDto {
  eventName: string;
  start: string | null;
  bike: string;
  runs: TelemetryRunDto[];
}

export interface TrackLapsDto {
  venue: string;
  length: number;
  step: number;
  sectorBoundaries: number[];
  officialSectors: boolean;
  sessions: TelemetrySessionDto[];
  idealLaps: IdealLapDto[];
  defaultA: string | null;
  defaultB: string | null;
}

export interface LapHeaderDto {
  id: string;
  points: number;
  step: number;
  trackLength: number;
  channels: string[];
}

export interface IdealLapDto {
  id: string;
  bike: string;
  slices: boolean;
  time: number;
  sectorTimes: number[];
}

export interface CornerDto {
  min: number;
  fast: boolean;
  from: number;
  to: number;
}

export interface CornerRideDto {
  brakeOn: number | null;
  brakeSpeed: number | null;
  peakBrake: number | null;
  rearAir: number | null;
  minSpeed: number;
  gear: number | null;
  exitSpeed: number;
  time: number;
  fell: boolean;
}

export interface CornersDto {
  corners: CornerDto[];
  a: CornerRideDto[];
  b: CornerRideDto[] | null;
}

export interface CrashValuesDto {
  speed: number | null;
  gear: number | null;
  throttle: number | null;
  lean: number | null;
  peakLean: number | null;
  peakBrake: number | null;
  frontLock: number | null;
  rearSpin: number | null;
  rearAir: number | null;
}

export interface CrashFlagsDto {
  speed: boolean;
  gear: boolean;
  peakLean: boolean;
  peakBrake: boolean;
  frontLock: boolean;
  rearSpin: boolean;
  rearAir: boolean;
}

export interface CrashDto {
  lapId: string;
  lapNumber: number;
  eventName: string;
  run: number;
  at: number;
  sector: number;
  values: CrashValuesDto;
  clean: CrashValuesDto | null;
  cleanLaps: number;
  flags: CrashFlagsDto;
}

export interface ExcludedLapDto {
  lapId: string;
  excluded: boolean;
}

export interface SectorChoiceDto {
  lapId: string;
  sectorCount: number;
  sector: number;
  leftOut: boolean | null;
}
