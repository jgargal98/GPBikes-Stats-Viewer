import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { CornersDto, CrashDto, TelemetryTrackDto, TrackLapsDto, TrackMapDto } from '../api/types';
import { LapData, decodeLap } from './lap-data';

/** The telemetry endpoints of the internal API. */
@Injectable({ providedIn: 'root' })
export class TelemetryApi {
  private readonly http = inject(HttpClient);

  /** Tracks with recorded laps, the last ridden first. */
  tracks(): Observable<TelemetryTrackDto[]> {
    return this.http.get<TelemetryTrackDto[]>('api/telemetry/tracks');
  }

  /**
   * Every lap of a track judged with the rider's choices. Where the game recorded no
   * splits, the track is split into `sectors` equal sectors.
   */
  laps(track: string, sectors: number): Observable<TrackLapsDto> {
    return this.http.get<TrackLapsDto>('api/telemetry/laps', { params: { track, sectors } });
  }

  /** Centre line, width, sectors and speed trap of a track. */
  map(track: string, sectors: number): Observable<TrackMapDto> {
    return this.http.get<TrackMapDto>('api/telemetry/map', { params: { track, sectors } });
  }

  /** One lap (or ideal lap) resampled along the track, sent as binary since it holds every channel. */
  lap(track: string, id: string, sectors: number): Observable<LapData> {
    return this.http
      .get('api/telemetry/lap', {
        params: { track, id, sectors },
        responseType: 'arraybuffer',
      })
      .pipe(map(decodeLap));
  }

  /** Corners of lap A, and how A and B ride them. */
  corners(track: string, a: string, b: string | null, sectors: number): Observable<CornersDto> {
    return this.http.get<CornersDto>('api/telemetry/corners', {
      params: b === null ? { track, a, sectors } : { track, a, b, sectors },
    });
  }

  /** Every crash on a track, against the laps that got through there. */
  crashes(track: string, sectors: number): Observable<CrashDto[]> {
    return this.http.get<CrashDto[]>('api/telemetry/crashes', { params: { track, sectors } });
  }

  /** Leaves a lap out of bests and ideal laps, or counts it again. */
  setExcluded(lapId: string, excluded: boolean): Observable<void> {
    return this.http.put<void>('api/telemetry/excluded', { lapId, excluded });
  }

  /** Counts a sector (false), leaves it out (true), or goes back to the automatic verdict (null). */
  setSector(
    lapId: string,
    sectorCount: number,
    sector: number,
    leftOut: boolean | null,
  ): Observable<void> {
    return this.http.put<void>('api/telemetry/sector', { lapId, sectorCount, sector, leftOut });
  }
}
