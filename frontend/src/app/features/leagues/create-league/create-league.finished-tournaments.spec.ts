import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { TournamentDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { LeagueService } from '../league.service';
import { CreateLeagueComponent } from './create-league.component';

// El backend rechaza crear una liga para un torneo finalizado: la pantalla ni lo ofrece.
describe('CreateLeagueComponent with finished tournaments', () => {
  async function renderWith(
    tournaments: TournamentDto[],
  ): Promise<ComponentFixture<CreateLeagueComponent>> {
    await TestBed.configureTestingModule({
      imports: [CreateLeagueComponent],
      providers: [
        provideRouter([]),
        { provide: TournamentService, useValue: { getTournaments: () => of(tournaments) } },
        { provide: LeagueService, useValue: { createLeague: vi.fn() } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(CreateLeagueComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    return fixture;
  }

  function optionTexts(fixture: ComponentFixture<CreateLeagueComponent>): string[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('select option')).map(
      (o) => (o.textContent ?? '').trim(),
    );
  }

  it('render_FinishedTournament_IsNotOffered', async () => {
    const fixture = await renderWith([
      { id: 1, name: 'Mundial 2022', status: 'Finished' },
      { id: 2, name: 'Mundial 2026', status: 'InProgress' },
      { id: 3, name: 'Copa América 2028', status: 'Upcoming' },
    ]);

    const options = optionTexts(fixture);
    expect(options).toContain('Mundial 2026');
    expect(options).toContain('Copa América 2028');
    expect(options).not.toContain('Mundial 2022');
  });

  it('render_OnlyFinishedTournaments_ShowsEmptyMessage', async () => {
    const fixture = await renderWith([{ id: 1, name: 'Mundial 2022', status: 'Finished' }]);

    expect((fixture.nativeElement as HTMLElement).textContent).toContain(
      'No hay torneos disponibles.',
    );
  });
});
