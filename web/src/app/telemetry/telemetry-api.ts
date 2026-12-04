import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { TelemetryTrackDto, TrackLapsDto, TrackMapDto } from '../api/types';
import { LapData, decodeLap } from './lap-data';

/** The telemetry endpoints of the internal API. */
@Injectable({ providedIn: 'root' })
export class TelemetryApi {
  private readonly http = inject(HttpClient);

  /** Tracks with recorded laps, the last ridden first. */
  tracks(): Observable<TelemetryTrackDto[]> {
    return this.http.get<TelemetryTrackDto[]>('api/telemetry/tracks');
  }

  laps(track: string): Observable<TrackLapsDto> {
    return this.http.get<TrackLapsDto>('api/telemetry/laps', { params: { track } });
  }

  /** Centre line, width, sectors and speed trap of a track. */
  map(track: string): Observable<TrackMapDto> {
    return this.http.get<TrackMapDto>('api/telemetry/map', { params: { track } });
  }

  /** One lap resampled along the track, sent as binary since it holds every channel. */
  lap(track: string, id: string): Observable<LapData> {
    return this.http
      .get('api/telemetry/lap', { params: { track, id }, responseType: 'arraybuffer' })
      .pipe(map(decodeLap));
  }
}
