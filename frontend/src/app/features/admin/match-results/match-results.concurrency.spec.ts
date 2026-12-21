import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of } from 'rxjs';
import { CLOCK } from '../../../core/clock/clock';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { MatchResultService } from '../match-result.service';
import { MatchResultsComponent } from './match-results.component';

function finishedMatch(id: number, kickoffUtc: string): MatchDto {
  return {
    id,
    homeTeam: { id: id * 10, name: `Local ${id}`, code: 'LOC' },
    awayTeam: { id: id * 10 + 1, name: `Visita ${id}`, code: 'VIS' },
    kickoffUtc,
    stage: 'Grupo A',
    status: 'Finished',
    homeGoals: 1,
    awayGoals: 0,
  };
}

// Orden de la lista y guardados simultáneos, que no cubre match-results.component.spec.ts.
describe('MatchResultsComponent with several matches', () => {
  const older = finishedMatch(1, '2026-06-11T19:00:00Z');
  const newer = finishedMatch(2, '2026-06-12T19:00:00Z');

  async function start() {
    const responses = new Map([older, newer].map((m) => [m.id, new Subject<MatchDto>()]));
    TestBed.configureTestingModule({
      imports: [MatchResultsComponent],
      providers: [
        provideRouter([]),
        { provide: CLOCK, useValue: { now: () => new Date('2026-06-13T00:00:00Z') } },
        { provide: TournamentService, useValue: { getMatches: () => of([older, newer]) } },
        {
          provide: MatchResultService,
          useValue: { setResult: (matchId: number) => responses.get(matchId)! },
        },
      ],
    });
    const fixture = TestBed.createComponent(MatchResultsComponent);
    fixture.componentRef.setInput('id', '5');
    const render = async () => {
      fixture.detectChanges();
      await fixture.whenStable();
    };
    await render();
    const forms = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('form'));
    const buttons = forms.map((f) => f.querySelector<HTMLButtonElement>('button')!);
    return { responses, render, forms, buttons };
  }

  it('render_SeveralStarted_ShowsMostRecentFirst', async () => {
    const { forms } = await start();

    expect(forms[0].textContent).toContain('Local 2');
    expect(forms[1].textContent).toContain('Local 1');
  });

  it('save_TwoMatchesAtOnce_KeepsEachStateSeparate', async () => {
    const { responses, render, forms, buttons } = await start();
    buttons[0].click();
    buttons[1].click();
    await render();
    expect(buttons.map((b) => b.disabled)).toEqual([true, true]);

    responses.get(newer.id)!.next({ ...newer });
    await render();

    expect(buttons.map((b) => b.disabled)).toEqual([false, true]);
    expect(forms[0].querySelector('[role="status"]')).not.toBeNull();
    expect(forms[1].querySelector('[role="status"]')).toBeNull();
  });
});
