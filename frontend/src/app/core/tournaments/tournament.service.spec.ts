import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { MatchDto, TournamentDto } from './tournament.models';
import { TournamentService } from './tournament.service';

describe('TournamentService', () => {
  let service: TournamentService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(TournamentService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getTournaments_Called_GetsTournamentsFromApi', () => {
    const tournaments: TournamentDto[] = [{ id: 1, name: 'Mundial 2026', status: 'Upcoming' }];
    let received: TournamentDto[] | undefined;

    service.getTournaments().subscribe((t) => (received = t));

    const req = http.expectOne(`${environment.apiUrl}/tournaments`);
    expect(req.request.method).toBe('GET');
    req.flush(tournaments);
    expect(received).toEqual(tournaments);
  });

  // Sin filtro de estado: la pantalla necesita los próximos y los jugados.
  it('getMatches_WithTournamentId_GetsAllMatchesWithoutStatusFilter', () => {
    const matches: MatchDto[] = [
      {
        id: 10,
        homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
        awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
        kickoffUtc: '2026-06-11T19:00:00Z',
        stage: 'Grupo A',
        status: 'Scheduled',
        homeGoals: null,
        awayGoals: null,
      },
    ];
    let received: MatchDto[] | undefined;

    service.getMatches(4).subscribe((m) => (received = m));

    const req = http.expectOne(`${environment.apiUrl}/tournaments/4/matches`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.has('status')).toBe(false);
    req.flush(matches);
    expect(received).toEqual(matches);
  });
});
