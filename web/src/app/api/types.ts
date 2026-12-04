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
