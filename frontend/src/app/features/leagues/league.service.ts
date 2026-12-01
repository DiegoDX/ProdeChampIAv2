import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { LeagueDto } from './league.models';

// Stub: la lógica se implementa en el issue #10.
@Injectable({ providedIn: 'root' })
export class LeagueService {
  getMyLeagues(): Observable<LeagueDto[]> {
    throw new Error('Not implemented');
  }
}
