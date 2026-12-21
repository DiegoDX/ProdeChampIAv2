import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { FinalResultDto, SetFinalResultRequest } from './final-result.models';

// Acceso al API del resultado final de un torneo (solo administrador).
@Injectable({ providedIn: 'root' })
export class FinalResultService {
  private readonly http = inject(HttpClient);

  // Resultado ya cargado, si hay, y nombres de goleador escritos por los usuarios.
  getFinalResult(tournamentId: number): Observable<FinalResultDto> {
    return this.http.get<FinalResultDto>(finalResultUrl(tournamentId));
  }

  // Carga o corrige el resultado; el backend finaliza el torneo y recalcula los puntos.
  setFinalResult(tournamentId: number, request: SetFinalResultRequest): Observable<FinalResultDto> {
    return this.http.put<FinalResultDto>(finalResultUrl(tournamentId), request);
  }
}

function finalResultUrl(tournamentId: number): string {
  return `${environment.apiUrl}/admin/tournaments/${tournamentId}/final-result`;
}
