import { Component, input } from '@angular/core';
import { RankingEntryDto } from '../ranking.models';

// Tabla del ranking de una liga. Componente de presentación: resalta la fila del usuario actual.
@Component({
  selector: 'app-ranking-table',
  template: '',
})
export class RankingTableComponent {
  readonly entries = input.required<RankingEntryDto[]>();
  readonly currentUserId = input<number | null>(null);
}
