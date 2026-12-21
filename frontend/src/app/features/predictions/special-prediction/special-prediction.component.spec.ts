import type { Mock } from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { ReplaySubject, Subject } from 'rxjs';
import { CLOCK } from '../../../core/clock/clock';
import { MatchDto, TeamDto } from '../../../core/tournaments/tournament.models';
import { SpecialPredictionDto, UpsertSpecialPredictionRequest } from '../special-prediction.models';
import { SpecialPredictionService } from '../special-prediction.service';
import { SpecialPredictionComponent } from './special-prediction.component';

// Textos que ve el usuario.
const LOADING = 'Cargando tu campeón y goleador…';
const PLACEHOLDER = 'Elige un equipo';
const CONFIRMATION = 'Campeón y goleador guardados.';
const CLOSED_NOTE =
  'El primer partido del torneo ya comenzó: el campeón y el goleador están cerrados.';
const NOT_CHOSEN = 'No elegiste campeón y goleador antes del cierre.';
const CHAMPION_REQUIRED = 'El campeón es obligatorio.';
const SCORER_REQUIRED = 'El goleador es obligatorio.';
const SCORER_TOO_LONG = 'El goleador no puede tener más de 100 caracteres.';
const GENERIC_ERROR = 'No se pudo completar la solicitud. Intenta de nuevo.';

const arg: TeamDto = { id: 1, name: 'Argentina', code: 'ARG' };
const bra: TeamDto = { id: 2, name: 'Brasil', code: 'BRA' };
const esp: TeamDto = { id: 3, name: 'España', code: 'ESP' };
const fra: TeamDto = { id: 4, name: 'Francia', code: 'FRA' };

function makeMatch(id: number, home: TeamDto, away: TeamDto, kickoffUtc: string, stage = 'Group'): MatchDto {
  return {
    id,
    homeTeam: home,
    awayTeam: away,
    kickoffUtc,
    stage,
    status: 'Scheduled',
    homeGoals: null,
    awayGoals: null,
  };
}

// El primer partido del torneo (el de Argentina) NO es el primero de la lista: el API no garantiza el orden.
const FIRST_KICKOFF = '2026-06-11T19:00:00Z';
const FIRST_KICKOFF_MS = Date.parse(FIRST_KICKOFF);
const matches: MatchDto[] = [
  makeMatch(3, esp, fra, '2026-07-04T22:00:00Z', 'Knockout'),
  makeMatch(1, arg, bra, FIRST_KICKOFF),
  makeMatch(2, bra, esp, '2026-06-12T19:00:00Z'),
  makeMatch(4, fra, arg, '2026-06-13T19:00:00Z'),
];

const existing: SpecialPredictionDto = {
  id: 5,
  leagueId: 3,
  championTeamId: 2,
  topScorerName: 'Messi',
  points: null,
};

