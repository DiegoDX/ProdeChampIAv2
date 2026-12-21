import type { Mock } from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { Subject, of } from 'rxjs';
import { CLOCK } from '../../../core/clock/clock';
import { CurrentTime } from '../../../core/clock/current-time';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { SpecialPredictionDto } from '../special-prediction.models';
import { SpecialPredictionService } from '../special-prediction.service';
import { SpecialPredictionComponent } from './special-prediction.component';

const FIRST_KICKOFF_MS = Date.parse('2026-06-11T19:00:00Z');

const matches: MatchDto[] = [
  {
    id: 2,
    homeTeam: { id: 3, name: 'España', code: 'ESP' },
    awayTeam: { id: 4, name: 'Francia', code: 'FRA' },
    kickoffUtc: '2026-06-12T19:00:00Z',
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

const existing: SpecialPredictionDto = {
  id: 5,
  leagueId: 3,
  championTeamId: 2,
  topScorerName: 'Messi',
  points: null,
};

// Comportamiento de la sección que no cubre special-prediction.component.spec.ts: el cierre con la pantalla
// abierta cuando empieza el primer partido, y el guardado que llega justo después del cierre.
describe('SpecialPredictionComponent while the screen stays open', () => {
  let fixture: ComponentFixture<SpecialPredictionComponent>;
  let now: Date;
  let save$: Subject<SpecialPredictionDto>;
  let save: Mock;

  beforeEach(async () => {
    now = new Date(FIRST_KICKOFF_MS - 5 * 60 * 1000);
    save$ = new Subject<SpecialPredictionDto>();
    save = vi.fn(() => save$.asObservable());
    await TestBed.configureTestingModule({
      imports: [SpecialPredictionComponent],
      providers: [
        { provide: CLOCK, useValue: { now: () => now } },
        { provide: SpecialPredictionService, useValue: { getMine: () => of(existing), save } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(SpecialPredictionComponent);
    fixture.componentRef.setInput('leagueId', 3);
    fixture.componentRef.setInput('matches', matches);
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function saveButton(): HTMLButtonElement | null {
    return element().querySelector('button[type="submit"]');
  }

  function select(): HTMLSelectElement | null {
    return element().querySelector('select[name="championTeamId"]');
  }

  function scorer(): HTMLInputElement | null {
    return element().querySelector('input[name="topScorerName"]');
  }

  function submitForm(): void {
    const form = element().querySelector('form');
    expect(form, 'Falta el formulario').not.toBeNull();
    form!.dispatchEvent(new Event('submit', { cancelable: true }));
  }

  function isLocked(): boolean {
    return !!select()?.disabled && (!!scorer()?.disabled || !!scorer()?.readOnly) && saveButton() === null;
  }

  // Con la pantalla abierta, cuando empieza el primer partido la sección pasa sola a solo lectura.
  it('render_FirstKickoffArrivesWhileOpen_LocksAfterTimeRefresh', async () => {
    expect(saveButton()).not.toBeNull();
    expect(select()?.disabled).toBe(false);

    now = new Date(FIRST_KICKOFF_MS);
    TestBed.inject(CurrentTime).refresh();
    await render();

    expect(isLocked()).toBe(true);
    expect((element().textContent ?? '')).toContain(
      'El primer partido del torneo ya comenzó: el campeón y el goleador están cerrados.',
    );
    // Se siguen viendo las elecciones guardadas.
    expect(scorer()?.value).toBe('Messi');
  });

  // Aunque la pantalla todavía no se haya refrescado, guardar mira la hora en ese instante.
  it('submit_FirstKickoffPassedBeforeRefresh_DoesNotSaveAndLocks', async () => {
    now = new Date(FIRST_KICKOFF_MS);

    submitForm();
    await render();

    expect(save).not.toHaveBeenCalled();
    expect(isLocked()).toBe(true);
  });

  // Si el backend rechaza porque ya cerró (409), la sección se bloquea sin recargar la página.
  it('save_RejectedAfterClose_RefreshesTimeAndLocks', async () => {
    submitForm();
    await render();
    expect(save).toHaveBeenCalledTimes(1);
    now = new Date(FIRST_KICKOFF_MS);

    save$.error(
      new HttpErrorResponse({
        status: 409,
        error: {
          title:
            'El primer partido del torneo ya comenzó; no se pueden cargar ni modificar el campeón y el goleador.',
        },
      }),
    );
    await render();

    expect(isLocked()).toBe(true);
    expect(Array.from(element().querySelectorAll('[role="alert"]')).map((e) => e.textContent?.trim())).toEqual([
      'El primer partido del torneo ya comenzó; no se pueden cargar ni modificar el campeón y el goleador.',
    ]);
  });

  // Mientras se guarda no se puede escribir: la respuesta reemplaza los campos y se perdería lo nuevo.
  it('save_Pending_LocksFieldsUntilTheResponseArrives', async () => {
    submitForm();
    await render();

    expect(select()?.disabled).toBe(true);
    expect(scorer()?.disabled).toBe(true);

    save$.next(existing);
    await render();

    expect(select()?.disabled).toBe(false);
    expect(scorer()?.disabled).toBe(false);
  });
});
