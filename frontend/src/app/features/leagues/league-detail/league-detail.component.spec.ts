import type { Mock } from 'vitest';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { ReplaySubject, of } from 'rxjs';
import { UserDto } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import { CLOCK } from '../../../core/clock/clock';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { MatchPredictionComponent } from '../../predictions/match-prediction/match-prediction.component';
import {
  MatchPredictionDto,
  MyPredictionDto,
  PredictionDto,
} from '../../predictions/prediction.models';
import { PredictionService } from '../../predictions/prediction.service';
import { SpecialPredictionService } from '../../predictions/special-prediction.service';
import { RankingTableComponent } from '../../ranking/ranking-table/ranking-table.component';
import { RankingEntryDto } from '../../ranking/ranking.models';
import { LeagueDetailDto } from '../league.models';
import { LeagueService } from '../league.service';
import { MatchDayGroup, LeagueDetailComponent } from './league-detail.component';

// En el entorno de pruebas (jsdom sobre Node) la zona horaria del "navegador" es la del proceso.
// Se usa Buenos Aires (UTC-3) para que la fecha local difiera de la fecha UTC.
declare const process: { env: Record<string, string | undefined> };

const user: UserDto = { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false };

// Hora fija del reloj falso: 12/06 09:00 en Buenos Aires.
const NOW_UTC = '2026-06-12T12:00:00Z';

const league: LeagueDetailDto = {
  id: 3,
  name: 'Los del barrio',
  inviteCode: 'QWER5678',
  tournamentId: 2,
  ownerUserId: 7,
  members: [
    { userId: 7, displayName: 'Ana', joinedAtUtc: '2026-06-01T12:00:00Z' },
    { userId: 8, displayName: 'Beto', joinedAtUtc: '2026-06-02T12:00:00Z' },
  ],
};

function makeMatch(
  id: number,
  kickoffUtc: string,
  result: { homeGoals: number; awayGoals: number } | null = null,
): MatchDto {
  return {
    id,
    homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
    awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
    kickoffUtc,
    stage: 'Grupo A',
    status: result ? 'Finished' : 'Scheduled',
    homeGoals: result?.homeGoals ?? null,
    awayGoals: result?.awayGoals ?? null,
  };
}

// Fechas locales (Buenos Aires) entre paréntesis.
const m1 = makeMatch(1, '2026-06-11T23:00:00Z', { homeGoals: 2, awayGoals: 1 }); // 11/06 20:00
const m2 = makeMatch(2, '2026-06-12T01:00:00Z', { homeGoals: 0, awayGoals: 0 }); // 11/06 22:00
const m3 = makeMatch(3, NOW_UTC); // 12/06 09:00, comienza justo ahora
const m4 = makeMatch(4, '2026-06-12T18:00:00Z'); // 12/06 15:00
const m5 = makeMatch(5, '2026-06-13T02:30:00Z'); // 12/06 23:30
const m6 = makeMatch(6, '2026-06-14T19:00:00Z'); // 14/06 16:00
// El API no garantiza el orden.
const matches: MatchDto[] = [m6, m3, m1, m5, m4, m2];

const myPredictions: MyPredictionDto[] = [
  { id: 50, match: m1, homeGoals: 2, awayGoals: 1, points: 5 },
  { id: 51, match: m4, homeGoals: 1, awayGoals: 0, points: null },
];

const ranking: RankingEntryDto[] = [
  { position: 1, userId: 8, displayName: 'Beto', totalPoints: 8, exactHits: 1, outcomeHits: 1 },
  { position: 2, userId: 7, displayName: 'Ana', totalPoints: 5, exactHits: 1, outcomeHits: 0 },
];

const othersPredictions: MatchPredictionDto[] = [
  { userId: 7, displayName: 'Ana', homeGoals: 2, awayGoals: 1, points: 5 },
  { userId: 8, displayName: 'Beto', homeGoals: 0, awayGoals: 3, points: 0 },
];

