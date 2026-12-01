import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  MatchPredictionDto,
  MyPredictionDto,
  PredictionDto,
  UpsertPredictionRequest,
} from './prediction.models';

// Acceso al API de pronósticos de partidos.
@Injectable({ providedIn: 'root' })
export class PredictionService {
  private readonly http = inject(HttpClient);

  // Crea o reemplaza el pronóstico del usuario actual para un partido.
  savePrediction(
    leagueId: number,
    matchId: number,
    request: UpsertPredictionRequest,
  ): Observable<PredictionDto> {
    return this.http.put<PredictionDto>(
      `${environment.apiUrl}/leagues/${leagueId}/matches/${matchId}/prediction`,
      request,
    );
  }

  // Pronósticos del usuario actual en la liga.
  getMyPredictions(leagueId: number): Observable<MyPredictionDto[]> {
    return this.http.get<MyPredictionDto[]>(
      `${environment.apiUrl}/leagues/${leagueId}/predictions/me`,
    );
  }

  // Pronósticos de todos los miembros para un partido que ya comenzó.
  getMatchPredictions(leagueId: number, matchId: number): Observable<MatchPredictionDto[]> {
    return this.http.get<MatchPredictionDto[]>(
      `${environment.apiUrl}/leagues/${leagueId}/matches/${matchId}/predictions`,
    );
  }
}
