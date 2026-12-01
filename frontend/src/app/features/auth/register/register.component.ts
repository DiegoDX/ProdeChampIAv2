import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { httpErrorMessage } from '../../../shared/http-error-message';

// Mismos límites que valida el backend al registrar.
export const DISPLAY_NAME_MIN_LENGTH = 2;
export const DISPLAY_NAME_MAX_LENGTH = 40;
export const PASSWORD_MIN_LENGTH = 8;

// Pantalla de registro de usuario.
@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './register.component.html',
  styleUrl: '../auth-form.css',
})
export class RegisterComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    displayName: [
      '',
      [
        Validators.required,
        Validators.minLength(DISPLAY_NAME_MIN_LENGTH),
        Validators.maxLength(DISPLAY_NAME_MAX_LENGTH),
      ],
    ],
    password: ['', [Validators.required, Validators.minLength(PASSWORD_MIN_LENGTH)]],
  });

  // Límites que muestran los mensajes de validación.
  protected readonly displayNameMinLength = DISPLAY_NAME_MIN_LENGTH;
  protected readonly displayNameMaxLength = DISPLAY_NAME_MAX_LENGTH;
  protected readonly passwordMinLength = PASSWORD_MIN_LENGTH;

  readonly pending = signal(false);
  readonly serverError = signal<string | null>(null);

  submit(): void {
    if (this.pending()) {
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.pending.set(true);
    this.serverError.set(null);
    this.auth.register(this.form.getRawValue()).subscribe({
      next: () => {
        this.pending.set(false);
        void this.router.navigateByUrl('/');
      },
      error: (error: unknown) => {
        this.pending.set(false);
        this.serverError.set(httpErrorMessage(error));
      },
    });
  }

  // Muestra el error de un campo solo después de tocarlo o de intentar enviar.
  showError(control: 'email' | 'displayName' | 'password', error: string): boolean {
    const field = this.form.controls[control];
    return field.touched && field.hasError(error);
  }
}
