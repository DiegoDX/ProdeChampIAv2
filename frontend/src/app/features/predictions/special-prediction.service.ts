import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, of, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { SpecialPredictionDto, UpsertSpecialPredictionRequest } from './special-prediction.models';

// Acceso al API del pronóstico de campeón y goleador.
@Injectable({ providedIn: 'root' })
export class SpecialPredictionService {
  private readonly http = inject(HttpClient);

  // Campeón y goleador del usuario actual. El API responde 404 si todavía no eligió: se emite null.
  getMine(leagueId: number): Observable<SpecialPredictionDto | null> {
    return this.http
      .get<SpecialPredictionDto>(`${environment.apiUrl}/leagues/${leagueId}/special-prediction/me`)
      .pipe(
        catchError((error: unknown) =>
          error instanceof HttpErrorResponse && error.status === 404
            ? of(null)
            : throwError(() => error),
        ),
      );
  }

  // Crea o reemplaza el campeón y el goleador del usuario actual.
  save(leagueId: number, request: UpsertSpecialPredictionRequest): Observable<SpecialPredictionDto> {
    return this.http.put<SpecialPredictionDto>(
      `${environment.apiUrl}/leagues/${leagueId}/special-prediction`,
      request,
    );
  }
}
