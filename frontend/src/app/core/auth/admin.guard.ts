import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

// Protege la zona de administración: sin sesión redirige al login y, si el usuario no es
// administrador, a "Mis ligas". Solo mejora la interfaz: la seguridad real está en el backend (403).
export const adminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.isAuthenticated()) {
    return router.createUrlTree(['/login']);
  }
  return auth.currentUser()?.isAdmin ? true : router.createUrlTree(['/']);
};
