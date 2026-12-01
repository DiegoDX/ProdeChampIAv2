import { authGuard } from './core/auth/auth.guard';
import { routes } from './app.routes';

// Las pantallas de ligas, pronósticos y ranking son privadas: sin sesión redirigen al login.
describe('app routes', () => {
  function route(path: string) {
    return routes.find((r) => r.path === path);
  }

  it.each(['', 'leagues/new', 'leagues/join', 'leagues/:id'])(
    'privateRoute_%s_IsProtectedByAuthGuard',
    (path) => {
      // includes() explícito: toContain no falla si canActivate es undefined y se busca una función.
      expect(route(path)?.canActivate?.includes(authGuard)).toBe(true);
    },
  );

  it.each(['login', 'register'])('publicRoute_%s_HasNoGuard', (path) => {
    expect(route(path)).toBeDefined();
    expect(route(path)?.canActivate).toBeUndefined();
  });

  // "leagues/new" y "leagues/join" deben ir antes que "leagues/:id": si no, se tomarían como un id.
  it('leagueRoutes_FixedPathsBeforeIdParameter', () => {
    const paths = routes.map((r) => r.path);

    expect(paths.indexOf('leagues/new')).toBeLessThan(paths.indexOf('leagues/:id'));
    expect(paths.indexOf('leagues/join')).toBeLessThan(paths.indexOf('leagues/:id'));
  });
});
