import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Route, Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { routes } from './app.routes';
import { adminGuard } from './core/auth/admin.guard';
import { UserDto } from './core/auth/auth.models';
import { AuthService } from './core/auth/auth.service';
import { TournamentDto } from './core/tournaments/tournament.models';
import { TournamentService } from './core/tournaments/tournament.service';
import { LeagueService } from './features/leagues/league.service';

const admin: UserDto = { id: 1, email: 'admin@prode.test', displayName: 'Admin', isAdmin: true };
const commonUser: UserDto = { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false };
const tournament: TournamentDto = { id: 1, name: 'Mundial 2026', status: 'Upcoming' };

describe('admin route', () => {
  describe('configuration', () => {
    // Toda ruta de primer nivel de la zona (/admin o /admin/...) lleva el guard; las hijas anidadas
    // quedan protegidas por el de su ruta padre.
    it('adminRoutes_All_AreProtectedByAdminGuard', () => {
      const adminRoutes = routes.filter((r) => r.path === 'admin' || r.path?.startsWith('admin/'));

      expect(adminRoutes.map((r) => r.path)).toContain('admin');
      for (const route of adminRoutes) {
        // includes() explícito: toContain no falla si canActivate es undefined y se busca una función.
        expect(route.canActivate?.includes(adminGuard)).toBe(true);
      }
    });

    it('adminRoute_Component_IsLazyLoaded', () => {
      const route = routes.find((r) => r.path === 'admin');

      expect(route).toBeDefined();
      expect(hasEagerComponent(route!)).toBe(false);
    });

    function hasEagerComponent(route: Route): boolean {
      return route.component !== undefined || (route.children ?? []).some(hasEagerComponent);
    }
  });

  // Navegación con las rutas y los guards reales; solo se simulan la sesión y los datos.
  describe('navigation', () => {
    async function start(user: UserDto | null): Promise<RouterTestingHarness> {
      TestBed.configureTestingModule({
        providers: [
          provideRouter(routes),
          {
            provide: AuthService,
            useValue: {
              currentUser: signal(user).asReadonly(),
              isAuthenticated: signal(user !== null).asReadonly(),
              logout: vi.fn(),
            },
          },
          { provide: LeagueService, useValue: { getMyLeagues: () => of([]) } },
          { provide: TournamentService, useValue: { getTournaments: () => of([tournament]) } },
        ],
      });
      return RouterTestingHarness.create();
    }

    function currentUrl(): string {
      return TestBed.inject(Router).url;
    }

    function text(harness: RouterTestingHarness): string {
      return (harness.fixture.nativeElement as HTMLElement).textContent ?? '';
    }

    it('navigateToAdmin_Admin_ShowsAdminHomeWithTitle', async () => {
      const harness = await start(admin);

      await harness.navigateByUrl('/admin');

      expect(currentUrl()).toBe('/admin');
      expect(text(harness)).toContain('Mundial 2026');
      expect(TestBed.inject(Title).getTitle()).toBe('Administración · Prode');
    });

    it('adminLink_ClickedByAdminInMyLeagues_GoesToAdmin', async () => {
      const harness = await start(admin);
      await harness.navigateByUrl('/');
      const anchors = Array.from(
        (harness.fixture.nativeElement as HTMLElement).querySelectorAll('a'),
      );
      const link = anchors.find((a) => (a.textContent ?? '').trim() === 'Administración');

      expect(link).toBeDefined();
      link!.click();

      await vi.waitFor(() => expect(currentUrl()).toBe('/admin'));
    });

    it('navigateToAdmin_CommonUser_ReturnsToMyLeagues', async () => {
      const harness = await start(commonUser);

      await harness.navigateByUrl('/admin');

      expect(currentUrl()).toBe('/');
      expect(text(harness)).toContain('Mis ligas');
    });

    it('navigateToAdmin_WithoutSession_RedirectsToLogin', async () => {
      const harness = await start(null);

      await harness.navigateByUrl('/admin');

      expect(currentUrl()).toBe('/login');
    });
  });
});
