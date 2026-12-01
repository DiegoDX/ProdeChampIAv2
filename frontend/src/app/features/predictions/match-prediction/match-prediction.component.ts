import { Component, inject, input, output } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { CLOCK } from '../../../core/clock/clock';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { MyPredictionDto, UpsertPredictionRequest } from '../prediction.models';

// Tarjeta de un partido con el pronóstico del usuario. Componente de presentación: no llama al
// API; emite `save` con los goles y `viewPredictions` para ver los pronósticos de los demás.
@Component({
  selector: 'app-match-prediction',
  imports: [ReactiveFormsModule],
  template: '',
})
export class MatchPredictionComponent {
  private readonly clock = inject(CLOCK);

  readonly match = input.required<MatchDto>();
  readonly prediction = input<MyPredictionDto | null>(null);

  readonly save = output<UpsertPredictionRequest>();
  readonly viewPredictions = output<void>();

  readonly form = inject(FormBuilder).group({
    homeGoals: [null as number | null],
    awayGoals: [null as number | null],
  });

  submit(): void {
    throw new Error('Not implemented');
  }
}
