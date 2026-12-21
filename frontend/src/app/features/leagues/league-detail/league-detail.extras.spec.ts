import type { Mock } from 'vitest';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { CLOCK } from '../../../core/clock/clock';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { PredictionService } from '../../predictions/prediction.service';
import { SpecialPredictionService } from '../../predictions/special-prediction.service';
import { RankingEntryDto } from '../../ranking/ranking.models';
import { LeagueDetailDto } from '../league.models';
import { LeagueService } from '../league.service';
import { LeagueDetailComponent } from './league-detail.component';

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

const playedMatch: MatchDto = {
  id: 1,
  homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
  awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
  kickoffUtc: '2026-06-11T19:00:00Z',
  stage: 'Grupo A',
  status: 'Finished',
  homeGoals: 1,
  awayGoals: 0,
};

const ranking: RankingEntryDto[] = [
  { position: 1, userId: 7, displayName: 'Ana', totalPoints: 5, exactHits: 1, outcomeHits: 0 },
];

// Comportamiento del detalle de liga que no cubre league-detail.component.spec.ts.
describe('LeagueDetailComponent extras', () => {
  let fixture: ComponentFixture<LeagueDetailComponent>;
  let component: LeagueDetailComponent;
  let getRanking: Mock;
  let getMatchPredictions: Mock;

  beforeEach(async () => {
    getRanking = vi.fn(() => of(ranking));
    getMatchPredictions = vi.fn(() => of([]));
    await TestBed.configureTestingModule({
      imports: [LeagueDetailComponent],
      providers: [
        provideRouter([]),
        // Sección "Campeón y goleador": tiene su propio spec; aquí solo se evita que llame al API.
        { provide: SpecialPredictionService, useValue: { getMine: () => of(null) } },
        { provide: CLOCK, useValue: { now: () => new Date(NOW_UTC) } },
        { provide: AuthService, useValue: { currentUser: signal(null).asReadonly() } },
        { provide: LeagueService, useValue: { getLeague: () => of(league), getRanking } },
        { provide: TournamentService, useValue: { getMatches: () => of([playedMatch]) } },
        {
          provide: PredictionService,
          useValue: {
            getMyPredictions: () => of([]),
            savePrediction: vi.fn(),
            getMatchPredictions,
          },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(LeagueDetailComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('id', '3');
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  it('render_Loaded_ShowsInviteCodeAndMembersCount', () => {
    expect(text()).toContain('QWER5678');
    expect(text()).toContain('2 miembros');
  });

  // Los puntos cambian al cargarse resultados: el ranking se vuelve a pedir al abrir la pestaña.
  it('selectTab_RankingOpenedTwice_ReloadsRanking', () => {
    component.selectTab('ranking');
    component.selectTab('matches');
    component.selectTab('ranking');

    expect(getRanking).toHaveBeenCalledTimes(2);
  });

  it('selectTab_Matches_DoesNotLoadRanking', () => {
    component.selectTab('matches');

    expect(getRanking).not.toHaveBeenCalled();
  });

  it('showPredictions_NobodyPredicted_ShowsEmptyMessage', async () => {
    component.showPredictions(playedMatch);
    await render();

    expect(text()).toContain('Nadie pronosticó este partido.');
  });
});
