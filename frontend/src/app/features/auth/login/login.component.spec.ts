import type { Mock, MockInstance } from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { AuthResponse } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import { LoginComponent } from './login.component';

const authResponse: AuthResponse = {
  token: 'jwt-de-prueba',
  user: { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false },
};

describe('LoginComponent', () => {
  let fixture: ComponentFixture<LoginComponent>;
  let component: LoginComponent;
  let response$: Subject<AuthResponse>;
  let login: Mock;
  let router: Router;
  let navigateByUrl: MockInstance<Router['navigateByUrl']>;

  beforeEach(async () => {
    response$ = new Subject<AuthResponse>();
    login = vi.fn(() => response$.asObservable());
    await TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: { login } }],
    }).compileComponents();

    router = TestBed.inject(Router);
    navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(LoginComponent);
    component = fixture.componentInstance;
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  function submitButton(): HTMLButtonElement | null {
    return (fixture.nativeElement as HTMLElement).querySelector('button[type="submit"]');
  }

  function navigatedUrls(): string[] {
    return navigateByUrl.mock.calls.map(([url]) =>
      typeof url === 'string' ? url : router.serializeUrl(url as UrlTree),
    );
  }

  describe('validation', () => {
    it('render_Initially_ShowsNoErrorMessages', () => {
      expect(text()).not.toContain('obligatori');
      expect(text()).not.toContain('formato válido');
    });

    it('submit_EmptyForm_ShowsRequiredMessagesInSpanish', async () => {
      component.submit();
      await render();

      expect(text()).toContain('El email es obligatorio.');
      expect(text()).toContain('La contraseña es obligatoria.');
    });

    it('submit_EmptyForm_DoesNotCallLogin', () => {
      component.submit();

      expect(login).not.toHaveBeenCalled();
    });

    it('submit_InvalidEmailFormat_ShowsFormatMessageAndDoesNotCallLogin', async () => {
      component.form.setValue({ email: 'ana-sin-arroba', password: 'secreto123' });

      component.submit();
      await render();

      expect(text()).toContain('El email no tiene un formato válido.');
      expect(login).not.toHaveBeenCalled();
    });

    it('form_EmailTouchedAndEmpty_ShowsRequiredMessageWithoutSubmitting', async () => {
      component.form.controls.email.markAsTouched();
      await render();

      expect(text()).toContain('El email es obligatorio.');
    });

    it('form_EmptyFields_IsInvalid', () => {
      expect(component.form.valid).toBe(false);
    });
  });

  describe('submit', () => {
    it('submit_ValidForm_CallsLoginWithCredentials', () => {
      component.form.setValue({ email: 'ana@prode.test', password: 'secreto123' });

      component.submit();

      expect(login).toHaveBeenCalledWith({ email: 'ana@prode.test', password: 'secreto123' });
    });

    it('submit_LoginSucceeds_NavigatesToHome', () => {
      component.form.setValue({ email: 'ana@prode.test', password: 'secreto123' });

      component.submit();
      response$.next(authResponse);
      response$.complete();

      expect(navigatedUrls()).toEqual(['/']);
    });

    it('submit_Pending_DisablesSubmitButton', async () => {
      component.form.setValue({ email: 'ana@prode.test', password: 'secreto123' });

      component.submit();
      await render();

      expect(submitButton()?.disabled).toBe(true);
    });

    it('submit_Pending_IgnoresSecondSubmit', () => {
      component.form.setValue({ email: 'ana@prode.test', password: 'secreto123' });

      component.submit();
      component.submit();

      expect(login).toHaveBeenCalledTimes(1);
    });

    it('submit_InvalidCredentials_ShowsServerMessageAndStaysOnPage', async () => {
      component.form.setValue({ email: 'ana@prode.test', password: 'mala' });

      component.submit();
      response$.error(
        new HttpErrorResponse({ status: 401, error: { title: 'Email o contraseña incorrectos.' } }),
      );
      await render();

      expect(text()).toContain('Email o contraseña incorrectos.');
      expect(navigateByUrl).not.toHaveBeenCalled();
      expect(submitButton()?.disabled).toBe(false);
    });

    // Sin respuesta del servidor (status 0) no hay título que mostrar: se usa un mensaje genérico.
    it('submit_ServerUnreachable_ShowsGenericMessage', async () => {
      component.form.setValue({ email: 'ana@prode.test', password: 'secreto123' });

      component.submit();
      response$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(text()).toContain('No se pudo completar la solicitud. Intenta de nuevo.');
    });
  });
});
