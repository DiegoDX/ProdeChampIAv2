import type { Mock } from 'vitest';
import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { EnvironmentProviders, Provider } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { CLOCK } from '../../../core/clock/clock';
import { CurrentTime } from '../../../core/clock/current-time';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { MatchResultService } from '../match-result.service';
import { MatchResultsComponent } from './match-results.component';

const GENERIC_ERROR = 'No se pudo completar la solicitud. Intenta de nuevo.';
const API_ERROR = 'El partido no existe.';
const LOADING = /cargando/i;
const EMPTY = /no hay|ningún|no tiene partidos/i;
const WITHOUT_RESULT = /sin resultado/i;
const SAVED = /guardad[oa]/i;
const REQUIRED = /obligatori/i;
const INVALID = /enter[oa]|negativ|decimal/i;

const KICKOFF_MS = Date.parse('2026-06-11T19:00:00Z');
const HOUR_MS = 60 * 60 * 1000;

// Comenzado y sin resultado.
const pending: MatchDto = {
  id: 10,
  homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
  awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
  kickoffUtc: '2026-06-11T19:00:00Z',
  stage: 'Grupo A',
  status: 'Scheduled',
  homeGoals: null,
  awayGoals: null,
};

// Comenzado antes que `pending` y con resultado cargado.
const finished: MatchDto = {
  id: 11,
  homeTeam: { id: 3, name: 'Uruguay', code: 'URU' },
  awayTeam: { id: 4, name: 'Chile', code: 'CHI' },
  kickoffUtc: '2026-06-11T16:00:00Z',
  stage: 'Grupo B',
  status: 'Finished',
  homeGoals: 2,
  awayGoals: 1,
};

// Comienza un día después.
const upcoming: MatchDto = {
  id: 12,
  homeTeam: { id: 5, name: 'Perú', code: 'PER' },
  awayTeam: { id: 6, name: 'Ecuador', code: 'ECU' },
  kickoffUtc: '2026-06-12T19:00:00Z',
  stage: 'Grupo C',
  status: 'Scheduled',
  homeGoals: null,
  awayGoals: null,
};

