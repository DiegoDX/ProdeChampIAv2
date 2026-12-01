import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { CLOCK } from '../../../core/clock/clock';
import { CurrentTime } from '../../../core/clock/current-time';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { MyPredictionDto, UpsertPredictionRequest } from '../prediction.models';

// Mismos límites que valida el backend.
export const MIN_GOALS = 0;
export const MAX_GOALS = 20;

// Tarjeta de un partido con el pronóstico del usuario. Componente de presentación: no llama al
// API; emite `save` con los goles y `viewPredictions` para ver los pronósticos de los demás.
@Component({
  selector: 'app-match-prediction',
  imports: [ReactiveFormsModule, DatePipe],
  templateUrl: './match-prediction.component.html',
  styleUrl: './match-prediction.component.css',
})
export class MatchPredictionComponent {
  private readonly clock = inject(CLOCK);
  private readonly currentTime = inject(CurrentTime);

  readonly match = input.required<MatchDto>();
  readonly prediction = input<MyPredictionDto | null>(null);
  // Estado del guardado, que maneja quien llama al API: mientras se guarda y cuando terminó bien.
  readonly saving = input(false);
  readonly saved = input(false);

  readonly save = output<UpsertPredictionRequest>();
  readonly viewPredictions = output<void>();

  readonly form = inject(FormBuilder).group({
    homeGoals: [null as number | null, goalValidators()],
    awayGoals: [null as number | null, goalValidators()],
  });

  // El pronóstico se cierra al comenzar el partido: desde el instante exacto del inicio.
  // getTime() compara instantes, así que no depende de la zona horaria. Usa la hora reactiva
  // para que la tarjeta se bloquee sola si la pantalla queda abierta cuando empieza el partido.
  readonly started = computed(() => hasStarted(this.match(), this.currentTime.now()));
  readonly finished = computed(() => this.match().status === 'Finished');

  protected readonly submitted = signal(false);

  constructor() {
    // Carga el pronóstico guardado y bloquea los campos si el partido ya comenzó.
    effect(() => {
      const prediction = this.prediction();
      this.form.setValue({
        homeGoals: prediction?.homeGoals ?? null,
        awayGoals: prediction?.awayGoals ?? null,
      });
      if (this.started()) {
        this.form.disable();
      } else {
        this.form.enable();
      }
    });
  }

  submit(): void {
    // Se mira la hora en este instante, no la última que refrescó la pantalla.
    if (hasStarted(this.match(), this.clock.now())) {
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

    const { homeGoals, awayGoals } = this.form.getRawValue();
    this.save.emit({ homeGoals: homeGoals!, awayGoals: awayGoals! });
  }

  // Mensaje de validación de un campo, solo después de intentar guardar.
  protected goalsError(control: 'homeGoals' | 'awayGoals'): string | null {
    const field = this.form.controls[control];
    if (!this.submitted() || field.disabled || field.valid) {
      return null;
    }
    return field.hasError('required')
      ? 'Los goles son obligatorios.'
      : `Los goles deben ser un número entero entre ${MIN_GOALS} y ${MAX_GOALS}.`;
  }

  // Un solo mensaje por tipo de error, aunque fallen los dos campos.
  protected validationMessages(): string[] {
    const messages = [this.goalsError('homeGoals'), this.goalsError('awayGoals')];
    return [...new Set(messages.filter((m): m is string => m !== null))];
  }
}

function hasStarted(match: MatchDto, now: Date): boolean {
  return now.getTime() >= Date.parse(match.kickoffUtc);
}

function goalValidators() {
  return [
    Validators.required,
    Validators.min(MIN_GOALS),
    Validators.max(MAX_GOALS),
    Validators.pattern(/^\d+$/),
  ];
}
