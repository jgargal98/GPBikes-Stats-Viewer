import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DuelDto, RecordsDto, TrackRecordsDto } from '../api/types';

/** The records endpoints of the internal API: the game's records.ini and bike categories. */
@Injectable({ providedIn: 'root' })
export class RecordsApi {
  private readonly http = inject(HttpClient);

  summary(): Observable<RecordsDto> {
    return this.http.get<RecordsDto>('api/records');
  }

  track(name: string): Observable<TrackRecordsDto> {
    return this.http.get<TrackRecordsDto>('api/records/track', { params: { name } });
  }

  duel(a: string, b: string): Observable<DuelDto> {
    return this.http.get<DuelDto>('api/records/duel', { params: { a, b } });
  }

  /** Sets a bike's category; null goes back to the one from its name. */
  setCategory(bike: string, category: string | null): Observable<void> {
    return this.http.put<void>(`api/categories/${encodeURIComponent(bike)}`, { category });
  }
}
