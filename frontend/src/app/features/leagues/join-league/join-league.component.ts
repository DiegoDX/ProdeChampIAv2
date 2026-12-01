import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';

// Pantalla para unirse a una liga con un código de invitación.
@Component({
  selector: 'app-join-league',
  imports: [ReactiveFormsModule],
  template: '',
})
export class JoinLeagueComponent {
  readonly form = inject(FormBuilder).nonNullable.group({
    inviteCode: [''],
  });

  readonly pending = signal(false);
  readonly serverError = signal<string | null>(null);

  submit(): void {
    throw new Error('Not implemented');
  }
}
