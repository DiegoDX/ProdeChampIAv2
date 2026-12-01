import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

// Endpoints donde un 401 significa credenciales incorrectas, no una sesión vencida.
const credentialEndpoints = ['/auth/login', '/auth/register'].map(
  (path) => `${environment.apiUrl}${path}`,
);

// Agrega el token a las peticiones al API y, ante un 401, cierra la sesión y redirige al login.
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!isApiRequest(req.url)) {
    return next(req);
  }

  const token = auth.getToken();
  const request = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

  return next(request).pipe(
    catchError((error: unknown) => {
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        !credentialEndpoints.includes(req.url)
      ) {
        auth.logout();
        void router.navigateByUrl('/login');
      }
      return throwError(() => error);
    }),
  );
};

// El token solo viaja al API propio, nunca a otros dominios. Si apiUrl está vacío
// (mismo origen), solo cuentan las URL relativas.
function isApiRequest(url: string): boolean {
  if (environment.apiUrl) {
    return url === environment.apiUrl || url.startsWith(`${environment.apiUrl}/`);
  }
  return !/^[a-z][a-z\d+.-]*:\/\//i.test(url);
}
