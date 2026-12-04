import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { SessionDto } from './types';

/** The sessions endpoints of the app's internal API (served on the same origin). */
@Injectable({ providedIn: 'root' })
export class SessionsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<SessionDto[]> {
    return this.http.get<SessionDto[]>('api/sessions');
  }

  /** Sends both files of the session to the Recycle Bin. */
  delete(eventName: string): Observable<void> {
    return this.http.delete<void>(`api/sessions/${encodeURIComponent(eventName)}`);
  }
}
