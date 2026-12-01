import type { Mock } from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CLOCK } from '../../../core/clock/clock';
import { CurrentTime } from '../../../core/clock/current-time';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { MatchPredictionComponent } from './match-prediction.component';

const KICKOFF_MS = Date.parse('2026-06-11T19:00:00Z');

const match: MatchDto = {
  id: 10,
  homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
  awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
  kickoffUtc: '2026-06-11T19:00:00Z',
  stage: 'Grupo A',
  status: 'Scheduled',
  homeGoals: null,
  awayGoals: null,
};

// Comportamiento de la tarjeta que no cubre match-prediction.component.spec.ts: el bloqueo con la
// pantalla abierta cuando empieza el partido, el estado del guardado y los mensajes repetidos.
describe('MatchPredictionComponent while the screen stays open', () => {
  let fixture: ComponentFixture<MatchPredictionComponent>;
  let component: MatchPredictionComponent;
  let now: Date;
  let saved: Mock;

  beforeEach(async () => {
    now = new Date(KICKOFF_MS - 5 * 60 * 1000);
    saved = vi.fn();
    await TestBed.configureTestingModule({
      imports: [MatchPredictionComponent],
      providers: [{ provide: CLOCK, useValue: { now: () => now } }],
    }).compileComponents();
    fixture = TestBed.createComponent(MatchPredictionComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('match', match);
    component.save.subscribe(saved);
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

  it('render_KickoffArrivesWhileOpen_LocksAfterTimeRefresh', async () => {
    expect(saveButton()).not.toBeNull();

    now = new Date(KICKOFF_MS);
    TestBed.inject(CurrentTime).refresh();
    await render();

    expect(saveButton()).toBeNull();
    expect(element().querySelector('[aria-label="Pronóstico cerrado"]')).not.toBeNull();
    expect(element().querySelector<HTMLInputElement>('input[name="homeGoals"]')?.disabled).toBe(
      true,
    );
  });

  // Aunque la pantalla todavía no se haya refrescado, guardar mira la hora en ese instante.
  it('submit_KickoffPassedBeforeRefresh_DoesNotEmitAndLocks', async () => {
    component.form.setValue({ homeGoals: 1, awayGoals: 0 });
    now = new Date(KICKOFF_MS);

    component.submit();
    await render();

    expect(saved).not.toHaveBeenCalled();
    expect(saveButton()).toBeNull();
  });

  it('render_Saving_DisablesSaveButtonAndShowsProgress', async () => {
    fixture.componentRef.setInput('saving', true);
    await render();

    expect(saveButton()?.disabled).toBe(true);
    expect(saveButton()?.textContent).toContain('Guardando…');
  });

  it('submit_WhileSaving_DoesNotEmitAgain', async () => {
    fixture.componentRef.setInput('saving', true);
    await render();
    component.form.setValue({ homeGoals: 1, awayGoals: 0 });

    component.submit();

    expect(saved).not.toHaveBeenCalled();
  });

  it('render_Saved_ShowsConfirmation', async () => {
    fixture.componentRef.setInput('saved', true);
    await render();

    expect(element().textContent).toContain('Pronóstico guardado.');
  });

  it('render_NotSaved_ShowsNoConfirmation', () => {
    expect(element().textContent).not.toContain('Pronóstico guardado.');
  });

  // Si fallan los dos campos por el mismo motivo, el mensaje aparece una sola vez.
  it('submit_BothGoalsOutOfRange_ShowsRangeMessageOnce', async () => {
    component.form.setValue({ homeGoals: -1, awayGoals: 21 });

    component.submit();
    await render();

    const messages = Array.from(element().querySelectorAll('.field-error')).map((p) =>
      (p.textContent ?? '').trim(),
    );
    expect(messages).toEqual(['Los goles deben ser un número entero entre 0 y 20.']);
  });
});
