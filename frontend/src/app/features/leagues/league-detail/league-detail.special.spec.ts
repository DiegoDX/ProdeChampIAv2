import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { Observable, ReplaySubject, of } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { CLOCK } from '../../../core/clock/clock';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { PredictionService } from '../../predictions/prediction.service';
import { SpecialPredictionComponent } from '../../predictions/special-prediction/special-prediction.component';
import { SpecialPredictionService } from '../../predictions/special-prediction.service';
import { LeagueDetailDto } from '../league.models';
import { LeagueService } from '../league.service';
import { LeagueDetailComponent } from './league-detail.component';

const league: LeagueDetailDto = {
  id: 3,
  name: 'Los del barrio',
  inviteCode: 'QWER5678',
  tournamentId: 2,
  ownerUserId: 7,
  members: [{ userId: 7, displayName: 'Ana', joinedAtUtc: '2026-06-01T12:00:00Z' }],
};

// El API no garantiza el orden de los partidos.
const matches: MatchDto[] = [
  {
    id: 2,
    homeTeam: { id: 3, name: 'España', code: 'ESP' },
    awayTeam: { id: 4, name: 'Francia', code: 'FRA' },
    kickoffUtc: '2026-07-04T22:00:00Z',
    stage: 'Knockout',
    status: 'Scheduled',
    homeGoals: null,
    awayGoals: null,
  },
  {
    id: 1,
    homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
    awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
    kickoffUtc: '2026-06-11T19:00:00Z',
    stage: 'Group',
    status: 'Scheduled',
    homeGoals: null,
    awayGoals: null,
  },
];

// La sección "Campeón y goleador" dentro del detalle de liga: se muestra en la vista inicial del detalle,
// con el id de la liga y los partidos de su torneo, y no antes de que el detalle termine de cargar.
describe('LeagueDetailComponent special prediction section', () => {
  let fixture: ComponentFixture<LeagueDetailComponent>;
  let league$: ReplaySubject<LeagueDetailDto>;
  let matches$: ReplaySubject<MatchDto[]>;
  let getMyPredictions: () => Observable<never[]>;

  beforeEach(async () => {
    league$ = new ReplaySubject<LeagueDetailDto>(1);
    matches$ = new ReplaySubject<MatchDto[]>(1);
    getMyPredictions = () => of([]);
    await TestBed.configureTestingModule({
      imports: [LeagueDetailComponent],
      providers: [
        provideRouter([]),
        { provide: CLOCK, useValue: { now: () => new Date('2026-06-01T12:00:00Z') } },
        { provide: AuthService, useValue: { currentUser: signal(null).asReadonly() } },
        {
          provide: LeagueService,
          useValue: { getLeague: () => league$.asObservable(), getRanking: () => of([]) },
        },
        { provide: TournamentService, useValue: { getMatches: () => matches$.asObservable() } },
        {
          provide: PredictionService,
          useValue: {
            getMyPredictions: () => getMyPredictions(),
            savePrediction: () => of(),
            getMatchPredictions: () => of([]),
          },
        },
        {
          provide: SpecialPredictionService,
          useValue: { getMine: () => of(null), save: () => of() },
        },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(LeagueDetailComponent);
    fixture.componentRef.setInput('id', '3');
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  async function loadAll(): Promise<void> {
    league$.next(league);
    league$.complete();
    matches$.next(matches);
    matches$.complete();
    await render();
  }

  function section(): SpecialPredictionComponent | undefined {
    return fixture.debugElement.query(By.directive(SpecialPredictionComponent))?.componentInstance as
      | SpecialPredictionComponent
      | undefined;
  }

  it('render_Loaded_ShowsChampionAndTopScorerSectionWithLeagueIdAndTournamentMatches', async () => {
    await loadAll();

    expect(section()).toBeDefined();
    expect(section()?.leagueId()).toBe(3);
    expect(section()?.matches()).toEqual(matches);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Campeón y goleador');
  });

  it('render_StillLoading_DoesNotShowTheSection', async () => {
    await render();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Cargando la liga…');
    expect(section()).toBeUndefined();
  });

  it('render_LoadFails_DoesNotShowTheSection', async () => {
    getMyPredictions = () =>
      new Observable<never[]>((s) => s.error(new HttpErrorResponse({ status: 0 })));
    await loadAll();

    expect(section()).toBeUndefined();
  });
});
