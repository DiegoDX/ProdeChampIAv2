import type { Mock } from 'vitest';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Route, Router, Routes, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { NEVER, of } from 'rxjs';
import { routes } from './app.routes';
import { adminGuard } from './core/auth/admin.guard';
import { UserDto } from './core/auth/auth.models';
import { AuthService } from './core/auth/auth.service';
import { CLOCK } from './core/clock/clock';
import { MatchDto, TournamentDto } from './core/tournaments/tournament.models';
import { TournamentService } from './core/tournaments/tournament.service';
import { FinalResultService } from './features/admin/final-result.service';
import { LeagueService } from './features/leagues/league.service';

const FINAL_RESULT_PATH = 'admin/tournaments/:id/final-result';
const FINAL_RESULT_URL = '/admin/tournaments/5/final-result';

const admin: UserDto = { id: 1, email: 'admin@prode.test', displayName: 'Admin', isAdmin: true };
const commonUser: UserDto = { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false };
const tournament: TournamentDto = { id: 5, name: 'Mundial 2026', status: 'Upcoming' };
const aMatch: MatchDto = {
  id: 10,
  homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
  awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
  kickoffUtc: '2026-06-11T19:00:00Z',
  stage: 'Group',
  status: 'Scheduled',
  homeGoals: null,
  awayGoals: null,
};

// Cadena de rutas (de la raíz a la hoja) que forma una ruta completa.
async function findChain(tree: Routes, fullPath: string, prefix = ''): Promise<Route[] | null> {
  for (const route of tree) {
    const path = [prefix, route.path].filter((p) => p).join('/');
    if (path === fullPath && (route.component || route.loadComponent)) {
      return [route];
    }
    const children = route.loadChildren
      ? ((await route.loadChildren()) as Routes)
      : (route.children ?? []);
    const chain = await findChain(children, fullPath, path);
    if (chain) {
      return [route, ...chain];
    }
  }
  return null;
}

describe('admin final result route', () => {
  let getMatches: Mock;
  let getFinalResult: Mock;

  async function start(user: UserDto | null): Promise<RouterTestingHarness> {
    getMatches = vi.fn(() => of([aMatch]));
    getFinalResult = vi.fn(() => NEVER);
    TestBed.configureTestingModule({
      providers: [
        // Igual que en app.config.ts: el :id llega al componente como input.
        provideRouter(routes, withComponentInputBinding()),
        { provide: CLOCK, useValue: { now: () => new Date('2026-06-12T00:00:00Z') } },
        {
          provide: AuthService,
          useValue: {
            currentUser: signal(user).asReadonly(),
            isAuthenticated: signal(user !== null).asReadonly(),
            logout: vi.fn(),
          },
        },
        { provide: LeagueService, useValue: { getMyLeagues: () => of([]) } },
        {
          provide: TournamentService,
          useValue: { getTournaments: () => of([tournament]), getMatches },
        },
        { provide: FinalResultService, useValue: { getFinalResult } },
      ],
    });
    return RouterTestingHarness.create();
  }

  function currentUrl(): string {
    return TestBed.inject(Router).url;
  }

  it('finalResultRoute_Configuration_IsProtectedByAdminGuard', async () => {
    const chain = await findChain(routes, FINAL_RESULT_PATH);

    expect(chain).not.toBeNull();
    // includes() explícito: toContain no falla si canActivate es undefined y se busca una función.
    expect(chain!.some((r) => r.canActivate?.includes(adminGuard))).toBe(true);
  });

  it('navigateToFinalResult_Admin_LoadsMatchesAndFinalResultOfThatTournament', async () => {
    const harness = await start(admin);

    await harness.navigateByUrl(FINAL_RESULT_URL);
    await harness.fixture.whenStable();

    expect(currentUrl()).toBe(FINAL_RESULT_URL);
    expect(getMatches).toHaveBeenCalledWith(5);
    expect(getFinalResult).toHaveBeenCalledWith(5);
  });

  it('finalResultLink_ClickedInAdminHome_GoesToTournamentFinalResult', async () => {
    const harness = await start(admin);
    await harness.navigateByUrl('/admin');
    const link = (harness.fixture.nativeElement as HTMLElement).querySelector<HTMLAnchorElement>(
      `a[href="${FINAL_RESULT_URL}"]`,
    );

    expect(link).not.toBeNull();
    link!.click();

    await vi.waitFor(() => expect(currentUrl()).toBe(FINAL_RESULT_URL));
  });

  // Una ruta inexistente también termina en "Mis ligas" o en el login (comodín **): por eso los dos
  // tests siguientes comprueban antes que la ruta exista.
  it('navigateToFinalResult_CommonUser_ReturnsToMyLeagues', async () => {
    expect(await findChain(routes, FINAL_RESULT_PATH)).not.toBeNull();
    const harness = await start(commonUser);

    await harness.navigateByUrl(FINAL_RESULT_URL);

    expect(currentUrl()).toBe('/');
    expect(getFinalResult).not.toHaveBeenCalled();
  });

  it('navigateToFinalResult_WithoutSession_RedirectsToLogin', async () => {
    expect(await findChain(routes, FINAL_RESULT_PATH)).not.toBeNull();
    const harness = await start(null);

    await harness.navigateByUrl(FINAL_RESULT_URL);

    expect(currentUrl()).toBe('/login');
    expect(getFinalResult).not.toHaveBeenCalled();
  });
});
