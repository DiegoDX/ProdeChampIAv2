import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthService, TOKEN_STORAGE_KEY, USER_STORAGE_KEY } from './auth.service';

// Una sesión guardada con un usuario de otra forma (por ejemplo, de una versión anterior)
// se descarta entera, igual que una sesión ilegible.
describe('AuthService session restore with unexpected user shape', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  it.each([
    ['empty object', {}],
    ['missing displayName', { id: 7, email: 'ana@prode.test', isAdmin: false }],
    ['id as string', { id: '7', email: 'ana@prode.test', displayName: 'Ana', isAdmin: false }],
    ['array', [1, 2, 3]],
    ['number', 42],
  ])(
    'constructor_StoredUserWithWrongShape_StartsWithoutSessionAndClearsStorage (%s)',
    (_, user) => {
      localStorage.setItem(TOKEN_STORAGE_KEY, 'jwt-guardado');
      localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(user));
      TestBed.configureTestingModule({
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });

      const service = TestBed.inject(AuthService);

      expect(service.isAuthenticated()).toBe(false);
      expect(service.currentUser()).toBeNull();
      expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
      expect(localStorage.getItem(USER_STORAGE_KEY)).toBeNull();
    },
  );
});
