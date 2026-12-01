import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { authGuard } from './auth.guard';
import { AuthService } from './auth.service';

describe('authGuard', () => {
  const isAuthenticated = signal(false);

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isAuthenticated: isAuthenticated.asReadonly() } },
      ],
    });
  });

  function runGuard(url = '/leagues') {
    const route = {} as ActivatedRouteSnapshot;
    const state = { url } as RouterStateSnapshot;
    return TestBed.runInInjectionContext(() => authGuard(route, state));
  }

  it('authGuard_WithSession_AllowsNavigation', () => {
    isAuthenticated.set(true);

    expect(runGuard()).toBe(true);
  });

  it('authGuard_WithoutSession_ReturnsUrlTreeToLogin', () => {
    isAuthenticated.set(false);

    const result = runGuard();

    expect(result).toBeInstanceOf(UrlTree);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/login');
  });

  // El guard devuelve un UrlTree en lugar de navegar por su cuenta: así el router cancela y redirige en un solo paso.
  it('authGuard_WithoutSession_DoesNotNavigateImperatively', () => {
    isAuthenticated.set(false);
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate');
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl');

    runGuard();

    expect(navigate).not.toHaveBeenCalled();
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  // El guard lee el estado al momento de navegar, no el que había cuando se creó.
  it('authGuard_SessionEndsAfterFirstCheck_RedirectsOnNextCheck', () => {
    isAuthenticated.set(true);
    expect(runGuard()).toBe(true);

    isAuthenticated.set(false);

    expect(runGuard()).toBeInstanceOf(UrlTree);
  });
});
