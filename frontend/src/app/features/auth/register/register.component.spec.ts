import type { Mock, MockInstance } from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { AuthResponse } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import { RegisterComponent } from './register.component';

const authResponse: AuthResponse = {
  token: 'jwt-de-prueba',
  user: { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false },
};

const validData = { email: 'ana@prode.test', displayName: 'Ana', password: 'secreto123' };

describe('RegisterComponent', () => {
  let fixture: ComponentFixture<RegisterComponent>;
  let component: RegisterComponent;
  let response$: Subject<AuthResponse>;
  let register: Mock;
  let router: Router;
  let navigateByUrl: MockInstance<Router['navigateByUrl']>;

  beforeEach(async () => {
    response$ = new Subject<AuthResponse>();
    register = vi.fn(() => response$.asObservable());
    await TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: { register } }],
    }).compileComponents();

    router = TestBed.inject(Router);
    navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(RegisterComponent);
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
      expect(text()).not.toContain('caracteres');
    });

    it('submit_EmptyForm_ShowsRequiredMessagesInSpanish', async () => {
      component.submit();
      await render();

      expect(text()).toContain('El email es obligatorio.');
      expect(text()).toContain('El nombre es obligatorio.');
      expect(text()).toContain('La contraseña es obligatoria.');
    });

    it('submit_EmptyForm_DoesNotCallRegister', () => {
      component.submit();

      expect(register).not.toHaveBeenCalled();
    });

    it('submit_InvalidEmailFormat_ShowsFormatMessage', async () => {
      component.form.setValue({ ...validData, email: 'ana-sin-arroba' });

      component.submit();
      await render();

      expect(text()).toContain('El email no tiene un formato válido.');
      expect(register).not.toHaveBeenCalled();
    });

    // Mismos límites que el backend: el nombre va de 2 a 40 caracteres.
    it.each([
      [1, 'A'],
      [41, 'A'.repeat(41)],
    ])('submit_DisplayNameWith%iCharacters_ShowsLengthMessage', async (_length, displayName) => {
      component.form.setValue({ ...validData, displayName });

      component.submit();
      await render();

      expect(text()).toContain('El nombre debe tener entre 2 y 40 caracteres.');
      expect(register).not.toHaveBeenCalled();
    });

    it('submit_PasswordShorterThan8_ShowsLengthMessage', async () => {
      component.form.setValue({ ...validData, password: '1234567' });

      component.submit();
      await render();

      expect(text()).toContain('La contraseña debe tener al menos 8 caracteres.');
      expect(register).not.toHaveBeenCalled();
    });

    it('form_EmptyFields_IsInvalid', () => {
      expect(component.form.valid).toBe(false);
    });
  });

  describe('submit', () => {
    it('submit_ValidForm_CallsRegisterWithData', () => {
      component.form.setValue(validData);

      component.submit();

      expect(register).toHaveBeenCalledWith(validData);
    });

    // Valores justo en el borde de cada regla: deben aceptarse.
    it('submit_BoundaryValues_CallsRegister', () => {
      const boundary = { email: 'a@b.co', displayName: 'A'.repeat(40), password: '12345678' };
      component.form.setValue(boundary);

      component.submit();

      expect(register).toHaveBeenCalledWith(boundary);
    });

    it('submit_DisplayNameWithTwoCharacters_CallsRegister', () => {
      component.form.setValue({ ...validData, displayName: 'Al' });

      component.submit();

      expect(register).toHaveBeenCalledTimes(1);
    });

    it('submit_RegisterSucceeds_NavigatesToHome', () => {
      component.form.setValue(validData);

      component.submit();
      response$.next(authResponse);
      response$.complete();

      expect(navigatedUrls()).toEqual(['/']);
    });

    it('submit_Pending_DisablesSubmitButton', async () => {
      component.form.setValue(validData);

      component.submit();
      await render();

      expect(submitButton()?.disabled).toBe(true);
    });

    it('submit_EmailAlreadyRegistered_ShowsServerMessageAndStaysOnPage', async () => {
      component.form.setValue(validData);

      component.submit();
      response$.error(
        new HttpErrorResponse({
          status: 409,
          error: { title: 'Ya existe un usuario registrado con ese email.' },
        }),
      );
      await render();

      expect(text()).toContain('Ya existe un usuario registrado con ese email.');
      expect(navigateByUrl).not.toHaveBeenCalled();
      expect(submitButton()?.disabled).toBe(false);
    });

    it('submit_ServerUnreachable_ShowsGenericMessage', async () => {
      component.form.setValue(validData);

      component.submit();
      response$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(text()).toContain('No se pudo completar la solicitud. Intenta de nuevo.');
    });
  });
});
