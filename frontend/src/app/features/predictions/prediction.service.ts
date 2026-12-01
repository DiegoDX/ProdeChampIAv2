import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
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
    throw new Error('Not implemented');
  }

  // Pronósticos del usuario actual en la liga.
  getMyPredictions(leagueId: number): Observable<MyPredictionDto[]> {
    throw new Error('Not implemented');
  }

  // Pronósticos de todos los miembros para un partido que ya comenzó.
  getMatchPredictions(leagueId: number, matchId: number): Observable<MatchPredictionDto[]> {
    throw new Error('Not implemented');
  }
}