describe('SpecialPredictionComponent', () => {
  let fixture: ComponentFixture<SpecialPredictionComponent>;
  // Hora que devuelve el reloj falso; nunca la hora real.
  let now: Date;
  let mine$: ReplaySubject<SpecialPredictionDto | null>;
  let save$: Subject<SpecialPredictionDto>;
  let getMine: Mock;
  let save: Mock;

  beforeEach(async () => {
    now = new Date(FIRST_KICKOFF_MS - 60 * 60 * 1000);
    mine$ = new ReplaySubject<SpecialPredictionDto | null>(1);
    save$ = new Subject<SpecialPredictionDto>();
    getMine = vi.fn(() => mine$.asObservable());
    save = vi.fn((_leagueId: number, request: UpsertSpecialPredictionRequest) => {
      void request;
      return save$.asObservable();
    });
    await TestBed.configureTestingModule({
      imports: [SpecialPredictionComponent],
      providers: [
        { provide: CLOCK, useValue: { now: () => now } },
        { provide: SpecialPredictionService, useValue: { getMine, save } },
      ],
    }).compileComponents();
  });

  async function create(): Promise<void> {
    fixture = TestBed.createComponent(SpecialPredictionComponent);
    fixture.componentRef.setInput('leagueId', 3);
    fixture.componentRef.setInput('matches', matches);
    await render();
  }

  async function createLoaded(prediction: SpecialPredictionDto | null = null): Promise<void> {
    mine$.next(prediction);
    mine$.complete();
    await create();
  }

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

  function championSelect(): HTMLSelectElement | null {
    return element().querySelector('select[name="championTeamId"]');
  }

  function scorerInput(): HTMLInputElement | null {
    return element().querySelector('input[name="topScorerName"]');
  }

  function saveButton(): HTMLButtonElement | null {
    return element().querySelector('button[type="submit"]');
  }

  function alerts(): string[] {
    return Array.from(element().querySelectorAll('[role="alert"]')).map((e) =>
      (e.textContent ?? '').trim(),
    );
  }

  function teamNames(): string[] {
    return Array.from(championSelect()?.options ?? [])
      .map((o) => (o.textContent ?? '').trim())
      .filter((name) => name !== PLACEHOLDER);
  }

  function selectedTeam(): string | undefined {
    return (championSelect()?.selectedOptions[0]?.textContent ?? '').trim() || undefined;
  }

  // Los helpers de acción comprueban primero que el elemento exista: si falta, el test falla con un
  // mensaje claro y no con un error de null.
  function present<T>(found: T | null, what: string): T {
    expect(found, `Falta ${what}`).not.toBeNull();
    return found!;
  }

  // Elige el equipo por su nombre, sin depender del valor interno de la opción.
  function chooseTeam(name: string): void {
    const select = present(championSelect(), 'el selector de equipo');
    const option = Array.from(select.options).find((o) => (o.textContent ?? '').trim() === name);
    expect(option, `Falta la opción ${name}`).toBeDefined();
    select.value = option!.value;
    select.dispatchEvent(new Event('change'));
  }

  function typeScorer(value: string): void {
    const input = present(scorerInput(), 'el campo del goleador');
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function submitForm(): void {
    present(element().querySelector('form'), 'el formulario').dispatchEvent(
      new Event('submit', { cancelable: true }),
    );
  }

  function isReadOnly(control: HTMLInputElement | HTMLSelectElement | null): boolean {
    present(control, 'el control');
    return control instanceof HTMLInputElement ? control.disabled || control.readOnly : !!control?.disabled;
  }

  describe('loading', () => {
    it('init_WithLeagueId_RequestsOwnPrediction', async () => {
      await create();

      expect(getMine).toHaveBeenCalledWith(3);
    });

    it('render_WhileLoading_ShowsLoadingMessageAndNoForm', async () => {
      await create();

      expect(text()).toContain('Campeón y goleador');
      expect(text()).toContain(LOADING);
      expect(championSelect()).toBeNull();
      expect(scorerInput()).toBeNull();
    });

    it('render_Loaded_HidesLoadingMessageAndShowsForm', async () => {
      await createLoaded();

      expect(text()).not.toContain(LOADING);
      expect(championSelect()).not.toBeNull();
      expect(scorerInput()).not.toBeNull();
    });

    it('render_LoadFails_ShowsErrorMessageInSpanishAndNoForm', async () => {
      await create();
      mine$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(alerts()).toEqual([GENERIC_ERROR]);
      expect(text()).not.toContain(LOADING);
      expect(championSelect()).toBeNull();
    });

    it('render_LoadFailsWithServerMessage_ShowsThatMessage', async () => {
      await create();
      mine$.error(new HttpErrorResponse({ status: 404, error: { title: 'La liga no existe.' } }));
      await render();

      expect(alerts()).toEqual(['La liga no existe.']);
    });
  });

  describe('form', () => {
    it('render_Loaded_ShowsHeadingAndTeamsOfTheTournamentSortedWithoutDuplicates', async () => {
      await createLoaded();

      expect(text()).toContain('Campeón y goleador');
      // Cada equipo juega varios partidos, pero aparece una sola vez.
      expect(teamNames()).toEqual(['Argentina', 'Brasil', 'España', 'Francia']);
    });

    it('render_NoPreviousPrediction_ShowsEmptyEditableFormWithoutConfirmation', async () => {
      await createLoaded(null);

      expect(selectedTeam()).toBe(PLACEHOLDER);
      expect(scorerInput()?.value).toBe('');
      expect(isReadOnly(championSelect())).toBe(false);
      expect(isReadOnly(scorerInput())).toBe(false);
      expect(saveButton()?.disabled).toBe(false);
      expect(saveButton()?.textContent?.trim()).toBe('Guardar');
      expect(text()).not.toContain(CONFIRMATION);
      expect(text()).not.toContain(CLOSED_NOTE);
    });

    it('render_WithPreviousPrediction_PrefillsChampionAndScorer', async () => {
      await createLoaded(existing);

      expect(selectedTeam()).toBe('Brasil');
      expect(scorerInput()?.value).toBe('Messi');
      expect(isReadOnly(championSelect())).toBe(false);
    });

    it('render_Loaded_ShowsNoValidationMessagesBeforeSubmitting', async () => {
      await createLoaded();

      expect(championSelect()).not.toBeNull();
      expect(text()).not.toContain(CHAMPION_REQUIRED);
      expect(text()).not.toContain(SCORER_REQUIRED);
    });
  });

  describe('validation', () => {
    beforeEach(async () => {
      await createLoaded();
    });

    it('submit_NoChampion_ShowsMessageAndDoesNotSave', async () => {
      typeScorer('Messi');

      submitForm();
      await render();

      expect(text()).toContain(CHAMPION_REQUIRED);
      expect(text()).not.toContain(SCORER_REQUIRED);
      expect(save).not.toHaveBeenCalled();
    });

    it.each(['', '   '])('submit_EmptyOrBlankScorer_ShowsMessageAndDoesNotSave (%j)', async (value) => {
      chooseTeam('Brasil');
      typeScorer(value);

      submitForm();
      await render();

      expect(text()).toContain(SCORER_REQUIRED);
      expect(text()).not.toContain(CHAMPION_REQUIRED);
      expect(save).not.toHaveBeenCalled();
    });

    it('submit_ScorerOf101Characters_ShowsMessageAndDoesNotSave', async () => {
      chooseTeam('Brasil');
      typeScorer('a'.repeat(101));

      submitForm();
      await render();

      expect(text()).toContain(SCORER_TOO_LONG);
      expect(save).not.toHaveBeenCalled();
    });

    it('submit_ScorerOf100Characters_Saves', async () => {
      chooseTeam('Brasil');
      typeScorer('a'.repeat(100));

      submitForm();
      await render();

      expect(text()).not.toContain(SCORER_TOO_LONG);
      expect(save).toHaveBeenCalledWith(3, { championTeamId: 2, topScorerName: 'a'.repeat(100) });
    });

    // El largo se mide sin los espacios de los extremos, igual que el backend.
    it('submit_ScorerOf100CharactersWithSurroundingSpaces_SavesTrimmed', async () => {
      chooseTeam('Brasil');
      typeScorer(`  ${'a'.repeat(100)}  `);

      submitForm();
      await render();

      expect(save).toHaveBeenCalledWith(3, { championTeamId: 2, topScorerName: 'a'.repeat(100) });
    });

    it('submit_NothingChosen_ShowsBothMessages', async () => {
      submitForm();
      await render();

      expect(text()).toContain(CHAMPION_REQUIRED);
      expect(text()).toContain(SCORER_REQUIRED);
      expect(save).not.toHaveBeenCalled();
    });

    it('submit_Fixed_ClearsValidationMessages', async () => {
      submitForm();
      await render();

      chooseTeam('Francia');
      typeScorer('Mbappé');
      await render();

      expect(text()).not.toContain(CHAMPION_REQUIRED);
      expect(text()).not.toContain(SCORER_REQUIRED);
    });
  });

  describe('saving', () => {
    beforeEach(async () => {
      await createLoaded();
      chooseTeam('Francia');
      typeScorer('  Kylian Mbappé ');
    });

    it('submit_ValidPicks_SavesNumericChampionIdAndTrimmedScorerForTheLeague', async () => {
      submitForm();
      await render();

      expect(save).toHaveBeenCalledTimes(1);
      expect(save).toHaveBeenCalledWith(3, { championTeamId: 4, topScorerName: 'Kylian Mbappé' });
    });

    it('save_Pending_DisablesButtonShowsSavingAndIgnoresSecondSubmit', async () => {
      submitForm();
      await render();

      expect(saveButton()?.disabled).toBe(true);
      expect(saveButton()?.textContent?.trim()).toBe('Guardando…');
      expect(text()).not.toContain(CONFIRMATION);

      submitForm();
      await render();
      expect(save).toHaveBeenCalledTimes(1);
    });

    it('save_Succeeds_ShowsConfirmationAndEnablesButtonAgain', async () => {
      submitForm();
      await render();

      save$.next({ id: 9, leagueId: 3, championTeamId: 4, topScorerName: 'Kylian Mbappé', points: null });
      save$.complete();
      await render();

      expect(element().querySelector('[role="status"]')?.textContent).toContain(CONFIRMATION);
      expect(saveButton()?.disabled).toBe(false);
      expect(saveButton()?.textContent?.trim()).toBe('Guardar');
      expect(alerts()).toEqual([]);
      // Los campos conservan lo guardado.
      expect(selectedTeam()).toBe('Francia');
      expect(scorerInput()?.value).toBe('Kylian Mbappé');
    });

    it('save_FailsWithServerMessage_ShowsItAndNoConfirmation', async () => {
      submitForm();
      await render();

      save$.error(
        new HttpErrorResponse({
          status: 400,
          error: { title: 'El equipo elegido no pertenece al torneo de la liga.' },
        }),
      );
      await render();

      expect(alerts()).toEqual(['El equipo elegido no pertenece al torneo de la liga.']);
      expect(text()).not.toContain(CONFIRMATION);
      expect(saveButton()?.disabled).toBe(false);
      expect(saveButton()?.textContent?.trim()).toBe('Guardar');
      // Lo escrito no se pierde.
      expect(scorerInput()?.value).toBe('  Kylian Mbappé ');
    });

    it('save_FailsWithoutResponse_ShowsGenericMessageInSpanish', async () => {
      submitForm();
      await render();

      save$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(alerts()).toEqual([GENERIC_ERROR]);
      expect(saveButton()?.disabled).toBe(false);
    });

    it('save_RetryAfterError_ClearsPreviousErrorAndShowsConfirmation', async () => {
      submitForm();
      await render();
      save$.error(new HttpErrorResponse({ status: 0 }));
      await render();
      save$ = new Subject<SpecialPredictionDto>();

      submitForm();
      await render();
      expect(alerts()).toEqual([]);
      save$.next({ id: 9, leagueId: 3, championTeamId: 4, topScorerName: 'Kylian Mbappé', points: null });
      save$.complete();
      await render();

      expect(text()).toContain(CONFIRMATION);
      expect(alerts()).toEqual([]);
    });

    it('save_AfterConfirmation_SecondSaveHidesConfirmationWhilePending', async () => {
      submitForm();
      await render();
      save$.next({ id: 9, leagueId: 3, championTeamId: 4, topScorerName: 'Kylian Mbappé', points: null });
      save$.complete();
      await render();
      save$ = new Subject<SpecialPredictionDto>();

      chooseTeam('Argentina');
      submitForm();
      await render();

      expect(save).toHaveBeenCalledTimes(2);
      expect(text()).not.toContain(CONFIRMATION);
      expect(saveButton()?.disabled).toBe(true);
    });
  });

  describe('closing at the first kickoff of the tournament', () => {
    it('render_OneSecondBeforeFirstKickoff_IsStillEditable', async () => {
      now = new Date(FIRST_KICKOFF_MS - 1000);

      await createLoaded(existing);

      expect(isReadOnly(championSelect())).toBe(false);
      expect(isReadOnly(scorerInput())).toBe(false);
      expect(saveButton()).not.toBeNull();
      expect(text()).not.toContain(CLOSED_NOTE);
    });

    // El cierre es desde el instante exacto del inicio del primer partido.
    it('render_AtExactFirstKickoff_IsReadOnlyWithClosedNoteAndNoSaveButton', async () => {
      now = new Date(FIRST_KICKOFF_MS);

      await createLoaded(existing);

      expect(isReadOnly(championSelect())).toBe(true);
      expect(isReadOnly(scorerInput())).toBe(true);
      expect(saveButton()).toBeNull();
      expect(text()).toContain(CLOSED_NOTE);
    });

    it('render_AfterFirstKickoff_ShowsSavedPicksReadOnly', async () => {
      now = new Date(FIRST_KICKOFF_MS + 3 * 60 * 60 * 1000);

      await createLoaded(existing);

      expect(selectedTeam()).toBe('Brasil');
      expect(scorerInput()?.value).toBe('Messi');
      expect(isReadOnly(championSelect())).toBe(true);
      expect(isReadOnly(scorerInput())).toBe(true);
      expect(saveButton()).toBeNull();
    });

    // El primer partido es el de hora de inicio más temprana, no el primero de la lista (el último que llega
    // del API empieza semanas después). Entre el primero y el segundo partido ya está cerrado.
    it('render_FirstMatchIsNotFirstInList_ClosesAtEarliestKickoff', async () => {
      expect(matches[0].kickoffUtc).not.toBe(FIRST_KICKOFF);
      now = new Date(FIRST_KICKOFF_MS + 60 * 1000);

      await createLoaded(existing);

      expect(isReadOnly(championSelect())).toBe(true);
      expect(saveButton()).toBeNull();
    });

    it('render_ClosedWithoutPrediction_ShowsNotChosenMessageAndNoSaveButton', async () => {
      now = new Date(FIRST_KICKOFF_MS + 1000);

      await createLoaded(null);

      expect(text()).toContain(NOT_CHOSEN);
      expect(saveButton()).toBeNull();
      expect(isReadOnly(championSelect())).toBe(true);
      expect(isReadOnly(scorerInput())).toBe(true);
    });

    it('render_ClockExpressedWithOffsetAtFirstKickoff_IsReadOnly', async () => {
      now = new Date('2026-06-11T16:00:00-03:00');

      await createLoaded(existing);

      expect(isReadOnly(championSelect())).toBe(true);
    });
  });
});
