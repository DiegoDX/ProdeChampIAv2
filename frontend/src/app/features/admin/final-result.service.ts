import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { FinalResultDto, SetFinalResultRequest } from './final-result.models';

// Esqueleto sin lógica: los tests de #34 se escriben antes que la implementación.
@Injectable({ providedIn: 'root' })
export class FinalResultService {
  getFinalResult(tournamentId: number): Observable<FinalResultDto> {
    throw new Error('Not implemented');
  }

  setFinalResult(tournamentId: number, request: SetFinalResultRequest): Observable<FinalResultDto> {
    throw new Error('Not implemented');
  }
}
