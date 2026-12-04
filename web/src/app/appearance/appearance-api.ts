import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AppearanceDto } from '../api/types';

/** The appearance endpoints of the internal API, kept in the app's choices. */
@Injectable({ providedIn: 'root' })
export class AppearanceApi {
  private readonly http = inject(HttpClient);

  get(): Observable<AppearanceDto> {
    return this.http.get<AppearanceDto>('api/appearance');
  }

  set(appearance: AppearanceDto): Observable<void> {
    return this.http.put<void>('api/appearance', appearance);
  }
}
