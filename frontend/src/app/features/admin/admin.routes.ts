import { Routes } from '@angular/router';

// Rutas de la zona de administración. La ruta padre (/admin) aplica adminGuard a todas.
export const adminRoutes: Routes = [
  {
    path: '',
    title: 'Administración · Prode',
    loadComponent: () =>
      import('./admin-home/admin-home.component').then((m) => m.AdminHomeComponent),
  },
  {
    path: 'tournaments/import',
    title: 'Importar torneo · Prode',
    loadComponent: () =>
      import('./import-tournament/import-tournament.component').then(
        (m) => m.ImportTournamentComponent,
      ),
  },
  {
    path: 'tournaments/:id/results',
    title: 'Resultados · Prode',
    loadComponent: () =>
      import('./match-results/match-results.component').then((m) => m.MatchResultsComponent),
  },
  {
    path: 'tournaments/:id/final-result',
    title: 'Resultado final · Prode',
    loadComponent: () =>
      import('./final-result/final-result.component').then((m) => m.FinalResultComponent),
  },
];
