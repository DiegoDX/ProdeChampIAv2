import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { AdminHomeComponent } from './admin-home.component';

describe('AdminHomeComponent link to import', () => {
  it.each([
    ['with tournaments', [{ id: 1, name: 'Mundial 2026', status: 'Upcoming' }]],
    ['without tournaments', []],
  ])('render_%s_LinksToImportTournament', async (_case, tournaments) => {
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
    fixture.detectChanges();

    const link = (fixture.nativeElement as HTMLElement).querySelector(
      'a[href="/admin/tournaments/import"]',
    );

    expect(link?.textContent).toContain('Importar torneo');
  });
});
