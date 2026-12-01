import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { MatchDto } from '../../core/tournaments/tournament.models';
import { MatchPredictionDto, MyPredictionDto, PredictionDto } from './prediction.models';
import { PredictionService } from './prediction.service';

const match: MatchDto = {
  id: 10,
  homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
  awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
  kickoffUtc: '2026-06-11T19:00:00Z',
  stage: 'Grupo A',
  status: 'Finished',
  homeGoals: 2,
  awayGoals: 1,
};

describe('PredictionService', () => {
  let service: PredictionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(PredictionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('savePrediction_WithGoals_PutsGoalsToMatchPredictionAndEmitsPrediction', () => {
    const saved: PredictionDto = { id: 5, leagueId: 3, matchId: 10, homeGoals: 2, awayGoals: 0 };
    let received: PredictionDto | undefined;

    service.savePrediction(3, 10, { homeGoals: 2, awayGoals: 0 }).subscribe((p) => (received = p));

    const req = http.expectOne(`${environment.apiUrl}/leagues/3/matches/10/prediction`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ homeGoals: 2, awayGoals: 0 });
    req.flush(saved);
    expect(received).toEqual(saved);
  });

  // 0 a 0 es un pronóstico válido: el cuerpo no debe perder los ceros.
  it('savePrediction_ZeroZero_SendsZeros', () => {
    service.savePrediction(3, 10, { homeGoals: 0, awayGoals: 0 }).subscribe();

    const req = http.expectOne(`${environment.apiUrl}/leagues/3/matches/10/prediction`);
    expect(req.request.body).toEqual({ homeGoals: 0, awayGoals: 0 });
    req.flush({ id: 5, leagueId: 3, matchId: 10, homeGoals: 0, awayGoals: 0 });
  });

  it('savePrediction_MatchStarted_PropagatesConflict', () => {
    let status: number | undefined;

    service.savePrediction(3, 10, { homeGoals: 1, awayGoals: 1 }).subscribe({
      error: (e: HttpErrorResponse) => (status = e.status),
    });

    http
      .expectOne(`${environment.apiUrl}/leagues/3/matches/10/prediction`)
      .flush({ title: 'El partido ya comenzó' }, { status: 409, statusText: 'Conflict' });
    expect(status).toBe(409);
  });

  it('getMyPredictions_WithLeagueId_GetsOwnPredictionsFromApi', () => {
    const predictions: MyPredictionDto[] = [
      { id: 5, match, homeGoals: 2, awayGoals: 1, points: 5 },
    ];
    let received: MyPredictionDto[] | undefined;

    service.getMyPredictions(3).subscribe((p) => (received = p));

    const req = http.expectOne(`${environment.apiUrl}/leagues/3/predictions/me`);
    expect(req.request.method).toBe('GET');
    req.flush(predictions);
    expect(received).toEqual(predictions);
  });

  it('getMatchPredictions_WithLeagueAndMatch_GetsMembersPredictionsFromApi', () => {
    const predictions: MatchPredictionDto[] = [
      { userId: 7, displayName: 'Ana', homeGoals: 2, awayGoals: 1, points: 5 },
      { userId: 8, displayName: 'Beto', homeGoals: 0, awayGoals: 0, points: 0 },
    ];
    let received: MatchPredictionDto[] | undefined;

    service.getMatchPredictions(3, 10).subscribe((p) => (received = p));

    const req = http.expectOne(`${environment.apiUrl}/leagues/3/matches/10/predictions`);
    expect(req.request.method).toBe('GET');
    req.flush(predictions);
    expect(received).toEqual(predictions);
  });
});
