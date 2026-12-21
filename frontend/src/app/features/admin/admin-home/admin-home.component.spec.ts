import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { TournamentDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { AdminHomeComponent } from './admin-home.component';

const LOADING = 'Cargando torneos…';
const EMPTY = 'No hay torneos disponibles.';
const GENERIC_ERROR = 'No se pudo completar la solicitud. Intenta de nuevo.';

const tournaments: TournamentDto[] = [
  { id: 1, name: 'Mundial 2026', status: 'Upcoming' },
  { id: 2, name: 'Copa América 2024', status: 'Finished' },
];

describe('AdminHomeComponent', () => {
  let fixture: ComponentFixture<AdminHomeComponent>;
  let tournaments$: Subject<TournamentDto[]>;

  beforeEach(async () => {
    tournaments$ = new Subject<TournamentDto[]>();
    await TestBed.configureTestingModule({
      imports: [AdminHomeComponent],
      providers: [
        provideRouter([]),
        {
          provide: TournamentService,
          useValue: { getTournaments: () => tournaments$.asObservable() },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(AdminHomeComponent);
    await render();
  });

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

  function alertText(): string | undefined {
    return element().querySelector('[role="alert"]')?.textContent?.trim();
  }

  it('render_WhileLoading_ShowsOnlyLoadingMessage', () => {
    expect(text()).toContain(LOADING);
    expect(text()).not.toContain(EMPTY);
    expect(alertText()).toBeUndefined();
  });

  // A diferencia de "Crear liga", el administrador ve también los torneos finalizados.
  it('render_WithTournaments_ShowsAllNamesIncludingFinished', async () => {
    tournaments$.next(tournaments);
    await render();

    expect(text()).toContain('Mundial 2026');
    expect(text()).toContain('Copa América 2024');
    expect(text()).not.toContain(LOADING);
    expect(text()).not.toContain(EMPTY);
  });

  it('render_NoTournaments_ShowsEmptyMessage', async () => {
    tournaments$.next([]);
    await render();

    expect(text()).toContain(EMPTY);
    expect(text()).not.toContain(LOADING);
    expect(alertText()).toBeUndefined();
  });

  // Un error no debe confundirse con una lista vacía.
  it('render_ServerUnreachable_ShowsGenericErrorInSpanish', async () => {
    tournaments$.error(new HttpErrorResponse({ status: 0 }));
    await render();

    expect(alertText()).toBe(GENERIC_ERROR);
    expect(text()).not.toContain(LOADING);
    expect(text()).not.toContain(EMPTY);
  });

  it('render_ServerRejects_ShowsServerMessage', async () => {
    tournaments$.error(
      new HttpErrorResponse({ status: 500, error: { title: 'Ocurrió un error inesperado.' } }),
    );
    await render();

    expect(alertText()).toBe('Ocurrió un error inesperado.');
    expect(text()).not.toContain(LOADING);
  });

  it('render_Loaded_LinksBackToMyLeagues', async () => {
    tournaments$.next(tournaments);
    await render();

    const link = Array.from(element().querySelectorAll('a')).find((a) =>
      (a.textContent ?? '').includes('Mis ligas'),
    );
    expect(link?.getAttribute('href')).toBe('/');
  });
});
