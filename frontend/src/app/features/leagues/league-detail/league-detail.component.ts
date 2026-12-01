import { Component, computed, input, numberAttribute, signal } from '@angular/core';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import {
  MyPredictionDto,
  MatchPredictionDto,
  UpsertPredictionRequest,
} from '../../predictions/prediction.models';

export type LeagueTab = 'matches' | 'ranking';

// Un partido con el pronóstico del usuario actual (null si no pronosticó).
export interface MatchItem {
  match: MatchDto;
  prediction: MyPredictionDto | null;
}

// Partidos de un mismo día en la zona horaria del navegador. `date` es la fecha local "AAAA-MM-DD".
export interface MatchDayGroup {
  date: string;
  items: MatchItem[];
}

// Pronósticos de los demás miembros para un partido comenzado.
export interface OpenMatchPredictions {
  matchId: number;
  entries: MatchPredictionDto[];
}

// Detalle de una liga con dos pestañas: Partidos y Ranking. El id llega del parámetro de ruta
// `leagues/:id` por enlace de inputs del router (withComponentInputBinding).
@Component({
  selector: 'app-league-detail',
  template: '',
})
export class LeagueDetailComponent {
  readonly id = input.required<number, unknown>({ transform: numberAttribute });

  readonly activeTab = signal<LeagueTab>('matches');

  // Partidos que todavía no comenzaron, del más cercano al más lejano.
  readonly upcomingGroups = computed<MatchDayGroup[]>(() => {
    throw new Error('Not implemented');
  });

  // Partidos que ya comenzaron (en juego o finalizados), del más reciente al más antiguo.
  readonly playedGroups = computed<MatchDayGroup[]>(() => {
    throw new Error('Not implemented');
  });

  readonly openPredictions = signal<OpenMatchPredictions | null>(null);

  selectTab(tab: LeagueTab): void {
    throw new Error('Not implemented');
  }

  savePrediction(match: MatchDto, request: UpsertPredictionRequest): void {
    throw new Error('Not implemented');
  }

  showPredictions(match: MatchDto): void {
    throw new Error('Not implemented');
  }
}
