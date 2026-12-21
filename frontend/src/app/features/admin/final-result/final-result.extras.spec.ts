import type { Mock } from 'vitest';
import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of } from 'rxjs';
import { MatchDto, TeamDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { FinalResultDto } from '../final-result.models';
import { FinalResultService } from '../final-result.service';
import { FinalResultComponent } from './final-result.component';

// Comportamiento que se decidió al implementar y que no cubren los tests escritos antes.

const CHAMPION_REQUIRED = 'Elige el campeón para poder guardar.';
const SAVED = 'Resultado final guardado.';

const uruguay: TeamDto = { id: 3, name: 'Uruguay', code: 'URU' };
const argentina: TeamDto = { id: 1, name: 'Argentina', code: 'ARG' };

const matches: MatchDto[] = [
  {
    id: 1,
    homeTeam: uruguay,
    awayTeam: argentina,
    kickoffUtc: '2026-06-11T19:00:00Z',
    stage: 'Group',
    status: 'Finished',
    homeGoals: 0,
    awayGoals: 1,
  },
];

const emptyResult: FinalResultDto = {
  championTeamId: null,
  topScorerNames: [],
  writtenTopScorers: [
    { name: 'Lionel Messi', count: 2 },
    { name: 'Vinicius', count: 1 },
  ],
};

describe('FinalResultComponent extra behavior', () => {
  let fixture: ComponentFixture<FinalResultComponent>;
  let response: Subject<FinalResultDto>;
  let setFinalResult: Mock;

  async function create(result: FinalResultDto): Promise<void> {
    response = new Subject<FinalResultDto>();
    setFinalResult = vi.fn(() => response);
    await TestBed.configureTestingModule({
      imports: [FinalResultComponent],
      providers: [
        provideRouter([]),
        { provide: TournamentService, useValue: { getMatches: () => of(matches) } },
        {
          provide: FinalResultService,
          useValue: { getFinalResult: () => of(result), setFinalResult },
        },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(FinalResultComponent);
    fixture.componentRef.setInput('id', '5');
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

  function button(label: string): HTMLButtonElement | undefined {
    return Array.from(element().querySelectorAll('button')).find(
      (b) => b.textContent?.trim() === label,
    );
  }

  async function click(label: string): Promise<void> {
    expect(button(label), `botón ${label}`).toBeDefined();
    button(label)!.click();
    await render();
  }

  function select(): HTMLSelectElement {
    return element().querySelector('select')!;
  }

  function boxes(): HTMLInputElement[] {
    return Array.from(element().querySelectorAll<HTMLInputElement>('input[type="checkbox"]'));
  }

  function rows(): string[] {
    return Array.from(element().querySelectorAll('li')).map((li) =>
      (li.textContent ?? '').replace(/\s+/g, ' ').trim(),
    );
  }

  it('save_WithoutChampion_ExplainsWhatIsMissing', async () => {
    await create(emptyResult);
    expect(element().textContent).not.toContain(CHAMPION_REQUIRED);

    await click('Guardar');

    expect(element().textContent).toContain(CHAMPION_REQUIRED);
  });

  it('save_WithoutChampion_AnnouncesErrorLinkedToSelect', async () => {
    await create(emptyResult);
    expect(select().hasAttribute('aria-invalid')).toBe(false);

    await click('Guardar');

    const alert = element().querySelector('[role="alert"]');
    expect(alert?.textContent).toContain(CHAMPION_REQUIRED);
    expect(select().getAttribute('aria-invalid')).toBe('true');
    expect(select().getAttribute('aria-describedby')).toBe(alert!.id);
  });

  it('render_Loaded_DoesNotStealFocus', async () => {
    await create(emptyResult);

    expect(document.activeElement).toBe(document.body);
  });

  it('confirming_Focus_MovesToConfirmationAndBackOnCancel', async () => {
    await create({ ...emptyResult, championTeamId: 1 });

    await click('Guardar');
    const confirmation = element().querySelector('[role="group"]');
    expect(confirmation).not.toBeNull();
    expect(document.activeElement).toBe(confirmation);

    await click('Cancelar');
    expect(document.activeElement).toBe(button('Guardar'));
  });

  it.each(['success', 'error'])('save_Finished_FocusReturnsToSaveButton (%s)', async (outcome) => {
    await create({ ...emptyResult, championTeamId: 1 });
    await click('Guardar');
    await click('Confirmar');

    if (outcome === 'success') {
      response.next({ ...emptyResult, championTeamId: 1 });
    } else {
      response.error(new HttpErrorResponse({ status: 0 }));
    }
    await render();

    expect(button('Guardar')).toBeDefined();
    expect(document.activeElement).toBe(button('Guardar'));
  });

  it('render_Teams_AreSortedByName', async () => {
    await create(emptyResult);

    const names = Array.from(select().options).map((o) => o.textContent?.trim());
    expect(names).toEqual(['Elige el campeón', 'Argentina', 'Uruguay']);
  });

  it('render_Counts_UseSingularAndPlural', async () => {
    await create(emptyResult);

    expect(rows()).toEqual(['Lionel Messi 2 pronósticos', 'Vinicius 1 pronóstico']);
  });

  // Mientras se confirma no se puede cambiar lo que se va a enviar.
  it('confirming_Selection_IsLockedUntilCancelled', async () => {
    await create({ ...emptyResult, championTeamId: 1 });

    await click('Guardar');
    expect([select(), ...boxes()].every((control) => control.disabled)).toBe(true);

    await click('Cancelar');
    expect([select(), ...boxes()].some((control) => control.disabled)).toBe(false);
  });

  it('saving_Button_IsDisabledAndSaysSo', async () => {
    await create({ ...emptyResult, championTeamId: 1 });

    await click('Guardar');
    await click('Confirmar');

    expect(button('Guardando…')?.disabled).toBe(true);
    expect(select().disabled).toBe(true);
  });

  it('save_Succeeds_ConfirmsUntilSelectionChanges', async () => {
    await create({ ...emptyResult, championTeamId: 1 });
    await click('Guardar');
    await click('Confirmar');
    expect(element().textContent).not.toContain(SAVED);

    response.next({ ...emptyResult, championTeamId: 1 });
    await render();
    expect(element().querySelector('[role="status"]')?.textContent).toContain(SAVED);
    expect(button('Guardar')?.disabled).toBe(false);

    boxes()[0].click();
    await render();
    expect(element().textContent).not.toContain(SAVED);
  });

  it('save_Fails_AllowsEditingAgain', async () => {
    await create({ ...emptyResult, championTeamId: 1 });
    await click('Guardar');
    await click('Confirmar');

    response.error(new HttpErrorResponse({ status: 0 }));
    await render();

    expect([select(), ...boxes()].some((control) => control.disabled)).toBe(false);
    expect(button('Guardar')?.disabled).toBe(false);
  });

  // El API compara sin distinguir mayúsculas: el nombre aceptado puede tener otra grafía.
  it('render_AcceptedNameWithOtherCase_IsChecked', async () => {
    await create({ ...emptyResult, championTeamId: 1, topScorerNames: ['LIONEL MESSI'] });

    expect(boxes().map((box) => box.checked)).toEqual([true, false]);
  });

  // Cargado por fuera de la app: si no se mostrara, corregir el resultado lo borraría sin aviso.
  it('save_AcceptedNameNobodyWrote_IsShownAndKept', async () => {
    await create({ ...emptyResult, championTeamId: 1, topScorerNames: ['Kylian Mbappé'] });
    expect(rows()).toContain('Kylian Mbappé 0 pronósticos');

    await click('Guardar');
    await click('Confirmar');

    expect(setFinalResult).toHaveBeenCalledWith(5, {
      championTeamId: 1,
      topScorerNames: ['Kylian Mbappé'],
    });
  });
});
