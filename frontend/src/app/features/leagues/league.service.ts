import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { RankingEntryDto } from '../ranking/ranking.models';
import {
  CreateLeagueRequest,
  JoinLeagueRequest,
  LeagueDetailDto,
  LeagueDto,
} from './league.models';

// Acceso al API de ligas.
@Injectable({ providedIn: 'root' })
export class LeagueService {
  private readonly http = inject(HttpClient);

  // Ligas donde el usuario actual es miembro.
  getMyLeagues(): Observable<LeagueDto[]> {
    return this.http.get<LeagueDto[]>(`${environment.apiUrl}/leagues`);
  }

  // Crea una liga; el usuario actual queda como dueño y miembro.
  createLeague(request: CreateLeagueRequest): Observable<LeagueDto> {
    return this.http.post<LeagueDto>(`${environment.apiUrl}/leagues`, request);
  }

  // Une al usuario actual a la liga del código de invitación.
  joinLeague(request: JoinLeagueRequest): Observable<LeagueDto> {
    return this.http.post<LeagueDto>(`${environment.apiUrl}/leagues/join`, request);
  }

  // Detalle de una liga con sus miembros.
  getLeague(id: number): Observable<LeagueDetailDto> {
    return this.http.get<LeagueDetailDto>(`${environment.apiUrl}/leagues/${id}`);
  }

  // Ranking de la liga, ya ordenado y con las posiciones calculadas por el backend.
  getRanking(id: number): Observable<RankingEntryDto[]> {
    return this.http.get<RankingEntryDto[]>(`${environment.apiUrl}/leagues/${id}/ranking`);
  }
}
