import { Component, input } from '@angular/core';
import { MatchDto } from '../../../core/tournaments/tournament.models';

// Sección "Campeón y goleador" del detalle de liga. Pendiente de implementar (issue #12).
// Recibe los partidos del torneo: de ellos salen los equipos del selector y el primer partido (el cierre).
@Component({
  selector: 'app-special-prediction',
  template: '',
})
export class SpecialPredictionComponent {
  readonly leagueId = input.required<number>();
  readonly matches = input.required<MatchDto[]>();
}
