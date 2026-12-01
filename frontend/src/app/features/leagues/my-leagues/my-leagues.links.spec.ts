import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { LeagueDto } from '../league.models';
import { LeagueService } from '../league.service';
import { MyLeaguesComponent } from './my-leagues.component';

const league: LeagueDto = {
  id: 4,
  name: 'Los del barrio',
  inviteCode: 'ABCD2345',
  tournamentId: 1,
  ownerUserId: 7,
  membersCount: 2,
};

// Desde "Mis ligas" se llega a crear una liga, a unirse con un código y al detalle de cada liga.
describe('MyLeaguesComponent links', () => {
  async function hrefs(): Promise<Record<string, string | null>> {
    await TestBed.configureTestingModule({
      imports: [MyLeaguesComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: { currentUser: signal(null).asReadonly(), logout: vi.fn() },
        },
        { provide: LeagueService, useValue: { getMyLeagues: () => of([league]) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(MyLeaguesComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    const anchors = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('a'));
    return Object.fromEntries(
      anchors.map((a) => [(a.textContent ?? '').trim(), a.getAttribute('href')]),
    );
  }

  it('render_Loaded_LinksToCreateJoinAndLeagueDetail', async () => {
    const links = await hrefs();

    expect(links['Crear liga']).toBe('/leagues/new');
    expect(links['Unirme con un código']).toBe('/leagues/join');
    expect(links['Los del barrio']).toBe('/leagues/4');
  });
});
