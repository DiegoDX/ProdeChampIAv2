import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { UserDto } from '../../../core/auth/auth.models';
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

const admin: UserDto = { id: 1, email: 'admin@prode.test', displayName: 'Admin', isAdmin: true };
const commonUser: UserDto = { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false };

// Desde "Mis ligas" se llega a crear una liga, a unirse con un código y al detalle de cada liga.
describe('MyLeaguesComponent links', () => {
  async function hrefs(
    user: UserDto | null = null,
    leagues$: Observable<LeagueDto[]> = of([league]),
  ): Promise<Record<string, string | null>> {
    await TestBed.configureTestingModule({
      imports: [MyLeaguesComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: { currentUser: signal(user).asReadonly(), logout: vi.fn() },
        },
        { provide: LeagueService, useValue: { getMyLeagues: () => leagues$ } },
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

  it('render_Admin_ShowsAdministrationLink', async () => {
    const links = await hrefs(admin);

    expect(links['Administración']).toBe('/admin');
  });

  // El enlace depende solo de isAdmin, no de que las ligas carguen bien.
  it('render_AdminAndLeaguesFail_StillShowsAdministrationLink', async () => {
    const links = await hrefs(
      admin,
      throwError(() => new Error('sin conexión')),
    );

    expect(links['Administración']).toBe('/admin');
  });

  it.each([
    ['CommonUser', commonUser],
    ['WithoutUser', null],
  ])('render_%s_DoesNotShowAdministrationLink', async (_scenario, user) => {
    const links = await hrefs(user);

    // La pantalla se mostró: el enlace falta por el permiso, no porque no haya nada.
    expect(links['Crear liga']).toBe('/leagues/new');
    expect(Object.keys(links)).not.toContain('Administración');
    expect(Object.values(links)).not.toContain('/admin');
  });
});
