import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { AuthResponse, UserDto } from './auth.models';
import { AuthService, TOKEN_STORAGE_KEY, USER_STORAGE_KEY } from './auth.service';

const user: UserDto = { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false };
const authResponse: AuthResponse = { token: 'jwt-de-prueba', user };
const loginUrl = `${environment.apiUrl}/auth/login`;
const registerUrl = `${environment.apiUrl}/auth/register`;

describe('AuthService', () => {
  let http: HttpTestingController | undefined;

  // Crea el servicio después de preparar localStorage, porque la sesión se restaura al construirlo.
  function createService(): AuthService {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(AuthService);
  }

  function storeSession(token: string, storedUser: unknown): void {
    localStorage.setItem(TOKEN_STORAGE_KEY, token);
    localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(storedUser));
  }

  function loginAsAna(service: AuthService): void {
    service.login({ email: 'ana@prode.test', password: 'secreto123' }).subscribe();
    http!.expectOne(loginUrl).flush(authResponse);
  }

  beforeEach(() => {
    http = undefined;
    localStorage.clear();
  });

  afterEach(() => {
    http?.verify();
    localStorage.clear();
  });

  describe('login', () => {
    it('login_ValidCredentials_PostsToAuthLoginWithBody', () => {
      const service = createService();
      const body = { email: 'ana@prode.test', password: 'secreto123' };

      service.login(body).subscribe();

      const req = http!.expectOne(loginUrl);
      expect(req.request.method).toBe('POST');
      expect(req.request.body).toEqual(body);
      req.flush(authResponse);
    });

    it('login_Success_StoresTokenAndUserInLocalStorage', () => {
      const service = createService();

      loginAsAna(service);

      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBe('jwt-de-prueba');
      expect(JSON.parse(localStorage.getItem(USER_STORAGE_KEY) ?? 'null')).toEqual(user);
    });

    it('login_Success_ExposesCurrentUserAndSession', () => {
      const service = createService();

      loginAsAna(service);

      expect(service.currentUser()).toEqual(user);
      expect(service.isAuthenticated()).toBe(true);
      expect(service.getToken()).toBe('jwt-de-prueba');
    });

    it('login_Success_EmitsAuthResponse', () => {
      const service = createService();
      let received: AuthResponse | undefined;

      service
        .login({ email: 'ana@prode.test', password: 'secreto123' })
        .subscribe((r) => (received = r));
      http!.expectOne(loginUrl).flush(authResponse);

      expect(received).toEqual(authResponse);
    });

    it('login_InvalidCredentials_DoesNotStoreTokenAndPropagatesError', () => {
      const service = createService();
      let status: number | undefined;

      service.login({ email: 'ana@prode.test', password: 'mala' }).subscribe({
        error: (e) => (status = e.status),
      });
      http!
        .expectOne(loginUrl)
        .flush(
          { title: 'Email o contraseña incorrectos.' },
          { status: 401, statusText: 'Unauthorized' },
        );

      expect(status).toBe(401);
      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
      expect(service.isAuthenticated()).toBe(false);
      expect(service.currentUser()).toBeNull();
    });
  });

  describe('register', () => {
    it('register_ValidData_PostsToAuthRegisterWithBody', () => {
      const service = createService();
      const body = { email: 'ana@prode.test', displayName: 'Ana', password: 'secreto123' };

      service.register(body).subscribe();

      const req = http!.expectOne(registerUrl);
      expect(req.request.method).toBe('POST');
      expect(req.request.body).toEqual(body);
      req.flush(authResponse, { status: 201, statusText: 'Created' });
    });

    it('register_Success_StoresTokenAndStartsSession', () => {
      const service = createService();

      service
        .register({ email: 'ana@prode.test', displayName: 'Ana', password: 'secreto123' })
        .subscribe();
      http!.expectOne(registerUrl).flush(authResponse, { status: 201, statusText: 'Created' });

      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBe('jwt-de-prueba');
      expect(JSON.parse(localStorage.getItem(USER_STORAGE_KEY) ?? 'null')).toEqual(user);
      expect(service.currentUser()).toEqual(user);
      expect(service.isAuthenticated()).toBe(true);
    });

    it('register_EmailAlreadyRegistered_DoesNotStoreTokenAndPropagatesError', () => {
      const service = createService();
      let status: number | undefined;

      service
        .register({ email: 'ana@prode.test', displayName: 'Ana', password: 'secreto123' })
        .subscribe({
          error: (e) => (status = e.status),
        });
      http!
        .expectOne(registerUrl)
        .flush(
          { title: 'Ya existe un usuario registrado con ese email.' },
          { status: 409, statusText: 'Conflict' },
        );

      expect(status).toBe(409);
      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
      expect(service.isAuthenticated()).toBe(false);
    });
  });

  describe('logout', () => {
    it('logout_AfterLogin_RemovesTokenAndUserFromLocalStorage', () => {
      const service = createService();
      loginAsAna(service);

      service.logout();

      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
      expect(localStorage.getItem(USER_STORAGE_KEY)).toBeNull();
    });

    it('logout_AfterLogin_ClearsCurrentUserAndSession', () => {
      const service = createService();
      loginAsAna(service);

      service.logout();

      expect(service.currentUser()).toBeNull();
      expect(service.isAuthenticated()).toBe(false);
      expect(service.getToken()).toBeNull();
    });

    it('logout_WithoutSession_DoesNotThrow', () => {
      const service = createService();

      expect(() => service.logout()).not.toThrow();
      expect(service.isAuthenticated()).toBe(false);
    });

    it('logout_RestoredSession_RemovesStoredSession', () => {
      storeSession('jwt-guardado', user);
      const service = createService();

      service.logout();

      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
      expect(localStorage.getItem(USER_STORAGE_KEY)).toBeNull();
      expect(service.isAuthenticated()).toBe(false);
    });
  });

  describe('session restore', () => {
    it('constructor_StoredTokenAndUser_RestoresSession', () => {
      storeSession('jwt-guardado', user);

      const service = createService();

      expect(service.isAuthenticated()).toBe(true);
      expect(service.currentUser()).toEqual(user);
      expect(service.getToken()).toBe('jwt-guardado');
    });

    it('constructor_EmptyStorage_StartsWithoutSession', () => {
      const service = createService();

      expect(service.isAuthenticated()).toBe(false);
      expect(service.currentUser()).toBeNull();
      expect(service.getToken()).toBeNull();
    });

    // Una sesión a medias (token sin usuario o usuario ilegible) no sirve: se descarta entera.
    it('constructor_TokenWithoutUser_StartsWithoutSessionAndClearsStorage', () => {
      localStorage.setItem(TOKEN_STORAGE_KEY, 'jwt-guardado');

      const service = createService();

      expect(service.isAuthenticated()).toBe(false);
      expect(service.getToken()).toBeNull();
      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
    });

    it('constructor_CorruptStoredUser_StartsWithoutSessionAndClearsStorage', () => {
      localStorage.setItem(TOKEN_STORAGE_KEY, 'jwt-guardado');
      localStorage.setItem(USER_STORAGE_KEY, '{no es json');

      const service = createService();

      expect(service.isAuthenticated()).toBe(false);
      expect(service.currentUser()).toBeNull();
      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
      expect(localStorage.getItem(USER_STORAGE_KEY)).toBeNull();
    });

    it('constructor_UserWithoutToken_StartsWithoutSession', () => {
      localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(user));

      const service = createService();

      expect(service.isAuthenticated()).toBe(false);
      expect(service.currentUser()).toBeNull();
    });
  });
});
