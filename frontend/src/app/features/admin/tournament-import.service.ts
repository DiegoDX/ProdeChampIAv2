import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ImportTournamentResponse } from './tournament-import.models';

// Acceso al API de importación de torneos (solo administrador).
@Injectable({ providedIn: 'root' })
export class TournamentImportService {
  private readonly http = inject(HttpClient);

  // Envía el contenido del archivo tal cual: las reglas del torneo las valida el backend.
  importTournament(body: object): Observable<ImportTournamentResponse> {
    return this.http.post<ImportTournamentResponse>(
      `${environment.apiUrl}/admin/tournaments/import`,
      body,
    );
  }
}
