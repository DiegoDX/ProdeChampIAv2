import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { adminGuard } from './admin.guard';
import { UserDto } from './auth.models';
import { AuthService } from './auth.service';

const admin: UserDto = { id: 1, email: 'admin@prode.test', displayName: 'Admin', isAdmin: true };
const commonUser: UserDto = { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false };

describe('adminGuard', () => {
  const currentUser = signal<UserDto | null>(null);
  const isAuthenticated = signal(false);

  beforeEach(() => {
    setSession(null);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            currentUser: currentUser.asReadonly(),
            isAuthenticated: isAuthenticated.asReadonly(),
          },
        },
      ],
    });
  });

  function setSession(user: UserDto | null): void {
    currentUser.set(user);
    isAuthenticated.set(user !== null);
  }

  function runGuard() {
    const route = {} as ActivatedRouteSnapshot;
    const state = { url: '/admin' } as RouterStateSnapshot;
    return TestBed.runInInjectionContext(() => adminGuard(route, state));
  }

  function expectRedirectTo(url: string): void {
    const result = runGuard();

    expect(result).toBeInstanceOf(UrlTree);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe(url);
  }

  it('adminGuard_Admin_AllowsNavigation', () => {
    setSession(admin);

    expect(runGuard()).toBe(true);
  });

  it('adminGuard_CommonUser_ReturnsUrlTreeToMyLeagues', () => {
    setSession(commonUser);

    expectRedirectTo('/');
  });

  it('adminGuard_WithoutSession_ReturnsUrlTreeToLogin', () => {
    setSession(null);

    expectRedirectTo('/login');
  });

  // Mismo patrón que authGuard: devuelve un UrlTree, no navega por su cuenta.
  it.each([
    ['CommonUser', commonUser],
    ['WithoutSession', null],
  ])('adminGuard_%s_DoesNotNavigateImperatively', (_scenario, user) => {
    setSession(user);
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate');
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl');

    runGuard();

    expect(navigate).not.toHaveBeenCalled();
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  // El guard lee la sesión al momento de navegar, no la que había en la primera comprobación.
  it('adminGuard_SessionChangesAfterFirstCheck_UsesCurrentSession', () => {
    setSession(admin);
    expect(runGuard()).toBe(true);

    setSession(commonUser);
    expectRedirectTo('/');

    setSession(null);
    expectRedirectTo('/login');
  });
});
