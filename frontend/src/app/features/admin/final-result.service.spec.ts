import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { FinalResultDto } from './final-result.models';
import { FinalResultService } from './final-result.service';

const url = `${environment.apiUrl}/admin/tournaments/5/final-result`;

const loaded: FinalResultDto = {
  championTeamId: 2,
  topScorerNames: ['Lionel Messi'],
  writtenTopScorers: [
    { name: 'Lionel Messi', count: 3 },
    { name: 'Julián Álvarez', count: 1 },
  ],
};

describe('FinalResultService', () => {
  let service: FinalResultService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(FinalResultService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getFinalResult_WithTournamentId_GetsFinalResultAndEmitsIt', () => {
    let received: FinalResultDto | undefined;

    service.getFinalResult(5).subscribe((r) => (received = r));

    const req = http.expectOne(url);
    expect(req.request.method).toBe('GET');
    req.flush(loaded);
    expect(received).toEqual(loaded);
  });

  it('getFinalResult_TournamentNotStarted_PropagatesConflict', () => {
    let status: number | undefined;

    service.getFinalResult(5).subscribe({ error: (e: HttpErrorResponse) => (status = e.status) });

    http.expectOne(url).flush({ title: 'x' }, { status: 409, statusText: 'Conflict' });
    expect(status).toBe(409);
  });

  it.each([
    { scenario: 'one name', names: ['Lionel Messi'] },
    { scenario: 'several names', names: ['Lionel Messi', 'Julián Álvarez'] },
    // Una lista vacía es válida (nadie acertó): el cuerpo no debe omitirla.
    { scenario: 'no names', names: [] as string[] },
  ])('setFinalResult_WithChampionAndNames_PutsBody ($scenario)', ({ names }) => {
    let received: FinalResultDto | undefined;

    service
      .setFinalResult(5, { championTeamId: 2, topScorerNames: names })
      .subscribe((r) => (received = r));

    const req = http.expectOne(url);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ championTeamId: 2, topScorerNames: names });
    req.flush({ ...loaded, topScorerNames: names });
    expect(received).toEqual({ ...loaded, topScorerNames: names });
  });

  it('setFinalResult_ApiRejects_PropagatesError', () => {
    let status: number | undefined;

    service
      .setFinalResult(5, { championTeamId: 2, topScorerNames: [] })
      .subscribe({ error: (e: HttpErrorResponse) => (status = e.status) });

    http
      .expectOne(url)
      .flush({ title: 'El torneo no existe.' }, { status: 404, statusText: 'Not Found' });
    expect(status).toBe(404);
  });
});