describe('LeagueDetailComponent', () => {
  let fixture: ComponentFixture<LeagueDetailComponent>;
  let component: LeagueDetailComponent;
  let league$: ReplaySubject<LeagueDetailDto>;
  let matches$: ReplaySubject<MatchDto[]>;
  let myPredictions$: ReplaySubject<MyPredictionDto[]>;
  let ranking$: ReplaySubject<RankingEntryDto[]>;
  let saved$: ReplaySubject<PredictionDto>;
  let others$: ReplaySubject<MatchPredictionDto[]>;
  let getLeague: Mock;
  let getRanking: Mock;
  let getMatches: Mock;
  let getMyPredictions: Mock;
  let savePrediction: Mock;
  let getMatchPredictions: Mock;
  let originalTimeZone: string | undefined;

  beforeAll(() => {
    originalTimeZone = process.env['TZ'];
    process.env['TZ'] = 'America/Argentina/Buenos_Aires';
  });

  afterAll(() => {
    if (originalTimeZone === undefined) {
      delete process.env['TZ'];
    } else {
      process.env['TZ'] = originalTimeZone;
    }
  });

  beforeEach(async () => {
    league$ = new ReplaySubject<LeagueDetailDto>(1);
    matches$ = new ReplaySubject<MatchDto[]>(1);
    myPredictions$ = new ReplaySubject<MyPredictionDto[]>(1);
    ranking$ = new ReplaySubject<RankingEntryDto[]>(1);
    saved$ = new ReplaySubject<PredictionDto>(1);
    others$ = new ReplaySubject<MatchPredictionDto[]>(1);
    getLeague = vi.fn(() => league$.asObservable());
    getRanking = vi.fn(() => ranking$.asObservable());
    getMatches = vi.fn(() => matches$.asObservable());
    getMyPredictions = vi.fn(() => myPredictions$.asObservable());
    savePrediction = vi.fn(() => saved$.asObservable());
    getMatchPredictions = vi.fn(() => others$.asObservable());

    await TestBed.configureTestingModule({
      imports: [LeagueDetailComponent],
      providers: [
        provideRouter([]),
        // Sección "Campeón y goleador": tiene su propio spec; aquí solo se evita que llame al API.
        { provide: SpecialPredictionService, useValue: { getMine: () => of(null) } },
        { provide: CLOCK, useValue: { now: () => new Date(NOW_UTC) } },
        { provide: AuthService, useValue: { currentUser: signal(user).asReadonly() } },
        { provide: LeagueService, useValue: { getLeague, getRanking } },
        { provide: TournamentService, useValue: { getMatches } },
        {
          provide: PredictionService,
          useValue: { getMyPredictions, savePrediction, getMatchPredictions },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(LeagueDetailComponent);
    component = fixture.componentInstance;
    // El router entrega el parámetro :id como texto.
    fixture.componentRef.setInput('id', '3');
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(): string {
    return element().textContent ?? '';
  }

  function buttonWithText(label: string): HTMLButtonElement | undefined {
    return Array.from(element().querySelectorAll('button')).find(
      (b) => (b.textContent ?? '').trim() === label,
    );
  }

  function matchCards(): MatchPredictionComponent[] {
    return fixture.debugElement
      .queryAll(By.directive(MatchPredictionComponent))
      .map((d) => d.componentInstance as MatchPredictionComponent);
  }

  function matchCard(matchId: number): MatchPredictionComponent | undefined {
    return matchCards().find((c) => c.match().id === matchId);
  }

  function rankingTable(): RankingTableComponent | undefined {
    return fixture.debugElement.query(By.directive(RankingTableComponent))?.componentInstance as
      RankingTableComponent | undefined;
  }

  function summary(groups: MatchDayGroup[]): { date: string; ids: number[] }[] {
    return groups.map((g) => ({ date: g.date, ids: g.items.map((i) => i.match.id) }));
  }

  async function loadAll(matchList: MatchDto[] = matches): Promise<void> {
    league$.next(league);
    league$.complete();
    myPredictions$.next(myPredictions);
    myPredictions$.complete();
    matches$.next(matchList);
    matches$.complete();
    await render();
  }

  describe('loading', () => {
    it('init_WithRouteId_LoadsLeaguePredictionsAndTournamentMatches', async () => {
      await loadAll();

      expect(getLeague).toHaveBeenCalledWith(3);
      expect(getMyPredictions).toHaveBeenCalledWith(3);
      // Los partidos son los del torneo de la liga.
      expect(getMatches).toHaveBeenCalledWith(2);
    });

    it('render_WhileLoading_ShowsLoadingMessage', () => {
      expect(text()).toContain('Cargando la liga…');
    });

    it('render_Loaded_ShowsLeagueNameAndHidesLoading', async () => {
      await loadAll();

      expect(text()).toContain('Los del barrio');
      expect(text()).not.toContain('Cargando la liga…');
    });

    it('render_LeagueNotFound_ShowsServerMessage', async () => {
      league$.error(new HttpErrorResponse({ status: 404, error: { title: 'La liga no existe.' } }));
      await render();

      expect(text()).toContain('La liga no existe.');
      expect(text()).not.toContain('Cargando la liga…');
    });

    it('render_MatchesFail_ShowsErrorMessageInSpanish', async () => {
      league$.next(league);
      league$.complete();
      myPredictions$.next(myPredictions);
      myPredictions$.complete();
      matches$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(text()).toContain('No se pudo completar la solicitud. Intenta de nuevo.');
      expect(text()).not.toContain('Cargando la liga…');
    });
  });

  describe('tabs', () => {
    beforeEach(async () => {
      await loadAll();
    });

    it('render_Initially_ShowsMatchesTabWithoutRanking', () => {
      expect(component.activeTab()).toBe('matches');
      expect(matchCards()).toHaveLength(6);
      expect(rankingTable()).toBeUndefined();
    });

    it('rankingTab_Clicked_ShowsRankingWithCurrentUserAndHidesMatches', async () => {
      const tab = buttonWithText('Ranking');
      expect(tab).toBeDefined();
      tab!.click();
      ranking$.next(ranking);
      ranking$.complete();
      await render();

      expect(component.activeTab()).toBe('ranking');
      expect(getRanking).toHaveBeenCalledWith(3);
      expect(rankingTable()?.entries()).toEqual(ranking);
      expect(rankingTable()?.currentUserId()).toBe(7);
      expect(matchCards()).toHaveLength(0);
    });

    it('matchesTab_ClickedAfterRanking_ShowsMatchesAgain', async () => {
      ranking$.next(ranking);
      ranking$.complete();
      component.selectTab('ranking');
      await render();

      const tab = buttonWithText('Partidos');
      expect(tab).toBeDefined();
      tab!.click();
      await render();

      expect(component.activeTab()).toBe('matches');
      expect(matchCards()).toHaveLength(6);
      expect(rankingTable()).toBeUndefined();
    });

    it('rankingTab_WhileLoading_ShowsLoadingMessage', async () => {
      component.selectTab('ranking');
      await render();

      expect(text()).toContain('Cargando el ranking…');
      expect(rankingTable()).toBeUndefined();
    });

    it('rankingTab_LoadFails_ShowsErrorMessageInSpanish', async () => {
      component.selectTab('ranking');
      ranking$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(text()).toContain('No se pudo completar la solicitud. Intenta de nuevo.');
      expect(text()).not.toContain('Cargando el ranking…');
    });
  });

  describe('grouping by local date', () => {
    // Un partido que comienza en este instante ya está jugándose: va con los jugados.
    it('upcomingGroups_Loaded_HasNotStartedMatchesByLocalDateAscending', async () => {
      await loadAll();

      // El partido 5 es el 13/06 en UTC pero el 12/06 en la hora del navegador.
      expect(summary(component.upcomingGroups())).toEqual([
        { date: '2026-06-12', ids: [4, 5] },
        { date: '2026-06-14', ids: [6] },
      ]);
    });

    it('playedGroups_Loaded_HasStartedMatchesByLocalDateMostRecentFirst', async () => {
      await loadAll();

      // El partido 2 es el 12/06 en UTC pero el 11/06 en la hora del navegador.
      expect(summary(component.playedGroups())).toEqual([
        { date: '2026-06-12', ids: [3] },
        { date: '2026-06-11', ids: [2, 1] },
      ]);
    });

    it('groups_Loaded_AttachOwnPredictionToEachMatch', async () => {
      await loadAll();

      const items = [...component.upcomingGroups(), ...component.playedGroups()].flatMap(
        (g) => g.items,
      );
      const predictionIds = Object.fromEntries(
        items.map((i) => [i.match.id, i.prediction?.id ?? null]),
      );
      expect(predictionIds).toEqual({ 1: 50, 2: null, 3: null, 4: 51, 5: null, 6: null });
    });

    it('render_Loaded_PassesMatchAndPredictionToEachCard', async () => {
      await loadAll();

      expect(matchCard(4)?.prediction()?.id).toBe(51);
      expect(matchCard(6)?.prediction()).toBeNull();
    });

    it('render_NoMatches_ShowsEmptyMessages', async () => {
      await loadAll([]);

      expect(component.upcomingGroups()).toEqual([]);
      expect(component.playedGroups()).toEqual([]);
      expect(text()).toContain('No hay partidos próximos.');
      expect(text()).toContain('Todavía no se jugó ningún partido.');
    });

    it('render_OnlyUpcoming_ShowsEmptyPlayedMessage', async () => {
      await loadAll([m4, m6]);

      expect(text()).not.toContain('No hay partidos próximos.');
      expect(text()).toContain('Todavía no se jugó ningún partido.');
    });
  });

  describe('save prediction', () => {
    beforeEach(async () => {
      await loadAll();
    });

    it('savePrediction_UpcomingMatch_SavesThroughService', () => {
      component.savePrediction(m4, { homeGoals: 2, awayGoals: 2 });

      expect(savePrediction).toHaveBeenCalledWith(3, 4, { homeGoals: 2, awayGoals: 2 });
    });

    it('cardSave_Emitted_SavesThroughService', () => {
      expect(matchCard(6)).toBeDefined();
      matchCard(6)!.save.emit({ homeGoals: 1, awayGoals: 3 });

      expect(savePrediction).toHaveBeenCalledWith(3, 6, { homeGoals: 1, awayGoals: 3 });
    });

    it('savePrediction_Succeeds_UpdatesMatchPrediction', async () => {
      component.savePrediction(m6, { homeGoals: 1, awayGoals: 3 });
      saved$.next({ id: 60, leagueId: 3, matchId: 6, homeGoals: 1, awayGoals: 3 });
      saved$.complete();
      await render();

      const prediction = matchCard(6)?.prediction();
      expect(prediction?.homeGoals).toBe(1);
      expect(prediction?.awayGoals).toBe(3);
    });

    it('savePrediction_ServerRejects_ShowsServerMessage', async () => {
      component.savePrediction(m4, { homeGoals: 2, awayGoals: 2 });
      saved$.error(
        new HttpErrorResponse({
          status: 409,
          error: { title: 'El partido ya comenzó; no se pueden cargar ni modificar pronósticos' },
        }),
      );
      await render();

      expect(text()).toContain(
        'El partido ya comenzó; no se pueden cargar ni modificar pronósticos',
      );
      expect(matchCard(4)?.prediction()?.homeGoals).toBe(1);
    });
  });

  describe('others predictions', () => {
    beforeEach(async () => {
      await loadAll();
    });

    it('showPredictions_StartedMatch_LoadsAndShowsMembersPredictions', async () => {
      component.showPredictions(m1);
      others$.next(othersPredictions);
      others$.complete();
      await render();

      expect(getMatchPredictions).toHaveBeenCalledWith(3, 1);
      expect(component.openPredictions()).toEqual({ matchId: 1, entries: othersPredictions });
      expect(text()).toContain('Beto');
      expect(text()).toContain('0 - 3');
    });

    it('showPredictions_AtExactKickoff_Loads', () => {
      component.showPredictions(m3);

      expect(getMatchPredictions).toHaveBeenCalledWith(3, 3);
    });

    // Antes del inicio los pronósticos de los demás están ocultos: ni se piden al API.
    it('showPredictions_NotStartedMatch_DoesNotLoad', () => {
      component.showPredictions(m4);

      expect(getMatchPredictions).not.toHaveBeenCalled();
      expect(component.openPredictions()).toBeNull();
    });

    it('cardViewPredictions_Emitted_LoadsMembersPredictions', () => {
      expect(matchCard(2)).toBeDefined();
      matchCard(2)!.viewPredictions.emit();

      expect(getMatchPredictions).toHaveBeenCalledWith(3, 2);
    });

    it('showPredictions_ServerRejects_ShowsServerMessage', async () => {
      component.showPredictions(m1);
      others$.error(
        new HttpErrorResponse({
          status: 403,
          error: {
            title:
              'Los pronósticos de los demás miembros se pueden ver recién cuando comienza el partido.',
          },
        }),
      );
      await render();

      expect(text()).toContain(
        'Los pronósticos de los demás miembros se pueden ver recién cuando comienza el partido.',
      );
    });
  });
});
