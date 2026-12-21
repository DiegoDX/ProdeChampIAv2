import { Component, OnInit, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { CLOCK } from '../../../core/clock/clock';
import { CurrentTime } from '../../../core/clock/current-time';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { httpErrorMessage } from '../../../shared/http-error-message';
import { MatchPredictionComponent } from '../../predictions/match-prediction/match-prediction.component';
import {
  MatchPredictionDto,
  MyPredictionDto,
  UpsertPredictionRequest,
} from '../../predictions/prediction.models';
import { PredictionService } from '../../predictions/prediction.service';
import { SpecialPredictionComponent } from '../../predictions/special-prediction/special-prediction.component';
import { RankingTableComponent } from '../../ranking/ranking-table/ranking-table.component';
import { RankingEntryDto } from '../../ranking/ranking.models';
import { LeagueDetailDto } from '../league.models';
import { LeagueService } from '../league.service';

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

// Mensaje de error asociado a un partido (al guardar o al pedir los pronósticos de los demás).
interface MatchMessage {
  matchId: number;
  message: string;
}

// Detalle de una liga con dos pestañas: Partidos y Ranking. El id llega del parámetro de ruta
// `leagues/:id` por enlace de inputs del router (withComponentInputBinding).
@Component({
  selector: 'app-league-detail',
  imports: [
    RouterLink,
    NgTemplateOutlet,
    MatchPredictionComponent,
    RankingTableComponent,
    SpecialPredictionComponent,
  ],
  templateUrl: './league-detail.component.html',
  styleUrl: './league-detail.component.css',
})
export class LeagueDetailComponent implements OnInit {
  private readonly leagueService = inject(LeagueService);
  private readonly tournamentService = inject(TournamentService);
  private readonly predictionService = inject(PredictionService);
  private readonly clock = inject(CLOCK);
  private readonly currentTime = inject(CurrentTime);
  private readonly auth = inject(AuthService);

  readonly id = input.required<number, unknown>({ transform: numberAttribute });

  readonly currentUserId = computed(() => this.auth.currentUser()?.id ?? null);

  readonly activeTab = signal<LeagueTab>('matches');

  protected readonly league = signal<LeagueDetailDto | null>(null);
  protected readonly matches = signal<MatchDto[] | null>(null);
  private readonly myPredictions = signal<Map<number, MyPredictionDto> | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly loading = computed(
    () =>
      this.loadError() === null &&
      (this.league() === null || this.matches() === null || this.myPredictions() === null),
  );

  protected readonly ranking = signal<RankingEntryDto[] | null>(null);
  protected readonly rankingError = signal<string | null>(null);

  readonly openPredictions = signal<OpenMatchPredictions | null>(null);
  protected readonly predictionsError = signal<MatchMessage | null>(null);
  protected readonly saveError = signal<MatchMessage | null>(null);
  // Partido cuyo pronóstico se está guardando, y el último que se guardó bien.
  protected readonly savingMatchId = signal<number | null>(null);
  protected readonly savedMatchId = signal<number | null>(null);

  private readonly items = computed<MatchItem[]>(() => {
    const predictions = this.myPredictions() ?? new Map<number, MyPredictionDto>();
    return (this.matches() ?? []).map((match) => ({
      match,
      prediction: predictions.get(match.id) ?? null,
    }));
  });

  // Partidos que todavía no comenzaron, del más cercano al más lejano.
  readonly upcomingGroups = computed<MatchDayGroup[]>(() =>
    groupByLocalDate(
      this.items()
        .filter((item) => !hasStarted(item.match, this.currentTime.now()))
        .sort((a, b) => kickoff(a) - kickoff(b)),
    ),
  );

  // Partidos que ya comenzaron (en juego o finalizados), del más reciente al más antiguo.
  readonly playedGroups = computed<MatchDayGroup[]>(() =>
    groupByLocalDate(
      this.items()
        .filter((item) => hasStarted(item.match, this.currentTime.now()))
        .sort((a, b) => kickoff(b) - kickoff(a)),
    ),
  );

  ngOnInit(): void {
    const leagueId = this.id();

    this.leagueService.getLeague(leagueId).subscribe({
      next: (league) => {
        this.league.set(league);
        this.tournamentService.getMatches(league.tournamentId).subscribe({
          next: (matches) => this.matches.set(matches),
          error: (error: unknown) => this.loadError.set(httpErrorMessage(error)),
        });
      },
      error: (error: unknown) => this.loadError.set(httpErrorMessage(error)),
    });

    this.predictionService.getMyPredictions(leagueId).subscribe({
      next: (predictions) =>
        this.myPredictions.set(new Map(predictions.map((p) => [p.match.id, p]))),
      error: (error: unknown) => this.loadError.set(httpErrorMessage(error)),
    });
  }

  // El ranking se pide cada vez que se abre la pestaña, para ver los puntos al día.
  selectTab(tab: LeagueTab): void {
    this.activeTab.set(tab);
    if (tab !== 'ranking') {
      return;
    }

    this.ranking.set(null);
    this.rankingError.set(null);
    this.leagueService.getRanking(this.id()).subscribe({
      next: (entries) => this.ranking.set(entries),
      error: (error: unknown) => this.rankingError.set(httpErrorMessage(error)),
    });
  }

  savePrediction(match: MatchDto, request: UpsertPredictionRequest): void {
    this.saveError.set(null);
    this.savedMatchId.set(null);
    this.savingMatchId.set(match.id);
    this.predictionService.savePrediction(this.id(), match.id, request).subscribe({
      next: (saved) => {
        this.savingMatchId.set(null);
        this.savedMatchId.set(match.id);
        const predictions = new Map(this.myPredictions() ?? []);
        predictions.set(match.id, {
          id: saved.id,
          match,
          homeGoals: saved.homeGoals,
          awayGoals: saved.awayGoals,
          points: null,
        });
        this.myPredictions.set(predictions);
      },
      error: (error: unknown) => {
        this.savingMatchId.set(null);
        this.saveError.set({ matchId: match.id, message: httpErrorMessage(error) });
        // Si el partido empezó mientras la pantalla estaba abierta (409), se bloquea ya.
        this.currentTime.refresh();
      },
    });
  }

  // Los pronósticos de los demás se ven recién cuando el partido comenzó: antes ni se piden.
  showPredictions(match: MatchDto): void {
    // Se mira la hora en este instante, no la última que refrescó la pantalla.
    if (!hasStarted(match, this.clock.now())) {
      return;
    }
    this.currentTime.refresh();

    this.openPredictions.set(null);
    this.predictionsError.set(null);
    this.predictionService.getMatchPredictions(this.id(), match.id).subscribe({
      next: (entries) => this.openPredictions.set({ matchId: match.id, entries }),
      error: (error: unknown) =>
        this.predictionsError.set({ matchId: match.id, message: httpErrorMessage(error) }),
    });
  }

  protected formatGroupDate(date: string): string {
    const [year, month, day] = date.split('-').map(Number);
    return new Intl.DateTimeFormat('es', {
      weekday: 'long',
      day: 'numeric',
      month: 'long',
    }).format(new Date(year, month - 1, day));
  }
}

// Comparación de instantes (UTC): desde el instante exacto del inicio el partido cuenta como comenzado.
function hasStarted(match: MatchDto, now: Date): boolean {
  return now.getTime() >= Date.parse(match.kickoffUtc);
}

function kickoff(item: MatchItem): number {
  return Date.parse(item.match.kickoffUtc);
}

// Agrupa partidos ya ordenados por su fecha en la zona horaria del navegador, conservando el orden.
function groupByLocalDate(items: MatchItem[]): MatchDayGroup[] {
  const groups: MatchDayGroup[] = [];
  for (const item of items) {
    const date = localDate(item.match.kickoffUtc);
    const last = groups.at(-1);
    if (last?.date === date) {
      last.items.push(item);
    } else {
      groups.push({ date, items: [item] });
    }
  }
  return groups;
}

function localDate(utc: string): string {
  const date = new Date(utc);
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}
