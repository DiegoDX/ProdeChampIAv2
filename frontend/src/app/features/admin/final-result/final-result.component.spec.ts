import type { Mock } from 'vitest';
import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { EnvironmentProviders, Provider } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { FinalResultDto } from '../final-result.models';
import { FinalResultService } from '../final-result.service';
import { FinalResultComponent } from './final-result.component';

const GENERIC_ERROR = 'No se pudo completar la solicitud. Intenta de nuevo.';
const API_ERROR = 'El equipo campeón no pertenece al torneo.';
const NOT_STARTED =
  'Todavía no comenzó el primer partido del torneo; los pronósticos de campeón y goleador siguen abiertos.';
const LOADING = /cargando/i;
const EMPTY_SCORERS = /ningún|no hay|todavía no/i;

function match(id: number, home: [number, string], away: [number, string]): MatchDto {
  return {
    id,
    homeTeam: { id: home[0], name: home[1], code: home[1].slice(0, 3).toUpperCase() },
    awayTeam: { id: away[0], name: away[1], code: away[1].slice(0, 3).toUpperCase() },
    kickoffUtc: '2026-06-11T19:00:00Z',
    stage: 'Group',
    status: 'Scheduled',
    homeGoals: null,
    awayGoals: null,
  };
}

// Argentina y Brasil juegan dos veces: no deben repetirse en el selector.
const matches: MatchDto[] = [
  match(1, [1, 'Argentina'], [2, 'Brasil']),
  match(2, [3, 'Uruguay'], [1, 'Argentina']),
  match(3, [2, 'Brasil'], [3, 'Uruguay']),
];

const emptyResult: FinalResultDto = {
  championTeamId: null,
  topScorerNames: [],
  writtenTopScorers: [
    { name: 'Lionel Messi', count: 3 },
    { name: 'Julián Álvarez', count: 2 },
    { name: 'Vinicius', count: 1 },
  ],
};

const loadedResult: FinalResultDto = {
  ...emptyResult,
  championTeamId: 2,
  topScorerNames: ['Lionel Messi', 'Vinicius'],
};

