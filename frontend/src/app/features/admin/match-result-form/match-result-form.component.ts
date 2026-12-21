import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { MatchStageLabelPipe } from '../../../shared/match-stage-label.pipe';
import { SetMatchResultRequest } from '../match-result.models';

// Tarjeta para cargar o corregir el resultado de un partido. Componente de presentación: no llama
// al API; emite `save` con los goles ya validados.
@Component({
  selector: 'app-match-result-form',
  imports: [ReactiveFormsModule, DatePipe, MatchStageLabelPipe],
  templateUrl: './match-result-form.component.html',
  styleUrl: './match-result-form.component.css',
})
export class MatchResultFormComponent {
  readonly match = input.required<MatchDto>();
  // Estado del guardado, que maneja quien llama al API.
  readonly saving = input(false);
  readonly saved = input(false);
  readonly error = input<string | null>(null);

  readonly save = output<SetMatchResultRequest>();

  protected readonly form = inject(FormBuilder).group({
    homeGoals: [null as number | null, goalValidators()],
    awayGoals: [null as number | null, goalValidators()],
  });

  // 0 a 0 es un resultado cargado: se compara con null.
  protected readonly hasResult = computed(
    () => this.match().homeGoals !== null && this.match().awayGoals !== null,
  );

  private readonly submitted = signal(false);

  constructor() {
    // Muestra los goles cargados, al abrir la pantalla y después de cada guardado.
    effect(() => {
      const { homeGoals, awayGoals } = this.match();
      this.form.reset({ homeGoals, awayGoals });
      this.submitted.set(false);
    });
  }

  protected submit(): void {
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

  // Mensajes de validación, solo después de intentar guardar y sin repetir el mismo.
  protected validationMessages(): string[] {
    if (!this.submitted()) {
      return [];
    }
    const messages = Object.values(this.form.controls)
      .filter((control) => control.invalid)
      .map((control) =>
        control.hasError('required')
          ? 'Los goles son obligatorios.'
          : 'Los goles deben ser un número entero válido, sin negativos.',
      );
    return [...new Set(messages)];
  }
}

// El backend no fija un máximo de goles para los resultados, a diferencia de los pronósticos. Este es
// el mayor entero que puede leer (int de C#): uno más grande daría un error técnico en inglés.
const MAX_API_INT = 2_147_483_647;

function goalValidators() {
  return [
    Validators.required,
    Validators.min(0),
    Validators.max(MAX_API_INT),
    Validators.pattern(/^\d+$/),
  ];
}
