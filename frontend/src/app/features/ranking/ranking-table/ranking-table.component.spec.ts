import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RankingEntryDto } from '../ranking.models';
import { RankingTableComponent } from './ranking-table.component';

// Empate en el primer puesto: el backend ya devuelve las posiciones compartidas (1, 1, 3).
const ranking: RankingEntryDto[] = [
  { position: 1, userId: 7, displayName: 'Ana', totalPoints: 13, exactHits: 2, outcomeHits: 1 },
  { position: 1, userId: 8, displayName: 'Beto', totalPoints: 13, exactHits: 2, outcomeHits: 1 },
  { position: 3, userId: 9, displayName: 'Caro', totalPoints: 3, exactHits: 0, outcomeHits: 1 },
];

describe('RankingTableComponent', () => {
  let fixture: ComponentFixture<RankingTableComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RankingTableComponent],
    }).compileComponents();
    fixture = TestBed.createComponent(RankingTableComponent);
  });

  async function render(entries: RankingEntryDto[], currentUserId: number | null): Promise<void> {
    fixture.componentRef.setInput('entries', entries);
    fixture.componentRef.setInput('currentUserId', currentUserId);
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function rows(): HTMLTableRowElement[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr'));
  }

  function cells(row: HTMLTableRowElement): string[] {
    return Array.from(row.querySelectorAll('td')).map((td) => (td.textContent ?? '').trim());
  }

  it('render_WithEntries_ShowsPositionNamePointsExactAndOutcomeHitsInOrder', async () => {
    await render(ranking, 9);

    expect(rows().map(cells)).toEqual([
      ['1', 'Ana', '13', '2', '1'],
      ['1', 'Beto', '13', '2', '1'],
      ['3', 'Caro', '3', '0', '1'],
    ]);
  });

  it('render_CurrentUserInRanking_HighlightsOnlyThatRow', async () => {
    await render(ranking, 8);

    const highlighted = rows().map((r) => r.classList.contains('current-user'));
    expect(highlighted).toEqual([false, true, false]);
  });

  it('render_CurrentUserLast_HighlightsLastRow', async () => {
    await render(ranking, 9);

    expect(rows()[2]?.classList.contains('current-user')).toBe(true);
    expect(rows()[0]?.classList.contains('current-user')).toBe(false);
  });

  it('render_NoCurrentUser_HighlightsNoRow', async () => {
    await render(ranking, null);

    expect(rows()).toHaveLength(3);
    expect(rows().some((r) => r.classList.contains('current-user'))).toBe(false);
  });
});
