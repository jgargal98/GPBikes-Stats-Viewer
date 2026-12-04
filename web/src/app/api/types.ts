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
