import { Component, OnInit, computed, effect, inject, input, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { CLOCK } from '../../../core/clock/clock';
import { CurrentTime } from '../../../core/clock/current-time';
import { MatchDto, TeamDto } from '../../../core/tournaments/tournament.models';
import { httpErrorMessage } from '../../../shared/http-error-message';
import { SpecialPredictionDto } from '../special-prediction.models';
import { SpecialPredictionService } from '../special-prediction.service';

// Mismo límite que valida el backend.
export const MAX_TOP_SCORER_LENGTH = 100;

// Sección "Campeón y goleador" del detalle de liga. Recibe los partidos del torneo: de ellos salen
// los equipos del selector y el primer partido, que marca el cierre.
@Component({
  selector: 'app-special-prediction',
  imports: [ReactiveFormsModule],
  templateUrl: './special-prediction.component.html',
  styleUrl: './special-prediction.component.css',
})
export class SpecialPredictionComponent implements OnInit {
  private readonly service = inject(SpecialPredictionService);
  private readonly clock = inject(CLOCK);
  private readonly currentTime = inject(CurrentTime);

  readonly leagueId = input.required<number>();
  readonly matches = input.required<MatchDto[]>();

  protected readonly form = inject(FormBuilder).group({
    championTeamId: [null as number | null, Validators.required],
    topScorerName: ['', topScorerValidator],
  });

  // Pronóstico guardado: undefined mientras carga, null si el usuario todavía no eligió.
  protected readonly prediction = signal<SpecialPredictionDto | null | undefined>(undefined);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saveError = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly saved = signal(false);
  protected readonly submitted = signal(false);

  // Equipos del torneo sin repetir, por nombre.
  protected readonly teams = computed<TeamDto[]>(() => {
    const byId = new Map<number, TeamDto>();
    for (const match of this.matches()) {
      byId.set(match.homeTeam.id, match.homeTeam);
      byId.set(match.awayTeam.id, match.awayTeam);
    }
    return [...byId.values()].sort((a, b) => a.name.localeCompare(b.name, 'es'));
  });

  // Usa la hora reactiva para que la sección se bloquee sola si la pantalla queda abierta.
  protected readonly closed = computed(() => hasTournamentStarted(this.matches(), this.currentTime.now()));

  constructor() {
    // Los campos se bloquean al cierre y mientras se guarda, para no perder lo que se escriba entre medio.
    effect(() => {
      if (this.closed() || this.saving()) {
        this.form.disable();
      } else {
        this.form.enable();
      }
    });
  }

  ngOnInit(): void {
    this.service.getMine(this.leagueId()).subscribe({
      next: (prediction) => this.showPrediction(prediction),
      error: (error: unknown) => this.loadError.set(httpErrorMessage(error)),
    });
  }

  protected submit(): void {
    // Se mira la hora en este instante, no la última que refrescó la pantalla.
    if (hasTournamentStarted(this.matches(), this.clock.now())) {
      this.currentTime.refresh();
      return;
    }
    if (this.saving()) {
      return;
    }
    this.submitted.set(true);
    if (this.form.invalid) {
      return;
    }

    const { championTeamId, topScorerName } = this.form.getRawValue();
    this.saveError.set(null);
    this.saved.set(false);
    this.saving.set(true);
    this.service
      .save(this.leagueId(), {
        championTeamId: championTeamId!,
        topScorerName: topScorerName!.trim(),
      })
      .subscribe({
        next: (prediction) => {
          this.saving.set(false);
          this.saved.set(true);
          this.showPrediction(prediction);
        },
        error: (error: unknown) => {
          this.saving.set(false);
          this.saveError.set(httpErrorMessage(error));
          // Si el torneo empezó mientras la pantalla estaba abierta (409), se bloquea ya.
          this.currentTime.refresh();
        },
      });
  }

  // Mensajes de validación, solo después de intentar guardar.
  protected championError(): string | null {
    return this.submitted() && this.form.controls.championTeamId.invalid
      ? 'El campeón es obligatorio.'
      : null;
  }

  protected topScorerError(): string | null {
    const field = this.form.controls.topScorerName;
    if (!this.submitted() || !field.invalid) {
      return null;
    }
    return field.hasError('required')
      ? 'El goleador es obligatorio.'
      : `El goleador no puede tener más de ${MAX_TOP_SCORER_LENGTH} caracteres.`;
  }

  private showPrediction(prediction: SpecialPredictionDto | null): void {
    this.prediction.set(prediction);
    this.form.setValue({
      championTeamId: prediction?.championTeamId ?? null,
      topScorerName: prediction?.topScorerName ?? '',
    });
  }
}

// El torneo comienza con su partido más temprano, desde el instante exacto del inicio. getTime() compara
// instantes, así que no depende de la zona horaria.
function hasTournamentStarted(matches: MatchDto[], now: Date): boolean {
  return matches.some((match) => now.getTime() >= Date.parse(match.kickoffUtc));
}

// Obligatorio y con largo máximo, medido sin los espacios de los extremos (igual que el backend).
function topScorerValidator(control: AbstractControl<string | null>): ValidationErrors | null {
  const length = (control.value ?? '').trim().length;
  if (length === 0) {
    return { required: true };
  }
  return length > MAX_TOP_SCORER_LENGTH ? { maxlength: true } : null;
}
