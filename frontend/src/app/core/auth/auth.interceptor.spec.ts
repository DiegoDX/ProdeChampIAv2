import type { Mock, MockInstance } from 'vitest';
import { TestBed } from '@angular/core/testing';
import {
  HttpClient,
  HttpErrorResponse,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

describe('authInterceptor', () => {
  const leaguesUrl = `${environment.apiUrl}/leagues`;
  let token: string | null;
  let logout: Mock;
  let http: HttpClient;
  let httpTesting: HttpTestingController;
  let router: Router;
  let navigateByUrl: MockInstance<Router['navigateByUrl']>;

  beforeEach(() => {
    token = null;
    logout = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: { getToken: () => token, logout } },
      ],
    });
    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    // Router.navigate también termina en navigateByUrl, así el test no depende de cuál use la implementación.
    navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
  });

  afterEach(() => httpTesting.verify());

  function navigatedUrls(): string[] {
    return navigateByUrl.mock.calls.map(([url]) =>
      typeof url === 'string' ? url : router.serializeUrl(url as UrlTree),
    );
  }

  describe('Authorization header', () => {
    it('authInterceptor_WithToken_AddsBearerHeader', () => {
      token = 'jwt-de-prueba';

      http.get(leaguesUrl).subscribe();

      const req = httpTesting.expectOne(leaguesUrl);
      expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-de-prueba');
      req.flush([]);
    });

    it('authInterceptor_WithoutToken_DoesNotAddHeader', () => {
      token = null;

      http.get(leaguesUrl).subscribe();

      const req = httpTesting.expectOne(leaguesUrl);
      expect(req.request.headers.has('Authorization')).toBe(false);
      req.flush([]);
    });

    it('authInterceptor_TokenChangesBetweenRequests_UsesCurrentToken', () => {
      token = 'primer-token';
      http.get(leaguesUrl).subscribe();
      httpTesting.expectOne(leaguesUrl).flush([]);

      token = 'segundo-token';
      http.get(leaguesUrl).subscribe();

      const req = httpTesting.expectOne(leaguesUrl);
      expect(req.request.headers.get('Authorization')).toBe('Bearer segundo-token');
      req.flush([]);
    });

    it('authInterceptor_WithToken_KeepsMethodAndBody', () => {
      token = 'jwt-de-prueba';
      const body = { name: 'Los del barrio', tournamentId: 1 };

      http.post(leaguesUrl, body).subscribe();

      const req = httpTesting.expectOne(leaguesUrl);
      expect(req.request.method).toBe('POST');
      expect(req.request.body).toEqual(body);
      expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-de-prueba');
      req.flush({});
    });

    // El token no debe filtrarse a otros dominios (por ejemplo, un CDN o una API de terceros).
    it('authInterceptor_RequestOutsideApi_DoesNotAddHeader', () => {
      token = 'jwt-de-prueba';
      const externalUrl = 'https://otro-dominio.example/recurso';

      http.get(externalUrl).subscribe();

      const req = httpTesting.expectOne(externalUrl);
      expect(req.request.headers.has('Authorization')).toBe(false);
      req.flush({});
    });
  });

  describe('401 handling', () => {
    it('authInterceptor_Unauthorized_LogsOutAndRedirectsToLogin', () => {
      token = 'jwt-vencido';

      http.get(leaguesUrl).subscribe({ error: () => undefined });
      httpTesting.expectOne(leaguesUrl).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(logout).toHaveBeenCalledTimes(1);
      expect(navigatedUrls()).toEqual(['/login']);
    });

    it('authInterceptor_Unauthorized_PropagatesErrorToCaller', () => {
      token = 'jwt-vencido';
      let error: HttpErrorResponse | undefined;

      http.get(leaguesUrl).subscribe({ error: (e: HttpErrorResponse) => (error = e) });
      httpTesting.expectOne(leaguesUrl).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(error?.status).toBe(401);
    });

    // En /auth/login un 401 significa credenciales incorrectas: la pantalla de login muestra el error
    // y no hay sesión que cerrar ni redirección que hacer.
    it('authInterceptor_UnauthorizedOnLogin_DoesNotLogOutOrRedirect', () => {
      token = null;
      const loginUrl = `${environment.apiUrl}/auth/login`;
      let error: HttpErrorResponse | undefined;

      http.post(loginUrl, { email: 'ana@prode.test', password: 'mala' }).subscribe({
        error: (e: HttpErrorResponse) => (error = e),
      });
      httpTesting
        .expectOne(loginUrl)
        .flush(
          { title: 'Email o contraseña incorrectos.' },
          { status: 401, statusText: 'Unauthorized' },
        );

      expect(error?.status).toBe(401);
      expect(logout).not.toHaveBeenCalled();
      expect(navigateByUrl).not.toHaveBeenCalled();
    });

    it.each([400, 403, 404, 500])('authInterceptor_Status%i_DoesNotLogOutOrRedirect', (status) => {
      token = 'jwt-de-prueba';
      let error: HttpErrorResponse | undefined;

      http.get(leaguesUrl).subscribe({ error: (e: HttpErrorResponse) => (error = e) });
      httpTesting.expectOne(leaguesUrl).flush(null, { status, statusText: 'Error' });

      expect(error?.status).toBe(status);
      expect(logout).not.toHaveBeenCalled();
      expect(navigateByUrl).not.toHaveBeenCalled();
    });

    it('authInterceptor_SuccessfulResponse_DoesNotLogOut', () => {
      token = 'jwt-de-prueba';
      let body: unknown;

      http.get(leaguesUrl).subscribe((b) => (body = b));
      httpTesting.expectOne(leaguesUrl).flush([{ id: 1 }]);

      expect(body).toEqual([{ id: 1 }]);
      expect(logout).not.toHaveBeenCalled();
    });
  });
});
