import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { MatchDto } from '../../core/tournaments/tournament.models';
import { SetMatchResultRequest } from './match-result.models';

// Acceso al API de resultados reales (solo administrador).
@Injectable({ providedIn: 'root' })
export class MatchResultService {
  private readonly http = inject(HttpClient);

  // Carga o corrige el resultado de un partido; el backend recalcula los puntos.
  setResult(matchId: number, request: SetMatchResultRequest): Observable<MatchDto> {
    return this.http.put<MatchDto>(
      `${environment.apiUrl}/admin/matches/${matchId}/result`,
      request,
    );
  }
}
