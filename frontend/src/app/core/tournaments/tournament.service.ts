import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { MatchDto, TournamentDto } from './tournament.models';

// Acceso al API de torneos (compartido por ligas y pronósticos).
@Injectable({ providedIn: 'root' })
export class TournamentService {
  private readonly http = inject(HttpClient);

  // Torneos disponibles.
  getTournaments(): Observable<TournamentDto[]> {
    return this.http.get<TournamentDto[]>(`${environment.apiUrl}/tournaments`);
  }

  // Partidos de un torneo, sin filtrar por estado.
  getMatches(tournamentId: number): Observable<MatchDto[]> {
    return this.http.get<MatchDto[]>(`${environment.apiUrl}/tournaments/${tournamentId}/matches`);
  }
}
