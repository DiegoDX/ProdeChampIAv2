import type { Mock } from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CLOCK } from '../../../core/clock/clock';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { MyPredictionDto } from '../prediction.models';
import { MatchPredictionComponent } from './match-prediction.component';

// En el entorno de pruebas (jsdom sobre Node) la zona horaria del "navegador" es la del proceso.
declare const process: { env: Record<string, string | undefined> };

const KICKOFF_UTC = '2026-06-11T19:00:00Z';
const KICKOFF_MS = Date.parse(KICKOFF_UTC);
const RANGE_MESSAGE = 'Los goles deben ser un número entero entre 0 y 20.';
const REQUIRED_MESSAGE = 'Los goles son obligatorios.';

function makeMatch(overrides: Partial<MatchDto> = {}): MatchDto {
  return {
    id: 10,
    homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
    awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
    kickoffUtc: KICKOFF_UTC,
    stage: 'Grupo A',
    status: 'Scheduled',
    homeGoals: null,
    awayGoals: null,
    ...overrides,
  };
}

function makePrediction(
  match: MatchDto,
  homeGoals: number,
  awayGoals: number,
  points: number | null = null,
): MyPredictionDto {
  return { id: 5, match, homeGoals, awayGoals, points };
}

const finishedMatch = makeMatch({ status: 'Finished', homeGoals: 3, awayGoals: 1 });

