import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';

// Stub: el formulario existe sin validaciones ni plantilla; la lógica se implementa en el issue #10.
@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule],
  template: '',
})
export class RegisterComponent {
  readonly form = inject(FormBuilder).nonNullable.group({
    email: [''],
    displayName: [''],
    password: [''],
  });

  submit(): void {
    throw new Error('Not implemented');
  }
}
