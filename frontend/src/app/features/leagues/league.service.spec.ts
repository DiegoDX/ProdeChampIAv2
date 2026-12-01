import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { RankingEntryDto } from '../ranking/ranking.models';
import { LeagueDetailDto, LeagueDto } from './league.models';
import { LeagueService } from './league.service';

describe('LeagueService', () => {
  let service: LeagueService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(LeagueService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getMyLeagues_Called_GetsLeaguesFromApi', () => {
    const leagues: LeagueDto[] = [
      {
        id: 1,
        name: 'Los del barrio',
        inviteCode: 'ABC123',
        tournamentId: 1,
        ownerUserId: 7,
        membersCount: 4,
      },
    ];
    let received: LeagueDto[] | undefined;

    service.getMyLeagues().subscribe((l) => (received = l));

    const req = http.expectOne(`${environment.apiUrl}/leagues`);
    expect(req.request.method).toBe('GET');
    req.flush(leagues);
    expect(received).toEqual(leagues);
  });

  it('getMyLeagues_NoLeagues_EmitsEmptyList', () => {
    let received: LeagueDto[] | undefined;

    service.getMyLeagues().subscribe((l) => (received = l));
    http.expectOne(`${environment.apiUrl}/leagues`).flush([]);

    expect(received).toEqual([]);
  });

  it('createLeague_ValidRequest_PostsNameAndTournamentAndEmitsLeague', () => {
    const created: LeagueDto = {
      id: 3,
      name: 'Los del barrio',
      inviteCode: 'QWER5678',
      tournamentId: 2,
      ownerUserId: 7,
      membersCount: 1,
    };
    let received: LeagueDto | undefined;

    service
      .createLeague({ name: 'Los del barrio', tournamentId: 2 })
      .subscribe((l) => (received = l));

    const req = http.expectOne(`${environment.apiUrl}/leagues`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'Los del barrio', tournamentId: 2 });
    req.flush(created, { status: 201, statusText: 'Created' });
    expect(received).toEqual(created);
  });

  it('joinLeague_WithCode_PostsCodeToJoinAndEmitsLeague', () => {
    const joined: LeagueDto = {
      id: 3,
      name: 'Los del barrio',
      inviteCode: 'QWER5678',
      tournamentId: 2,
      ownerUserId: 7,
      membersCount: 2,
    };
    let received: LeagueDto | undefined;

    service.joinLeague({ inviteCode: 'QWER5678' }).subscribe((l) => (received = l));

    const req = http.expectOne(`${environment.apiUrl}/leagues/join`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ inviteCode: 'QWER5678' });
    req.flush(joined);
    expect(received).toEqual(joined);
  });

  it('joinLeague_UnknownCode_PropagatesServerError', () => {
    let status: number | undefined;

    service.joinLeague({ inviteCode: 'NOEXISTE' }).subscribe({
      error: (e: HttpErrorResponse) => (status = e.status),
    });

    http
      .expectOne(`${environment.apiUrl}/leagues/join`)
      .flush(
        { title: 'No existe ninguna liga con ese código de invitación.' },
        { status: 404, statusText: 'Not Found' },
      );
    expect(status).toBe(404);
  });

  it('getLeague_WithId_GetsDetailFromApi', () => {
    const detail: LeagueDetailDto = {
      id: 3,
      name: 'Los del barrio',
      inviteCode: 'QWER5678',
      tournamentId: 2,
      ownerUserId: 7,
      members: [{ userId: 7, displayName: 'Ana', joinedAtUtc: '2026-06-01T12:00:00Z' }],
    };
    let received: LeagueDetailDto | undefined;

    service.getLeague(3).subscribe((d) => (received = d));

    const req = http.expectOne(`${environment.apiUrl}/leagues/3`);
    expect(req.request.method).toBe('GET');
    req.flush(detail);
    expect(received).toEqual(detail);
  });

  it('getRanking_WithId_GetsRankingFromApi', () => {
    const ranking: RankingEntryDto[] = [
      { position: 1, userId: 7, displayName: 'Ana', totalPoints: 13, exactHits: 2, outcomeHits: 1 },
      { position: 2, userId: 8, displayName: 'Beto', totalPoints: 3, exactHits: 0, outcomeHits: 1 },
    ];
    let received: RankingEntryDto[] | undefined;

    service.getRanking(3).subscribe((r) => (received = r));

    const req = http.expectOne(`${environment.apiUrl}/leagues/3/ranking`);
    expect(req.request.method).toBe('GET');
    req.flush(ranking);
    expect(received).toEqual(ranking);
  });
});
