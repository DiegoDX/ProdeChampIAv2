import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { Observable, Subject, of } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { CLOCK } from '../../../core/clock/clock';
import { CurrentTime } from '../../../core/clock/current-time';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { MatchPredictionComponent } from '../../predictions/match-prediction/match-prediction.component';
import { MyPredictionDto, PredictionDto } from '../../predictions/prediction.models';
import { PredictionService } from '../../predictions/prediction.service';
import { SpecialPredictionService } from '../../predictions/special-prediction.service';
import { LeagueDetailDto } from '../league.models';
import { LeagueService } from '../league.service';
import { LeagueDetailComponent } from './league-detail.component';

// En el entorno de pruebas (jsdom sobre Node) la zona horaria del "navegador" es la del proceso.
declare const process: { env: Record<string, string | undefined> };

const KICKOFF_MS = Date.parse('2026-06-12T18:00:00Z'); // 12/06 15:00 en Buenos Aires

const league: LeagueDetailDto = {
  id: 3,
  name: 'Los del barrio',
  inviteCode: 'QWER5678',
  tournamentId: 2,
  ownerUserId: 7,
  members: [{ userId: 7, displayName: 'Ana', joinedAtUtc: '2026-06-01T12:00:00Z' }],
};

const match: MatchDto = {
  id: 4,
  homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
  awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
  kickoffUtc: '2026-06-12T18:00:00Z',
  stage: 'Grupo A',
  status: 'Scheduled',
  homeGoals: null,
  awayGoals: null,
};

// Comportamiento del detalle que no cubren los otros specs: el paso del tiempo con la pantalla
// abierta, el estado del guardado, el encabezado de cada fecha y el error de mis pronósticos.
describe('LeagueDetailComponent while the screen stays open', () => {
  let fixture: ComponentFixture<LeagueDetailComponent>;
  let component: LeagueDetailComponent;
  let now: Date;
  let saved$: Subject<PredictionDto>;
  let myPredictions: () => Observable<MyPredictionDto[]>;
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

  beforeEach(() => {
    now = new Date(KICKOFF_MS - 5 * 60 * 1000);
    saved$ = new Subject<PredictionDto>();
    myPredictions = () => of([]);
  });

  async function create(): Promise<void> {
    await TestBed.configureTestingModule({
      imports: [LeagueDetailComponent],
      providers: [
        provideRouter([]),
        // Sección "Campeón y goleador": tiene su propio spec; aquí solo se evita que llame al API.
        { provide: SpecialPredictionService, useValue: { getMine: () => of(null) } },
        { provide: CLOCK, useValue: { now: () => now } },
        { provide: AuthService, useValue: { currentUser: signal(null).asReadonly() } },
        {
          provide: LeagueService,
          useValue: { getLeague: () => of(league), getRanking: () => of([]) },
        },
        { provide: TournamentService, useValue: { getMatches: () => of([match]) } },
        {
          provide: PredictionService,
          useValue: {
            getMyPredictions: () => myPredictions(),
            savePrediction: () => saved$.asObservable(),
            getMatchPredictions: vi.fn(() => of([])),
          },
        },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(LeagueDetailComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('id', '3');
    await render();
  }

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function card(): MatchPredictionComponent {
    return fixture.debugElement.query(By.directive(MatchPredictionComponent))
      .componentInstance as MatchPredictionComponent;
  }

  it('groups_KickoffArrivesWhileOpen_MovesMatchToPlayedAfterRefresh', async () => {
    await create();
    expect(component.upcomingGroups().flatMap((g) => g.items.map((i) => i.match.id))).toEqual([4]);

    now = new Date(KICKOFF_MS);
    TestBed.inject(CurrentTime).refresh();
    await render();

    expect(component.upcomingGroups()).toEqual([]);
    expect(component.playedGroups().flatMap((g) => g.items.map((i) => i.match.id))).toEqual([4]);
  });

  it('savePrediction_Pending_MarksCardAsSavingThenSaved', async () => {
    await create();

    component.savePrediction(match, { homeGoals: 1, awayGoals: 0 });
    await render();
    expect(card().saving()).toBe(true);
    expect(card().saved()).toBe(false);

    saved$.next({ id: 9, leagueId: 3, matchId: 4, homeGoals: 1, awayGoals: 0 });
    saved$.complete();
    await render();
    expect(card().saving()).toBe(false);
    expect(card().saved()).toBe(true);
  });

  it('savePrediction_Fails_StopsSavingAndDoesNotMarkSaved', async () => {
    await create();

    component.savePrediction(match, { homeGoals: 1, awayGoals: 0 });
    saved$.error(new HttpErrorResponse({ status: 0 }));
    await render();

    expect(card().saving()).toBe(false);
    expect(card().saved()).toBe(false);
  });

  // Si el backend rechaza porque el partido ya empezó, la pantalla se bloquea sin recargar.
  it('savePrediction_RejectedAfterKickoff_RefreshesTimeAndLocksMatch', async () => {
    await create();
    now = new Date(KICKOFF_MS);

    component.savePrediction(match, { homeGoals: 1, awayGoals: 0 });
    saved$.error(
      new HttpErrorResponse({
        status: 409,
        error: { title: 'El partido ya comenzó; no se pueden cargar ni modificar pronósticos' },
      }),
    );
    await render();

    expect(component.playedGroups().flatMap((g) => g.items.map((i) => i.match.id))).toEqual([4]);
  });

  it('render_DayHeader_ShowsLocalDateInSpanish', async () => {
    await create();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('viernes, 12 de junio');
  });

  it('render_MyPredictionsFail_ShowsErrorMessageInSpanish', async () => {
    myPredictions = () =>
      new Observable<MyPredictionDto[]>((s) => s.error(new HttpErrorResponse({ status: 0 })));

    await create();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('No se pudo completar la solicitud. Intenta de nuevo.');
    expect(text).not.toContain('Cargando la liga…');
  });
});