describe('FinalResultComponent', () => {
  let fixture: ComponentFixture<FinalResultComponent>;
  let matches$: Subject<MatchDto[]>;
  let result$: Subject<FinalResultDto>;
  let getMatches: Mock;
  let getFinalResult: Mock;
  let setFinalResult: Mock;
  // Una respuesta pendiente por cada llamada a setFinalResult, en orden.
  let responses: Subject<FinalResultDto>[];

  beforeEach(() => {
    matches$ = new Subject<MatchDto[]>();
    result$ = new Subject<FinalResultDto>();
    getMatches = vi.fn(() => matches$.asObservable());
    getFinalResult = vi.fn(() => result$.asObservable());
    responses = [];
    setFinalResult = vi.fn(() => {
      const response = new Subject<FinalResultDto>();
      responses.push(response);
      return response.asObservable();
    });
  });

  async function create(
    dataProviders: (Provider | EnvironmentProviders)[] = [
      { provide: TournamentService, useValue: { getMatches } },
      { provide: FinalResultService, useValue: { getFinalResult, setFinalResult } },
    ],
  ): Promise<void> {
    await TestBed.configureTestingModule({
      imports: [FinalResultComponent],
      providers: [provideRouter([]), ...dataProviders],
    }).compileComponents();
    fixture = TestBed.createComponent(FinalResultComponent);
    // El router entrega el :id como texto.
    fixture.componentRef.setInput('id', '5');
    await render();
  }

  async function createLoaded(result: FinalResultDto = emptyResult): Promise<void> {
    await create();
    matches$.next(matches);
    matches$.complete();
    result$.next(result);
    result$.complete();
    await render();
  }

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(): string {
    return element().textContent ?? '';
  }

  function championSelect(): HTMLSelectElement {
    const select = element().querySelector('select');
    expect(select, 'selector de campeón').not.toBeNull();
    return select!;
  }

  // Se elige por el nombre que ve el usuario, sin depender del valor interno de la opción.
  async function chooseChampion(name: string): Promise<void> {
    const select = championSelect();
    const option = Array.from(select.options).find((o) => o.textContent?.trim() === name);
    expect(option, `opción ${name}`).toBeDefined();
    select.value = option!.value;
    select.dispatchEvent(new Event('change', { bubbles: true }));
    await render();
  }

  function selectedChampion(): string | undefined {
    const select = championSelect();
    return select.selectedOptions[0]?.textContent?.trim();
  }

  function teamOptions(): string[] {
    return Array.from(championSelect().options)
      .map((o) => (o.textContent ?? '').trim())
      .filter((t) => matches.some((m) => m.homeTeam.name === t || m.awayTeam.name === t));
  }

  function checkboxes(): HTMLInputElement[] {
    return Array.from(element().querySelectorAll<HTMLInputElement>('input[type="checkbox"]'));
  }

  // Casilla del nombre escrito: la que está en el mismo elemento de lista (o etiqueta) que el nombre.
  function scorerBox(name: string): HTMLInputElement {
    const found = checkboxes().find((c) =>
      (c.closest('li, label, tr')?.textContent ?? '').includes(name),
    );
    expect(found, `casilla de ${name}`).toBeDefined();
    return found!;
  }

  function scorerRow(name: string): string {
    return scorerBox(name).closest('li, label, tr')?.textContent ?? '';
  }

  async function toggle(name: string): Promise<void> {
    scorerBox(name).click();
    await render();
  }

  function checkedNames(): string[] {
    return ['Lionel Messi', 'Julián Álvarez', 'Vinicius'].filter((n) => scorerBox(n).checked);
  }

  function buttonByText(pattern: RegExp): HTMLButtonElement | undefined {
    return Array.from(element().querySelectorAll('button')).find((b) =>
      pattern.test(b.textContent ?? ''),
    );
  }

  async function clickButton(pattern: RegExp): Promise<void> {
    const button = buttonByText(pattern);
    expect(button, `botón ${pattern}`).toBeDefined();
    button!.click();
    await render();
  }

  // Guardar abre la confirmación; Confirmar envía.
  async function saveAndConfirm(): Promise<void> {
    await clickButton(/guardar/i);
    await clickButton(/confirmar/i);
  }

  function alertText(): string {
    return Array.from(element().querySelectorAll('[role="alert"]'))
      .map((e) => (e.textContent ?? '').trim())
      .join(' ')
      .trim();
  }

  function apiError(): HttpErrorResponse {
    return new HttpErrorResponse({ status: 409, error: { title: API_ERROR } });
  }

  describe('loading', () => {
    it('render_WhileLoading_ShowsOnlyLoadingMessage', async () => {
      await create();

      expect(getMatches).toHaveBeenCalledWith(5);
      expect(getFinalResult).toHaveBeenCalledWith(5);
      expect(text()).toMatch(LOADING);
      expect(alertText()).toBe('');
      expect(buttonByText(/guardar/i)).toBeUndefined();
    });

    it('render_Loaded_ShowsNoLoadingMessage', async () => {
      await createLoaded();

      expect(championSelect()).toBeDefined();
      expect(text()).not.toMatch(LOADING);
      expect(alertText()).toBe('');
    });

    it('render_MatchesFail_ShowsGenericErrorInSpanish', async () => {
      await create();
      matches$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(alertText()).toBe(GENERIC_ERROR);
      expect(text()).not.toMatch(LOADING);
    });

    // Antes de comenzar el torneo el GET responde 409 con este título.
    it('render_TournamentNotStarted_ShowsServerMessage', async () => {
      await create();
      matches$.next(matches);
      matches$.complete();
      result$.error(new HttpErrorResponse({ status: 409, error: { title: NOT_STARTED } }));
      await render();

      expect(alertText()).toBe(NOT_STARTED);
      expect(text()).not.toMatch(LOADING);
      expect(buttonByText(/confirmar/i)).toBeUndefined();
    });

    it('render_FinalResultServerUnreachable_ShowsGenericErrorInSpanish', async () => {
      await create();
      matches$.next(matches);
      matches$.complete();
      result$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(alertText()).toBe(GENERIC_ERROR);
    });
  });

  describe('champion selector', () => {
    it('render_TeamsRepeatedAcrossMatches_ListsEachTeamOnce', async () => {
      await createLoaded();

      expect(teamOptions().sort()).toEqual(['Argentina', 'Brasil', 'Uruguay']);
    });

    it('render_NoPreviousResult_NoChampionSelected', async () => {
      await createLoaded();

      expect(teamOptions()).not.toContain(selectedChampion());
    });
  });

  describe('written top scorers', () => {
    it('render_WrittenNames_ShowsEachWithItsCountAndAnUncheckedBox', async () => {
      await createLoaded();

      expect(checkboxes().length).toBe(3);
      expect(scorerRow('Lionel Messi')).toContain('3');
      expect(scorerRow('Julián Álvarez')).toContain('2');
      expect(scorerRow('Vinicius')).toContain('1');
      expect(checkedNames()).toEqual([]);
    });

    it('render_NoWrittenNames_ShowsEmptyMessageInSpanish', async () => {
      await createLoaded({ ...emptyResult, writtenTopScorers: [] });

      expect(text()).toMatch(EMPTY_SCORERS);
      expect(checkboxes().length).toBe(0);
      // Sin nombres escritos igual se puede guardar el campeón.
      expect(championSelect()).toBeDefined();
      expect(buttonByText(/guardar/i)).toBeDefined();
    });
  });

  describe('existing result', () => {
    it('render_ExistingResult_ShowsChampionAndNamesSelected', async () => {
      await createLoaded(loadedResult);

      expect(selectedChampion()).toBe('Brasil');
      expect(checkedNames()).toEqual(['Lionel Messi', 'Vinicius']);
    });

    it('save_ExistingResultCorrected_SendsCorrectedBody', async () => {
      await createLoaded(loadedResult);
      await chooseChampion('Argentina');
      await toggle('Vinicius');
      await toggle('Julián Álvarez');

      await saveAndConfirm();

      expect(setFinalResult).toHaveBeenCalledTimes(1);
      expect(setFinalResult).toHaveBeenCalledWith(5, {
        championTeamId: 1,
        topScorerNames: ['Lionel Messi', 'Julián Álvarez'],
      });
    });
  });

  describe('saving', () => {
    it('save_ChampionAndOneName_SendsThem', async () => {
      await createLoaded();
      await chooseChampion('Brasil');
      await toggle('Lionel Messi');

      await saveAndConfirm();

      expect(setFinalResult).toHaveBeenCalledTimes(1);
      expect(setFinalResult).toHaveBeenCalledWith(5, {
        championTeamId: 2,
        topScorerNames: ['Lionel Messi'],
      });
    });

    it('save_ChampionAndSeveralNames_SendsAllOfThem', async () => {
      await createLoaded();
      await chooseChampion('Uruguay');
      await toggle('Lionel Messi');
      await toggle('Julián Álvarez');

      await saveAndConfirm();

      expect(setFinalResult).toHaveBeenCalledTimes(1);
      expect(setFinalResult).toHaveBeenCalledWith(5, {
        championTeamId: 3,
        topScorerNames: ['Lionel Messi', 'Julián Álvarez'],
      });
    });

    // Si nadie acertó el goleador se guarda igual, con la lista vacía.
    it('save_ChampionWithoutNames_SendsEmptyList', async () => {
      await createLoaded();
      await chooseChampion('Argentina');

      await saveAndConfirm();

      expect(setFinalResult).toHaveBeenCalledTimes(1);
      expect(setFinalResult).toHaveBeenCalledWith(5, { championTeamId: 1, topScorerNames: [] });
    });

    it('save_NameCheckedAndUnchecked_DoesNotSendIt', async () => {
      await createLoaded();
      await chooseChampion('Argentina');
      await toggle('Lionel Messi');
      await toggle('Lionel Messi');

      await saveAndConfirm();

      expect(setFinalResult).toHaveBeenCalledWith(5, { championTeamId: 1, topScorerNames: [] });
    });

    it('save_Succeeds_StopsShowingConfirmationAndNoError', async () => {
      await createLoaded();
      await chooseChampion('Argentina');
      await saveAndConfirm();

      responses[0].next({ ...emptyResult, championTeamId: 1 });
      responses[0].complete();
      await render();

      expect(alertText()).toBe('');
      expect(buttonByText(/confirmar/i)).toBeUndefined();
      expect(selectedChampion()).toBe('Argentina');
    });
  });

  describe('champion required and confirmation', () => {
    it('save_WithoutChampion_DoesNotSendNorAsksConfirmation', async () => {
      await createLoaded();
      await toggle('Lionel Messi');

      buttonByText(/guardar/i)?.click();
      await render();

      expect(setFinalResult).not.toHaveBeenCalled();
      expect(buttonByText(/confirmar/i)).toBeUndefined();
      // La pantalla sigue permitiendo guardar una vez elegido el campeón.
      await chooseChampion('Brasil');
      await saveAndConfirm();
      expect(setFinalResult).toHaveBeenCalledTimes(1);
    });

    it('save_ClickedSave_AsksConfirmationWarningTournamentWillFinish', async () => {
      await createLoaded();
      await chooseChampion('Brasil');

      await clickButton(/guardar/i);

      expect(setFinalResult).not.toHaveBeenCalled();
      expect(buttonByText(/confirmar/i)).toBeDefined();
      expect(buttonByText(/cancelar/i)).toBeDefined();
      expect(text()).toMatch(/finaliz/i);
    });

    it('save_ConfirmationCancelled_DoesNotSendAndKeepsSelection', async () => {
      await createLoaded();
      await chooseChampion('Brasil');
      await toggle('Vinicius');
      await clickButton(/guardar/i);
      expect(buttonByText(/confirmar/i)).toBeDefined();

      await clickButton(/cancelar/i);

      expect(setFinalResult).not.toHaveBeenCalled();
      expect(buttonByText(/confirmar/i)).toBeUndefined();
      expect(selectedChampion()).toBe('Brasil');
      expect(checkedNames()).toEqual(['Vinicius']);
    });

    it('save_ConfirmedOnce_SendsOnce', async () => {
      await createLoaded();
      await chooseChampion('Brasil');
      await saveAndConfirm();

      buttonByText(/confirmar/i)?.click();
      await render();

      expect(setFinalResult).toHaveBeenCalledTimes(1);
    });
  });

  describe('API errors when saving', () => {
    it('save_ApiRejects_ShowsServerMessageAndKeepsSelection', async () => {
      await createLoaded();
      await chooseChampion('Uruguay');
      await toggle('Julián Álvarez');
      await toggle('Vinicius');
      await saveAndConfirm();

      responses[0].error(apiError());
      await render();

      expect(alertText()).toContain(API_ERROR);
      expect(selectedChampion()).toBe('Uruguay');
      expect(checkedNames()).toEqual(['Julián Álvarez', 'Vinicius']);
    });

    it('save_ServerUnreachable_ShowsGenericError', async () => {
      await createLoaded();
      await chooseChampion('Uruguay');
      await saveAndConfirm();

      responses[0].error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(alertText()).toContain(GENERIC_ERROR);
      expect(selectedChampion()).toBe('Uruguay');
    });

    it('save_RetriedAfterError_SendsAgainAndClearsError', async () => {
      await createLoaded();
      await chooseChampion('Uruguay');
      await saveAndConfirm();
      responses[0].error(apiError());
      await render();

      await saveAndConfirm();
      responses[1].next({ ...emptyResult, championTeamId: 3 });
      responses[1].complete();
      await render();

      expect(setFinalResult).toHaveBeenCalledTimes(2);
      expect(alertText()).toBe('');
    });
  });

  // Con los servicios reales: lo que sale hacia el API al usar la pantalla.
  describe('requests sent to the API', () => {
    it('save_FromScreen_PutsChampionAndNamesToFinalResultUrl', async () => {
      await create([provideHttpClient(), provideHttpClientTesting()]);
      const http = TestBed.inject(HttpTestingController);
      http.expectOne(`${environment.apiUrl}/tournaments/5/matches`).flush(matches);
      http.expectOne(`${environment.apiUrl}/admin/tournaments/5/final-result`).flush(emptyResult);
      await render();
      await chooseChampion('Brasil');
      await toggle('Vinicius');

      await saveAndConfirm();

      const req = http.expectOne(`${environment.apiUrl}/admin/tournaments/5/final-result`);
      expect(req.request.method).toBe('PUT');
      expect(req.request.body).toEqual({ championTeamId: 2, topScorerNames: ['Vinicius'] });
      req.flush({ ...emptyResult, championTeamId: 2, topScorerNames: ['Vinicius'] });
      http.verify();
    });
  });
});
