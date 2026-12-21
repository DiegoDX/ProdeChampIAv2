import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { MatchDto } from '../../core/tournaments/tournament.models';
import { SetMatchResultRequest } from './match-result.models';

// Stub del issue #32: todavía sin implementar.
@Injectable({ providedIn: 'root' })
export class MatchResultService {
  setResult(matchId: number, request: SetMatchResultRequest): Observable<MatchDto> {
    throw new Error('Not implemented');
  }
}