describe('MatchResultsComponent', () => {
  let fixture: ComponentFixture<MatchResultsComponent>;
  let now: Date;
  let matches$: Subject<MatchDto[]>;
  let getMatches: Mock;
  let setResult: Mock;
  // Una respuesta pendiente por cada llamada a setResult, en orden.
  let responses: Subject<MatchDto>[];

  beforeEach(() => {
    now = new Date(KICKOFF_MS + HOUR_MS);
    matches$ = new Subject<MatchDto[]>();
    getMatches = vi.fn(() => matches$.asObservable());
    responses = [];
    setResult = vi.fn(() => {
      const response = new Subject<MatchDto>();
      responses.push(response);
      return response.asObservable();
    });
  });

  async function create(
    dataProviders: (Provider | EnvironmentProviders)[] = [
      { provide: TournamentService, useValue: { getMatches } },
      { provide: MatchResultService, useValue: { setResult } },
    ],
  ): Promise<void> {
    await TestBed.configureTestingModule({
      imports: [MatchResultsComponent],
      providers: [
        provideRouter([]),
        { provide: CLOCK, useValue: { now: () => now } },
        ...dataProviders,
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(MatchResultsComponent);
    // El router entrega el :id como texto.
    fixture.componentRef.setInput('id', '7');
    await render();
  }

  async function createWith(matches: MatchDto[]): Promise<void> {
    await create();
    matches$.next(matches);
    matches$.complete();
    await render();
  }

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  async function refreshTime(instantMs: number): Promise<void> {
    now = new Date(instantMs);
    TestBed.inject(CurrentTime).refresh();
    await render();
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(): string {
    return element().textContent ?? '';
  }

  // Bloque de un partido: el mayor contenedor de su formulario que no abarca el de otro partido.
  // Requiere al menos dos partidos en pantalla para no abarcar la página entera.
  function card(match: MatchDto): HTMLElement {
    const forms = Array.from(element().querySelectorAll('form'));
    expect(forms.length, 'formularios en pantalla').toBeGreaterThan(1);
    const cards = forms.map((form) => {
      let container: HTMLElement = form;
      while (container.parentElement!.querySelectorAll('form').length === 1) {
        container = container.parentElement!;
      }
      return container;
    });
    const found = cards.find(
      (c) =>
        c.textContent!.includes(match.homeTeam.name) &&
        c.textContent!.includes(match.awayTeam.name),
    );
    expect(found, `bloque de ${match.homeTeam.name}`).toBeDefined();
    return found!;
  }

  function goalsInput(match: MatchDto, name: 'homeGoals' | 'awayGoals'): HTMLInputElement {
    const input = card(match).querySelector<HTMLInputElement>(`input[name="${name}"]`);
    expect(input, name).not.toBeNull();
    return input!;
  }

  function goals(match: MatchDto): [string, string] {
    return [goalsInput(match, 'homeGoals').value, goalsInput(match, 'awayGoals').value];
  }

  function saveButton(match: MatchDto): HTMLButtonElement {
    const button = card(match).querySelector<HTMLButtonElement>('button[type="submit"]');
    expect(button, 'botón de guardar').not.toBeNull();
    return button!;
  }

  function roleText(match: MatchDto, role: 'alert' | 'status'): string {
    return Array.from(card(match).querySelectorAll(`[role="${role}"]`))
      .map((e) => (e.textContent ?? '').trim())
      .join(' ')
      .trim();
  }

  function type(match: MatchDto, homeGoals: string, awayGoals: string): Promise<void> {
    setValue(goalsInput(match, 'homeGoals'), homeGoals);
    setValue(goalsInput(match, 'awayGoals'), awayGoals);
    return render();
  }

  function setValue(input: HTMLInputElement, value: string): void {
    input.value = value;
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }

  async function save(match: MatchDto): Promise<void> {
    saveButton(match).click();
    await render();
  }

  async function respond(index: number, match: MatchDto): Promise<void> {
    responses[index].next(match);
    responses[index].complete();
    await render();
  }

  async function reject(index: number, error: HttpErrorResponse): Promise<void> {
    responses[index].error(error);
    await render();
  }

  function apiError(): HttpErrorResponse {
    return new HttpErrorResponse({ status: 404, error: { title: API_ERROR } });
  }

  describe('loading the matches', () => {
    it('render_WhileLoading_ShowsOnlyLoadingMessage', async () => {
      await create();

      expect(getMatches).toHaveBeenCalledWith(7);
      expect(text()).toMatch(LOADING);
      expect(text()).not.toMatch(EMPTY);
      expect(element().querySelector('[role="alert"]')).toBeNull();
    });

    // Un error no debe confundirse con una lista vacía.
    it('render_ServerUnreachable_ShowsGenericErrorInSpanish', async () => {
      await create();
      matches$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(element().querySelector('[role="alert"]')?.textContent?.trim()).toBe(GENERIC_ERROR);
      expect(text()).not.toMatch(LOADING);
      expect(text()).not.toMatch(EMPTY);
    });

    it('render_ServerRejects_ShowsServerMessage', async () => {
      await create();
      matches$.error(
        new HttpErrorResponse({ status: 404, error: { title: 'El torneo no existe.' } }),
      );
      await render();

      expect(element().querySelector('[role="alert"]')?.textContent?.trim()).toBe(
        'El torneo no existe.',
      );
      expect(text()).not.toMatch(LOADING);
    });

    // Un torneo que todavía no empezó tiene partidos, pero ninguno para cargar.
    it.each([
      { scenario: 'no matches', matches: [] },
      { scenario: 'only upcoming matches', matches: [upcoming] },
    ])('render_NothingToLoad_ShowsEmptyMessage ($scenario)', async ({ matches }) => {
      await createWith(matches);

      expect(text()).toMatch(EMPTY);
      expect(text()).not.toMatch(LOADING);
      expect(element().querySelector('form')).toBeNull();
      expect(element().querySelector('[role="alert"]')).toBeNull();
    });

    it('render_WithMatches_ShowsNeitherLoadingNorEmptyMessage', async () => {
      await createWith([pending, finished]);

      expect(card(pending)).toBeDefined();
      expect(text()).not.toMatch(LOADING);
      expect(text()).not.toMatch(EMPTY);
    });

    it('render_WithMatches_ExplainsExtraTimeCountsAndPenaltiesDoNot', async () => {
      await createWith([pending, finished]);

      expect(text()).toMatch(/prórroga/i);
      expect(text()).toMatch(/penales/i);
    });
  });

  describe('started matches', () => {
    // `finished` ya comenzó: comprueba que la lista se muestra y que solo falta el otro partido.
    it('render_OneMillisecondBeforeKickoff_HidesMatch', async () => {
      now = new Date(KICKOFF_MS - 1);

      await createWith([pending, finished]);

      expect(text()).toContain('Uruguay');
      expect(text()).not.toContain('Argentina');
      expect(element().querySelectorAll('form').length).toBe(1);
    });

    it('render_AtExactKickoff_ShowsMatchWithFormToLoadResult', async () => {
      now = new Date(KICKOFF_MS);

      await createWith([pending, finished, upcoming]);

      expect(goals(pending)).toEqual(['', '']);
      expect(saveButton(pending).textContent).toContain('Guardar');
      expect(text()).not.toContain('Perú');
    });

    it('render_KickoffArrivesWhileOpen_ShowsMatchAfterTimeRefresh', async () => {
      now = new Date(KICKOFF_MS - 1);
      await createWith([pending, finished]);
      expect(text()).toContain('Uruguay');
      expect(text()).not.toContain('Argentina');

      await refreshTime(KICKOFF_MS);

      expect(goals(pending)).toEqual(['', '']);
    });

    it('render_AnotherMatchStartsWhileTyping_KeepsUnsavedGoals', async () => {
      await createWith([pending, finished, upcoming]);
      await type(pending, '3', '2');

      await refreshTime(Date.parse(upcoming.kickoffUtc));

      expect(goals(upcoming)).toEqual(['', '']);
      expect(goals(pending)).toEqual(['3', '2']);
    });

    it('render_StartedMatches_DistinguishesThoseWithoutResult', async () => {
      await createWith([pending, finished]);

      expect(card(pending).textContent).toMatch(WITHOUT_RESULT);
      expect(card(finished).textContent).not.toMatch(WITHOUT_RESULT);
    });

    // 0 a 0 es un resultado cargado, no la falta de uno.
    it('render_ZeroZeroResult_IsShownAsLoaded', async () => {
      const goalless: MatchDto = { ...finished, homeGoals: 0, awayGoals: 0 };

      await createWith([pending, goalless]);

      expect(goals(goalless)).toEqual(['0', '0']);
      expect(card(goalless).textContent).not.toMatch(WITHOUT_RESULT);
    });
  });

  describe('goals validation', () => {
    it.each([
      { home: '', away: '1', message: REQUIRED },
      { home: '1', away: '', message: REQUIRED },
      { home: '', away: '', message: REQUIRED },
      { home: '-1', away: '0', message: INVALID },
      { home: '0', away: '-1', message: INVALID },
      { home: '1.5', away: '0', message: INVALID },
      { home: '0', away: '1.5', message: INVALID },
    ])(
      'save_InvalidGoals_DoesNotSendAndExplainsWhy ("$home" - "$away")',
      async ({ home, away, message }) => {
        await createWith([pending, finished]);
        await type(pending, home, away);

        await save(pending);

        expect(setResult).not.toHaveBeenCalled();
        expect(card(pending).textContent).toMatch(message);
        expect(card(finished).textContent).not.toMatch(message);
      },
    );

    it('save_InvalidGoalsCorrected_SendsResult', async () => {
      await createWith([pending, finished]);
      await type(pending, '-1', '0');
      await save(pending);
      expect(setResult).not.toHaveBeenCalled();

      await type(pending, '1', '0');
      await save(pending);

      expect(setResult).toHaveBeenCalledTimes(1);
      expect(setResult).toHaveBeenCalledWith(10, { homeGoals: 1, awayGoals: 0 });
    });

    it.each([
      [0, 0],
      [0, 3],
      [3, 0],
    ])('save_ZeroGoals_SendsResult (%i - %i)', async (homeGoals, awayGoals) => {
      await createWith([pending, finished]);
      await type(pending, String(homeGoals), String(awayGoals));

      await save(pending);

      expect(setResult).toHaveBeenCalledTimes(1);
      expect(setResult).toHaveBeenCalledWith(10, { homeGoals, awayGoals });
    });
  });

  describe('saving', () => {
    it('render_MatchWithResult_PrefillsGoals', async () => {
      await createWith([pending, finished]);

      expect(goals(finished)).toEqual(['2', '1']);
    });

    // Al corregir un solo campo se envían los dos.
    it('save_OneGoalCorrected_SendsBothGoals', async () => {
      await createWith([pending, finished]);
      setValue(goalsInput(finished, 'awayGoals'), '2');
      await render();

      await save(finished);

      expect(setResult).toHaveBeenCalledTimes(1);
      expect(setResult).toHaveBeenCalledWith(11, { homeGoals: 2, awayGoals: 2 });
    });

    it('save_WhilePending_DisablesButtonAndShowsProgress', async () => {
      await createWith([pending, finished]);
      await type(pending, '3', '1');
      expect(saveButton(pending).disabled).toBe(false);

      await save(pending);

      expect(saveButton(pending).disabled).toBe(true);
      expect(saveButton(pending).textContent).toContain('Guardando…');
      expect(roleText(pending, 'status')).not.toMatch(SAVED);
    });

    // Un segundo envío del formulario que no pasa por el botón deshabilitado.
    it('save_SubmittedAgainWhilePending_SendsOnce', async () => {
      await createWith([pending, finished]);
      await type(pending, '3', '1');
      await save(pending);

      goalsInput(pending, 'homeGoals')
        .closest('form')!
        .dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
      await render();

      expect(setResult).toHaveBeenCalledTimes(1);
    });

    it('save_Succeeds_ConfirmsNextToMatchAndShowsItAsLoaded', async () => {
      await createWith([pending, finished]);
      await type(pending, '3', '1');
      await save(pending);

      await respond(0, { ...pending, status: 'Finished', homeGoals: 3, awayGoals: 1 });

      expect(roleText(pending, 'status')).toMatch(SAVED);
      expect(roleText(finished, 'status')).not.toMatch(SAVED);
      expect(card(pending).textContent).not.toMatch(WITHOUT_RESULT);
      expect(goals(pending)).toEqual(['3', '1']);
      expect(saveButton(pending).disabled).toBe(false);
      expect(saveButton(pending).textContent).toContain('Guardar');
    });

    it('save_Succeeds_KeepsUnsavedGoalsOfOtherMatches', async () => {
      await createWith([pending, finished]);
      await type(finished, '4', '4');
      await type(pending, '3', '1');
      await save(pending);

      await respond(0, { ...pending, status: 'Finished', homeGoals: 3, awayGoals: 1 });

      expect(roleText(pending, 'status')).toMatch(SAVED);
      expect(goals(finished)).toEqual(['4', '4']);
    });

    it('save_AfterSuccess_CanCorrectAgain', async () => {
      await createWith([pending, finished]);
      await type(pending, '3', '1');
      await save(pending);
      await respond(0, { ...pending, status: 'Finished', homeGoals: 3, awayGoals: 1 });

      await type(pending, '3', '0');
      await save(pending);

      expect(setResult).toHaveBeenCalledTimes(2);
      expect(setResult).toHaveBeenLastCalledWith(10, { homeGoals: 3, awayGoals: 0 });
    });
  });

  describe('API errors when saving', () => {
    it('save_ApiRejects_ShowsServerMessageOnlyNextToThatMatch', async () => {
      await createWith([pending, finished]);
      await type(pending, '3', '1');
      await save(pending);

      await reject(0, apiError());

      expect(roleText(pending, 'alert')).toContain(API_ERROR);
      expect(roleText(finished, 'alert')).toBe('');
      expect(roleText(pending, 'status')).not.toMatch(SAVED);
      expect(saveButton(pending).disabled).toBe(false);
    });

    it('save_ServerUnreachable_ShowsGenericErrorNextToMatch', async () => {
      await createWith([pending, finished]);
      await type(finished, '0', '0');
      await save(finished);

      await reject(0, new HttpErrorResponse({ status: 0 }));

      expect(roleText(finished, 'alert')).toContain(GENERIC_ERROR);
      expect(roleText(pending, 'alert')).toBe('');
    });

    it('save_ApiRejects_KeepsTypedGoalsInAllMatches', async () => {
      await createWith([pending, finished]);
      await type(finished, '4', '4');
      await type(pending, '3', '1');
      await save(pending);

      await reject(0, apiError());

      expect(roleText(pending, 'alert')).toContain(API_ERROR);
      expect(goals(pending)).toEqual(['3', '1']);
      expect(goals(finished)).toEqual(['4', '4']);
    });

    it('save_RetriedAfterError_ReplacesErrorWithConfirmation', async () => {
      await createWith([pending, finished]);
      await type(pending, '3', '1');
      await save(pending);
      await reject(0, apiError());

      await save(pending);
      await respond(1, { ...pending, status: 'Finished', homeGoals: 3, awayGoals: 1 });

      expect(setResult).toHaveBeenLastCalledWith(10, { homeGoals: 3, awayGoals: 1 });
      expect(roleText(pending, 'alert')).toBe('');
      expect(roleText(pending, 'status')).toMatch(SAVED);
    });
  });

  // Con los servicios reales: lo que sale hacia el API al usar la pantalla.
  describe('requests sent to the API', () => {
    it.each([
      { scenario: 'load', match: pending, homeGoals: 0, awayGoals: 2 },
      { scenario: 'correct', match: finished, homeGoals: 3, awayGoals: 1 },
    ])('save_FromScreen_PutsResult ($scenario)', async ({ match, homeGoals, awayGoals }) => {
      await create([provideHttpClient(), provideHttpClientTesting()]);
      const http = TestBed.inject(HttpTestingController);
      http.expectOne(`${environment.apiUrl}/tournaments/7/matches`).flush([pending, finished]);
      await render();
      await type(match, String(homeGoals), String(awayGoals));

      await save(match);

      const req = http.expectOne(`${environment.apiUrl}/admin/matches/${match.id}/result`);
      expect(req.request.method).toBe('PUT');
      expect(req.request.body).toEqual({ homeGoals, awayGoals });
      req.flush({ ...match, homeGoals, awayGoals, status: 'Finished' });
      await render();
      expect(roleText(match, 'status')).toMatch(SAVED);
      http.verify();
    });
  });
});
