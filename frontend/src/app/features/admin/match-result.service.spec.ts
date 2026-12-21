import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { MatchDto } from '../../core/tournaments/tournament.models';
import { MatchResultService } from './match-result.service';

const updated: MatchDto = {
  id: 10,
  homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
  awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
  kickoffUtc: '2026-06-11T19:00:00Z',
  stage: 'Grupo A',
  status: 'Finished',
  homeGoals: 2,
  awayGoals: 1,
};

const url = `${environment.apiUrl}/admin/matches/10/result`;

describe('MatchResultService', () => {
  let service: MatchResultService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(MatchResultService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('setResult_WithGoals_PutsGoalsToMatchResultAndEmitsUpdatedMatch', () => {
    let received: MatchDto | undefined;

    service.setResult(10, { homeGoals: 2, awayGoals: 1 }).subscribe((m) => (received = m));

    const req = http.expectOne(url);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ homeGoals: 2, awayGoals: 1 });
    req.flush(updated);
    expect(received).toEqual(updated);
  });

  // 0 a 0 es un resultado válido: el cuerpo no debe perder los ceros.
  it('setResult_ZeroZero_SendsZeros', () => {
    service.setResult(10, { homeGoals: 0, awayGoals: 0 }).subscribe();

    const req = http.expectOne(url);
    expect(req.request.body).toEqual({ homeGoals: 0, awayGoals: 0 });
    req.flush({ ...updated, homeGoals: 0, awayGoals: 0 });
  });

  it('setResult_ApiRejects_PropagatesError', () => {
    let status: number | undefined;

    service.setResult(10, { homeGoals: 1, awayGoals: 1 }).subscribe({
      error: (e: HttpErrorResponse) => (status = e.status),
    });

    http
      .expectOne(url)
      .flush({ title: 'El partido no existe.' }, { status: 404, statusText: 'Not Found' });
    expect(status).toBe(404);
  });
});
