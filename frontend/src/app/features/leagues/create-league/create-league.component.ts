import { Component, OnInit, computed, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TournamentDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { httpErrorMessage } from '../../../shared/http-error-message';
import { LeagueDto } from '../league.models';
import { LeagueService } from '../league.service';

// Mismos límites que valida el backend (sobre el nombre sin espacios al inicio ni al final).
export const LEAGUE_NAME_MIN_LENGTH = 3;
export const LEAGUE_NAME_MAX_LENGTH = 50;

// Pantalla para crear una liga: nombre y torneo; al crearla muestra el código de invitación.
@Component({
  selector: 'app-create-league',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './create-league.component.html',
  styleUrl: '../league-form.css',
})
export class CreateLeagueComponent implements OnInit {
  private readonly tournamentService = inject(TournamentService);
  private readonly leagueService = inject(LeagueService);

  readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', trimmedNameValidator],
    tournamentId: [null as number | null, Validators.required],
  });

  readonly tournaments = signal<TournamentDto[]>([]);
  readonly loadingTournaments = signal(true);
  readonly tournamentsError = signal<string | null>(null);
  readonly pending = signal(false);
  readonly serverError = signal<string | null>(null);
  readonly createdLeague = signal<LeagueDto | null>(null);
  readonly copyStatus = signal<'copied' | 'failed' | null>(null);

  // No se puede crear una liga para un torneo finalizado: no se ofrece.
  protected readonly availableTournaments = computed(() =>
    this.tournaments().filter((t) => t.status !== 'Finished'),
  );

  protected readonly nameMinLength = LEAGUE_NAME_MIN_LENGTH;
  protected readonly nameMaxLength = LEAGUE_NAME_MAX_LENGTH;
  protected readonly submitted = signal(false);

  ngOnInit(): void {
    this.tournamentService.getTournaments().subscribe({
      next: (tournaments) => {
        this.tournaments.set(tournaments);
        this.loadingTournaments.set(false);
      },
      error: (error: unknown) => {
        this.tournamentsError.set(httpErrorMessage(error));
        this.loadingTournaments.set(false);
      },
    });
  }

  submit(): void {
    if (this.pending()) {
      return;
    }
    this.submitted.set(true);
    if (this.form.invalid) {
      return;
    }

    const { name, tournamentId } = this.form.getRawValue();
    this.pending.set(true);
    this.serverError.set(null);
    this.leagueService.createLeague({ name: name.trim(), tournamentId: tournamentId! }).subscribe({
      next: (league) => {
        this.pending.set(false);
        this.createdLeague.set(league);
      },
      error: (error: unknown) => {
        this.pending.set(false);
        this.serverError.set(httpErrorMessage(error));
      },
    });
  }

  async copyInviteCode(): Promise<void> {
    const league = this.createdLeague();
    if (!league) {
      return;
    }
    try {
      await navigator.clipboard.writeText(league.inviteCode);
      this.copyStatus.set('copied');
    } catch {
      this.copyStatus.set('failed');
    }
  }

  protected showError(control: 'name' | 'tournamentId', error: string): boolean {
    const field = this.form.controls[control];
    return (this.submitted() || field.touched) && field.hasError(error);
  }
}

// El nombre se mide sin espacios al inicio ni al final, como en el backend.
function trimmedNameValidator(control: AbstractControl<string>): ValidationErrors | null {
  const length = (control.value ?? '').trim().length;
  if (length === 0) {
    return { required: true };
  }
  return length < LEAGUE_NAME_MIN_LENGTH || length > LEAGUE_NAME_MAX_LENGTH
    ? { length: true }
    : null;
}
