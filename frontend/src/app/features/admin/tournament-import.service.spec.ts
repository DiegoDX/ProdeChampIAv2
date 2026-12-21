import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { ImportTournamentResponse } from './tournament-import.models';
import { TournamentImportService } from './tournament-import.service';

const url = `${environment.apiUrl}/admin/tournaments/import`;
const file = {
  name: 'Copa Ficticia 2026',
  teams: [{ name: 'Atlántida', code: 'ATL' }],
  matches: [
    { homeCode: 'ATL', awayCode: 'BOR', kickoffUtc: '2026-06-15T19:00:00Z', stage: 'Group' },
  ],
};
const created: ImportTournamentResponse = {
  id: 5,
  name: 'Copa Ficticia 2026',
  teamsCount: 4,
  matchesCount: 6,
};

describe('TournamentImportService', () => {
  let service: TournamentImportService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(TournamentImportService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('importTournament_ValidFile_PostsFileAsIsAndEmitsResponse', () => {
    let received: ImportTournamentResponse | undefined;

    service.importTournament(file).subscribe((r) => (received = r));

    const req = http.expectOne(url);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(file);
    req.flush(created, { status: 201, statusText: 'Created' });
    expect(received).toEqual(created);
  });

  // El frontend no valida las reglas del torneo: manda lo que el archivo trae.
  it('importTournament_FileWithoutTeams_PostsBodyUnchanged', () => {
    service.importTournament({ name: 'X' }).subscribe();

    const req = http.expectOne(url);
    expect(req.request.body).toEqual({ name: 'X' });
    req.flush(created);
  });

  it('importTournament_ApiRejects_PropagatesErrorWithValidationBody', () => {
    let error: HttpErrorResponse | undefined;
    const problem = { title: 'inválido', errors: { 'teams[0].code': ['mal'] } };

    service.importTournament(file).subscribe({ error: (e: HttpErrorResponse) => (error = e) });

    http.expectOne(url).flush(problem, { status: 400, statusText: 'Bad Request' });
    expect(error?.status).toBe(400);
    expect(error?.error).toEqual(problem);
  });
});
