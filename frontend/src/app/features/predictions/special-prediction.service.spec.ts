import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { SpecialPredictionDto } from './special-prediction.models';
import { SpecialPredictionService } from './special-prediction.service';

const saved: SpecialPredictionDto = {
  id: 5,
  leagueId: 3,
  championTeamId: 2,
  topScorerName: 'Lionel Messi',
  points: null,
};

describe('SpecialPredictionService', () => {
  let service: SpecialPredictionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(SpecialPredictionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('save_WithPicks_PutsChampionAndScorerToLeagueAndEmitsPrediction', () => {
    let received: SpecialPredictionDto | undefined;

    service
      .save(3, { championTeamId: 2, topScorerName: 'Lionel Messi' })
      .subscribe((p) => (received = p));

    const req = http.expectOne(`${environment.apiUrl}/leagues/3/special-prediction`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ championTeamId: 2, topScorerName: 'Lionel Messi' });
    req.flush(saved);
    expect(received).toEqual(saved);
  });

  it('save_PredictionsClosed_PropagatesConflict', () => {
    let error: HttpErrorResponse | undefined;

    service.save(3, { championTeamId: 2, topScorerName: 'Messi' }).subscribe({
      error: (e: HttpErrorResponse) => (error = e),
    });

    http
      .expectOne(`${environment.apiUrl}/leagues/3/special-prediction`)
      .flush({ title: 'El primer partido del torneo ya comenzó' }, { status: 409, statusText: 'Conflict' });
    expect(error?.status).toBe(409);
    expect((error?.error as { title: string }).title).toBe('El primer partido del torneo ya comenzó');
  });

  it('save_InvalidPicks_PropagatesBadRequest', () => {
    let status: number | undefined;

    service.save(3, { championTeamId: 99, topScorerName: 'Messi' }).subscribe({
      error: (e: HttpErrorResponse) => (status = e.status),
    });

    http
      .expectOne(`${environment.apiUrl}/leagues/3/special-prediction`)
      .flush({ title: 'Datos inválidos' }, { status: 400, statusText: 'Bad Request' });
    expect(status).toBe(400);
  });

  it('getMine_WithPrediction_GetsOwnPredictionFromApi', () => {
    let received: SpecialPredictionDto | null | undefined;

    service.getMine(3).subscribe((p) => (received = p));

    const req = http.expectOne(`${environment.apiUrl}/leagues/3/special-prediction/me`);
    expect(req.request.method).toBe('GET');
    req.flush(saved);
    expect(received).toEqual(saved);
  });

  // El API responde 404 cuando el usuario todavía no eligió: para la pantalla es "sin pronóstico", no un error.
  it('getMine_NothingChosenYet_EmitsNullAndCompletes', () => {
    const emitted: (SpecialPredictionDto | null)[] = [];
    let completed = false;
    let failed = false;

    service.getMine(3).subscribe({
      next: (p) => emitted.push(p),
      error: () => (failed = true),
      complete: () => (completed = true),
    });

    http
      .expectOne(`${environment.apiUrl}/leagues/3/special-prediction/me`)
      .flush(
        { title: 'Todavía no elegiste campeón y goleador en esta liga.' },
        { status: 404, statusText: 'Not Found' },
      );
    expect(emitted).toEqual([null]);
    expect(completed).toBe(true);
    expect(failed).toBe(false);
  });

  it('getMine_ServerError_PropagatesError', () => {
    let status: number | undefined;

    service.getMine(3).subscribe({ error: (e: HttpErrorResponse) => (status = e.status) });

    http
      .expectOne(`${environment.apiUrl}/leagues/3/special-prediction/me`)
      .flush({ title: 'Error' }, { status: 500, statusText: 'Server Error' });
    expect(status).toBe(500);
  });
});
