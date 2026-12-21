import { Routes } from '@angular/router';
import { adminGuard } from './core/auth/admin.guard';
import { authGuard } from './core/auth/auth.guard';

// Rutas con carga diferida. Las privadas usan authGuard: sin sesión redirigen al login.
// La zona de administración usa adminGuard en la ruta padre, que protege también a sus hijas.
export const routes: Routes = [
  {
    path: '',
    canActivate: [authGuard],
    title: 'Mis ligas · Prode',
    loadComponent: () =>
      import('./features/leagues/my-leagues/my-leagues.component').then(
        (m) => m.MyLeaguesComponent,
      ),
  },
  {
    path: 'leagues/new',
    canActivate: [authGuard],
    title: 'Crear liga · Prode',
    loadComponent: () =>
      import('./features/leagues/create-league/create-league.component').then(
        (m) => m.CreateLeagueComponent,
      ),
  },
  {
    path: 'leagues/join',
    canActivate: [authGuard],
    title: 'Unirse a una liga · Prode',
    loadComponent: () =>
      import('./features/leagues/join-league/join-league.component').then(
        (m) => m.JoinLeagueComponent,
      ),
  },
  {
    path: 'leagues/:id',
    canActivate: [authGuard],
    title: 'Liga · Prode',
    loadComponent: () =>
      import('./features/leagues/league-detail/league-detail.component').then(
        (m) => m.LeagueDetailComponent,
      ),
  },
  {
    path: 'admin',
    canActivate: [adminGuard],
    loadChildren: () => import('./features/admin/admin.routes').then((m) => m.adminRoutes),
  },
  {
    path: 'login',
    title: 'Iniciar sesión · Prode',
    loadComponent: () =>
      import('./features/auth/login/login.component').then((m) => m.LoginComponent),
  },
  {
    path: 'register',
    title: 'Crear cuenta · Prode',
    loadComponent: () =>
      import('./features/auth/register/register.component').then((m) => m.RegisterComponent),
  },
  { path: '**', redirectTo: '' },
];
