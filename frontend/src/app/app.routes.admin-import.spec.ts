import { Route } from '@angular/router';
import { routes } from './app.routes';
import { adminGuard } from './core/auth/admin.guard';
import { adminRoutes } from './features/admin/admin.routes';

describe('import tournament route', () => {
  // La ruta cuelga de /admin, cuyo padre aplica adminGuard a todas las hijas.
  it('adminParentRoute_ProtectsImportRoute_WithAdminGuard', () => {
    const parent = routes.find((r) => r.path === 'admin');

    expect(parent?.canActivate?.includes(adminGuard)).toBe(true);
    expect(findImport()).toBeDefined();
  });

  it('importRoute_Component_IsLazyLoadedWithTitle', async () => {
    const route = findImport()!;

    expect(route.component).toBeUndefined();
    expect(route.title).toEqual(expect.stringContaining('Prode'));
    expect(route.loadComponent).toBeDefined();
  });

  function findImport(): Route | undefined {
    return adminRoutes.find((r) => r.path === 'tournaments/import');
  }
});
