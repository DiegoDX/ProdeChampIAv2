import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { TournamentDto } from '../../../core/tournaments/tournament.models';
import { LeagueDto } from '../league.models';

// Pantalla para crear una liga: nombre y torneo; al crearla muestra el código de invitación.
@Component({
  selector: 'app-create-league',
  imports: [ReactiveFormsModule],
  template: '',
})
export class CreateLeagueComponent {
  readonly form = inject(FormBuilder).nonNullable.group({
    name: [''],
    tournamentId: [null as number | null],
  });

  readonly tournaments = signal<TournamentDto[]>([]);
  readonly pending = signal(false);
  readonly serverError = signal<string | null>(null);
  readonly createdLeague = signal<LeagueDto | null>(null);

  submit(): void {
    throw new Error('Not implemented');
  }

  copyInviteCode(): Promise<void> {
    throw new Error('Not implemented');
  }
}
