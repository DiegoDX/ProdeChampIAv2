import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';

// Rutas con carga diferida. Las privadas usan authGuard: sin sesión redirigen al login.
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