describe('MatchPredictionComponent', () => {
  let fixture: ComponentFixture<MatchPredictionComponent>;
  let component: MatchPredictionComponent;
  // Hora que devuelve el reloj falso; nunca la hora real.
  let now: Date;
  let saved: Mock;
  let viewed: Mock;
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
    now = new Date(KICKOFF_MS - 60 * 60 * 1000);
    saved = vi.fn();
    viewed = vi.fn();
    await TestBed.configureTestingModule({
      imports: [MatchPredictionComponent],
      providers: [{ provide: CLOCK, useValue: { now: () => now } }],
    }).compileComponents();
  });

  async function create(match: MatchDto, prediction: MyPredictionDto | null = null): Promise<void> {
    fixture = TestBed.createComponent(MatchPredictionComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('match', match);
    fixture.componentRef.setInput('prediction', prediction);
    component.save.subscribe(saved);
    component.viewPredictions.subscribe(viewed);
    await render();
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

  function homeInput(): HTMLInputElement | null {
    return element().querySelector('input[name="homeGoals"]');
  }

  function awayInput(): HTMLInputElement | null {
    return element().querySelector('input[name="awayGoals"]');
  }

  function saveButton(): HTMLButtonElement | null {
    return element().querySelector('button[type="submit"]');
  }

  function lockIndicator(): Element | null {
    return element().querySelector('[aria-label="Pronóstico cerrado"]');
  }

  function buttonWithText(label: string): HTMLButtonElement | undefined {
    return Array.from(element().querySelectorAll('button')).find((b) =>
      (b.textContent ?? '').includes(label),
    );
  }

  function type(input: HTMLInputElement | null, value: string): void {
    input!.value = value;
    input!.dispatchEvent(new Event('input'));
  }

  describe('closing at kickoff', () => {
    it('render_BeforeKickoff_EnablesInputsAndSaveButton', async () => {
      await create(makeMatch());

      expect(homeInput()?.disabled).toBe(false);
      expect(awayInput()?.disabled).toBe(false);
      expect(saveButton()?.disabled).toBe(false);
      expect(lockIndicator()).toBeNull();
    });

    it('render_OneMillisecondBeforeKickoff_StillEditable', async () => {
      now = new Date(KICKOFF_MS - 1);

      await create(makeMatch());

      expect(homeInput()?.disabled).toBe(false);
      expect(saveButton()).not.toBeNull();
    });

    // El pronóstico se cierra al comenzar el partido: el instante exacto ya cuenta como comenzado.
    it('render_AtExactKickoff_DisablesInputsShowsLockAndHidesSaveButton', async () => {
      now = new Date(KICKOFF_MS);

      await create(makeMatch());

      expect(homeInput()?.disabled).toBe(true);
      expect(awayInput()?.disabled).toBe(true);
      expect(lockIndicator()).not.toBeNull();
      expect(saveButton()).toBeNull();
    });

    it('render_AfterKickoffNotFinished_DisablesInputsAndShowsLock', async () => {
      now = new Date(KICKOFF_MS + 30 * 60 * 1000);

      await create(makeMatch());

      expect(homeInput()?.disabled).toBe(true);
      expect(awayInput()?.disabled).toBe(true);
      expect(lockIndicator()).not.toBeNull();
      expect(saveButton()).toBeNull();
    });

    // La hora de inicio llega en UTC: con el reloj en otra zona el cierre es el mismo instante.
    it('render_ClockExpressedWithOffsetAtKickoff_IsLocked', async () => {
      now = new Date('2026-06-11T16:00:00-03:00');

      await create(makeMatch());

      expect(homeInput()?.disabled).toBe(true);
      expect(lockIndicator()).not.toBeNull();
    });

    it('render_StartedWithPrediction_ShowsPredictionReadOnly', async () => {
      now = new Date(KICKOFF_MS + 1);
      const match = makeMatch();

      await create(match, makePrediction(match, 2, 0));

      expect(homeInput()?.value).toBe('2');
      expect(awayInput()?.value).toBe('0');
      expect(homeInput()?.disabled).toBe(true);
    });

    it('submit_AfterKickoff_DoesNotEmitSave', async () => {
      now = new Date(KICKOFF_MS);
      await create(makeMatch());
      component.form.setValue({ homeGoals: 1, awayGoals: 0 });

      component.submit();

      expect(saved).not.toHaveBeenCalled();
    });

    it('render_BeforeKickoffWithPrediction_PrefillsEditableInputs', async () => {
      const match = makeMatch();

      await create(match, makePrediction(match, 2, 0));

      expect(homeInput()?.value).toBe('2');
      expect(awayInput()?.value).toBe('0');
      expect(homeInput()?.disabled).toBe(false);
    });
  });

  describe('finished match', () => {
    beforeEach(() => {
      now = new Date(KICKOFF_MS + 3 * 60 * 60 * 1000);
    });

    it('render_FinishedWithPrediction_ShowsRealResultAndPoints', async () => {
      await create(finishedMatch, makePrediction(finishedMatch, 2, 0, 3));

      expect(text()).toContain('Resultado: 3 - 1');
      expect(text()).toContain('3 puntos');
      expect(homeInput()?.value).toBe('2');
      expect(homeInput()?.disabled).toBe(true);
    });

    it('render_FinishedExactHit_Shows5Points', async () => {
      await create(finishedMatch, makePrediction(finishedMatch, 3, 1, 5));

      expect(text()).toContain('5 puntos');
    });

    // 0 puntos es un valor válido y debe verse (no confundirlo con "sin puntos").
    it('render_FinishedMiss_Shows0Points', async () => {
      await create(finishedMatch, makePrediction(finishedMatch, 0, 2, 0));

      expect(text()).toContain('Resultado: 3 - 1');
      expect(text()).toContain('0 puntos');
    });

    it('render_FinishedWithoutPrediction_ShowsResultAndNoPrediction', async () => {
      await create(finishedMatch);

      expect(text()).toContain('Resultado: 3 - 1');
      expect(text()).toContain('Sin pronóstico');
      expect(text()).not.toContain('puntos');
    });

    it('render_StartedNotFinished_DoesNotShowResultOrPoints', async () => {
      const match = makeMatch();

      await create(match, makePrediction(match, 2, 0));

      expect(lockIndicator()).not.toBeNull();
      expect(text()).not.toContain('Resultado');
      expect(text()).not.toContain('puntos');
    });
  });

  describe('save', () => {
    it('render_Initially_ShowsNoValidationMessages', async () => {
      await create(makeMatch());

      expect(saveButton()).not.toBeNull();
      expect(text()).not.toContain(RANGE_MESSAGE);
      expect(text()).not.toContain(REQUIRED_MESSAGE);
    });

    it('submit_ValidGoals_EmitsSaveWithGoals', async () => {
      await create(makeMatch());
      component.form.setValue({ homeGoals: 2, awayGoals: 1 });

      component.submit();

      expect(saved).toHaveBeenCalledTimes(1);
      expect(saved).toHaveBeenCalledWith({ homeGoals: 2, awayGoals: 1 });
    });

    it.each([
      [0, 0],
      [20, 20],
      [0, 20],
    ])('submit_BoundaryGoals_EmitsSave (%i - %i)', async (homeGoals, awayGoals) => {
      await create(makeMatch());
      component.form.setValue({ homeGoals, awayGoals });

      component.submit();

      expect(saved).toHaveBeenCalledWith({ homeGoals, awayGoals });
    });

    it.each([
      [-1, 0],
      [0, -1],
      [21, 0],
      [0, 21],
      [1.5, 0],
    ])(
      'submit_GoalsOutOfRangeOrNotInteger_DoesNotEmitAndShowsRangeMessage (%s - %s)',
      async (homeGoals, awayGoals) => {
        await create(makeMatch());
        component.form.setValue({ homeGoals, awayGoals });

        component.submit();
        await render();

        expect(saved).not.toHaveBeenCalled();
        expect(text()).toContain(RANGE_MESSAGE);
      },
    );

    it.each([
      [null, 1],
      [1, null],
    ])(
      'submit_MissingGoals_DoesNotEmitAndShowsRequiredMessage (%s - %s)',
      async (homeGoals, awayGoals) => {
        await create(makeMatch());
        component.form.setValue({ homeGoals, awayGoals });

        component.submit();
        await render();

        expect(saved).not.toHaveBeenCalled();
        expect(text()).toContain(REQUIRED_MESSAGE);
      },
    );

    it('saveButton_ClickedAfterTyping_EmitsSaveWithTypedGoals', async () => {
      await create(makeMatch());

      expect(homeInput()).not.toBeNull();
      type(homeInput(), '3');
      type(awayInput(), '1');
      saveButton()!.click();

      expect(saved).toHaveBeenCalledWith({ homeGoals: 3, awayGoals: 1 });
    });
  });

  describe('others predictions', () => {
    it('viewPredictionsButton_StartedMatch_EmitsViewPredictions', async () => {
      now = new Date(KICKOFF_MS);
      await create(makeMatch());

      const button = buttonWithText('Ver pronósticos');
      expect(button).toBeDefined();
      button!.click();

      expect(viewed).toHaveBeenCalledTimes(1);
    });

    it('render_BeforeKickoff_DoesNotOfferOthersPredictions', async () => {
      await create(makeMatch());

      expect(saveButton()).not.toBeNull();
      expect(buttonWithText('Ver pronósticos')).toBeUndefined();
    });
  });

  describe('time zone', () => {
    // La hora llega en UTC (19:00Z) y se muestra en la zona del navegador (Buenos Aires, UTC-3).
    it('render_KickoffInUtc_ShowsLocalTime', async () => {
      await create(makeMatch());

      expect(text()).toContain('16:00');
      expect(text()).not.toContain('19:00');
    });
  });
});
