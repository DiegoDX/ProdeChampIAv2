import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { LeagueDto } from './league.models';

// Acceso al API de ligas.
@Injectable({ providedIn: 'root' })
export class LeagueService {
  private readonly http = inject(HttpClient);

  // Ligas donde el usuario actual es miembro.
  getMyLeagues(): Observable<LeagueDto[]> {
    return this.http.get<LeagueDto[]>(`${environment.apiUrl}/leagues`);
  }
}
