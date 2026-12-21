import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { MatchResultFormComponent } from './match-result-form.component';

const match: MatchDto = {
  id: 10,
  homeTeam: { id: 1, name: 'Argentina', code: 'ARG' },
  awayTeam: { id: 2, name: 'Brasil', code: 'BRA' },
  kickoffUtc: '2026-06-11T19:00:00Z',
  stage: 'Group',
  status: 'Finished',
  homeGoals: 2,
  awayGoals: 1,
};

// Comportamiento de la tarjeta que no cubre match-results.component.spec.ts.
describe('MatchResultFormComponent', () => {
  let fixture: ComponentFixture<MatchResultFormComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MatchResultFormComponent],
    }).compileComponents();
    fixture = TestBed.createComponent(MatchResultFormComponent);
    fixture.componentRef.setInput('match', match);
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function goals(name: 'homeGoals' | 'awayGoals'): HTMLInputElement {
    return element().querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
  }

  function type(name: 'homeGoals' | 'awayGoals', value: string): void {
    goals(name).value = value;
    goals(name).dispatchEvent(new Event('input'));
  }

  // Lo que se ve ya no es lo guardado.
  it('type_AfterSaved_HidesConfirmation', async () => {
    fixture.componentRef.setInput('saved', true);
    await render();
    expect(element().querySelector('[role="status"]')).not.toBeNull();

    type('homeGoals', '3');
    await render();

    expect(element().querySelector('[role="status"]')).toBeNull();
  });

  // Lo escrito durante el guardado se perdería al llegar la respuesta.
  it('render_Saving_MakesGoalsReadOnly', async () => {
    expect(goals('homeGoals').readOnly).toBe(false);

    fixture.componentRef.setInput('saving', true);
    await render();

    expect(goals('homeGoals').readOnly).toBe(true);
    expect(goals('awayGoals').readOnly).toBe(true);
  });

  // Un número que el API no puede leer respondería con un error técnico en inglés.
  it('submit_GoalsTooBigForApi_ShowsMessageAndDoesNotEmit', async () => {
    const save = vi.fn();
    fixture.componentInstance.save.subscribe(save);
    type('homeGoals', '2147483648');

    element().querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await render();

    expect(save).not.toHaveBeenCalled();
    expect(element().textContent).toContain('número entero válido');
  });

  it('render_GroupStage_ShowsStageInSpanish', () => {
    expect(element().textContent).toContain('Fase de grupos');
    expect(element().textContent).not.toContain('Group');
  });

  it('submit_InvalidAfterApiError_ShowsOnlyValidationMessage', async () => {
    fixture.componentRef.setInput('error', 'El partido no existe.');
    await render();
    expect(element().textContent).toContain('El partido no existe.');
    type('homeGoals', '');

    element().querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await render();

    expect(element().textContent).toContain('Los goles son obligatorios.');
    expect(element().textContent).not.toContain('El partido no existe.');
  });

  it('submit_BothGoalsEmpty_ShowsRequiredMessageOnce', async () => {
    type('homeGoals', '');
    type('awayGoals', '');

    element().querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await render();

    expect(element().textContent?.split('Los goles son obligatorios.').length).toBe(2);
  });
});
