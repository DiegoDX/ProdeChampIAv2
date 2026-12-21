import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ImportTournamentResponse } from './tournament-import.models';

// Acceso al API de importación de torneos (solo administrador). Firma pendiente de implementar.
@Injectable({ providedIn: 'root' })
export class TournamentImportService {
  // Envía el contenido del archivo tal cual a POST /admin/tournaments/import.
  importTournament(body: object): Observable<ImportTournamentResponse> {
    throw new Error('Not implemented');
  }
}
