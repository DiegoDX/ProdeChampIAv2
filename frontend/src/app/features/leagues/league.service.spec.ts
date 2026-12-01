import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { LeagueDto } from './league.models';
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
});
