import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { SpecialPredictionDto, UpsertSpecialPredictionRequest } from './special-prediction.models';

// Acceso al API del pronóstico de campeón y goleador.
@Injectable({ providedIn: 'root' })
export class SpecialPredictionService {
  // Pendiente de implementar (issue #12). Emite null si el usuario todavía no eligió.
  getMine(leagueId: number): Observable<SpecialPredictionDto | null> {
    throw new Error(`Pendiente de implementar (issue #12): ${leagueId}`);
  }

  // Pendiente de implementar (issue #12).
  save(leagueId: number, request: UpsertSpecialPredictionRequest): Observable<SpecialPredictionDto> {
    throw new Error(`Pendiente de implementar (issue #12): ${leagueId} ${request.championTeamId}`);
  }
}
