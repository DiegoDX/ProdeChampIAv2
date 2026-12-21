import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { TournamentDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { AdminHomeComponent } from './admin-home.component';

const tournaments: TournamentDto[] = [
  { id: 1, name: 'Mundial 2026', status: 'Upcoming' },
  { id: 2, name: 'Copa América 2024', status: 'Finished' },
];

describe('AdminHomeComponent links to results', () => {
  // También los torneos finalizados: sus resultados se pueden corregir.
  it.each(tournaments)('render_Tournament_LinksToItsResults ($name)', async ({ id, name }) => {
    await TestBed.configureTestingModule({
      imports: [AdminHomeComponent],
      providers: [
        provideRouter([]),
        { provide: TournamentService, useValue: { getTournaments: () => of(tournaments) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(AdminHomeComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const link = (fixture.nativeElement as HTMLElement).querySelector(
      `a[href="/admin/tournaments/${id}/results"]`,
    );

    expect(link).not.toBeNull();
    // El enlace está en el elemento de la lista de su propio torneo.
    expect(link!.closest('li')?.textContent).toContain(name);
  });
});
