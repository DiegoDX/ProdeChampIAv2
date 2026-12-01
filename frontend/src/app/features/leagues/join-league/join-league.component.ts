import { Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { httpErrorMessage } from '../../../shared/http-error-message';
import { LeagueService } from '../league.service';

// Pantalla para unirse a una liga con un código de invitación.
@Component({
  selector: 'app-join-league',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './join-league.component.html',
  styleUrl: '../league-form.css',
})
export class JoinLeagueComponent {
  private readonly leagueService = inject(LeagueService);
  private readonly router = inject(Router);

  readonly form = inject(FormBuilder).nonNullable.group({
    inviteCode: ['', notBlankValidator],
  });

  readonly pending = signal(false);
  readonly serverError = signal<string | null>(null);
  protected readonly submitted = signal(false);

  submit(): void {
    if (this.pending()) {
      return;
    }
    this.submitted.set(true);
    if (this.form.invalid) {
      return;
    }

    this.pending.set(true);
    this.serverError.set(null);
    // El backend no distingue mayúsculas de minúsculas en el código.
    const inviteCode = this.form.getRawValue().inviteCode.trim();
    this.leagueService.joinLeague({ inviteCode }).subscribe({
      next: (league) => {
        this.pending.set(false);
        void this.router.navigateByUrl(`/leagues/${league.id}`);
      },
      error: (error: unknown) => {
        this.pending.set(false);
        this.serverError.set(httpErrorMessage(error));
      },
    });
  }

  protected showRequired(): boolean {
    const field = this.form.controls.inviteCode;
    return (this.submitted() || field.touched) && field.hasError('required');
  }
}

function notBlankValidator(control: AbstractControl<string>): ValidationErrors | null {
  return (control.value ?? '').trim().length === 0 ? { required: true } : null;
}
