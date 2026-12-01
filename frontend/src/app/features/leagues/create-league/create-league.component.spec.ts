import type { Mock } from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { TournamentDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { LeagueDto } from '../league.models';
import { LeagueService } from '../league.service';
import { CreateLeagueComponent } from './create-league.component';

const NAME_REQUIRED = 'El nombre de la liga es obligatorio.';
const NAME_LENGTH = 'El nombre de la liga debe tener entre 3 y 50 caracteres.';
const TOURNAMENT_REQUIRED = 'El torneo es obligatorio.';

const tournaments: TournamentDto[] = [
  { id: 1, name: 'Mundial 2026', status: 'Upcoming' },
  { id: 2, name: 'Copa América 2028', status: 'Upcoming' },
];

const created: LeagueDto = {
  id: 3,
  name: 'Los del barrio',
  inviteCode: 'QWER5678',
  tournamentId: 2,
  ownerUserId: 7,
  membersCount: 1,
};

describe('CreateLeagueComponent', () => {
  let fixture: ComponentFixture<CreateLeagueComponent>;
  let component: CreateLeagueComponent;
  let tournaments$: Subject<TournamentDto[]>;
  let created$: Subject<LeagueDto>;
  let createLeague: Mock;
  let writeText: Mock;

  beforeEach(async () => {
    tournaments$ = new Subject<TournamentDto[]>();
    created$ = new Subject<LeagueDto>();
    createLeague = vi.fn(() => created$.asObservable());
    writeText = vi.fn(() => Promise.resolve());
    // jsdom no trae portapapeles: se reemplaza por un doble.
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });

    await TestBed.configureTestingModule({
      imports: [CreateLeagueComponent],
      providers: [
        provideRouter([]),
        {
          provide: TournamentService,
          useValue: { getTournaments: () => tournaments$.asObservable() },
        },
        { provide: LeagueService, useValue: { createLeague } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CreateLeagueComponent);
    component = fixture.componentInstance;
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

  function submitButton(): HTMLButtonElement | null {
    return element().querySelector('button[type="submit"]');
  }

  function buttonWithText(label: string): HTMLButtonElement | undefined {
    return Array.from(element().querySelectorAll('button')).find((b) =>
      (b.textContent ?? '').includes(label),
    );
  }

  async function loadTournaments(): Promise<void> {
    tournaments$.next(tournaments);
    tournaments$.complete();
    await render();
  }

  async function createSuccessfully(): Promise<void> {
    await loadTournaments();
    component.form.setValue({ name: 'Los del barrio', tournamentId: 2 });
    component.submit();
    created$.next(created);
    created$.complete();
    await render();
  }

  describe('tournaments', () => {
    it('render_WhileLoadingTournaments_ShowsLoadingMessage', () => {
      expect(text()).toContain('Cargando torneos…');
    });

    it('render_TournamentsLoaded_ListsThemAsOptions', async () => {
      await loadTournaments();

      const options = Array.from(element().querySelectorAll('select option')).map((o) =>
        (o.textContent ?? '').trim(),
      );
      expect(options).toContain('Mundial 2026');
      expect(options).toContain('Copa América 2028');
      expect(text()).not.toContain('Cargando torneos…');
    });

    it('render_TournamentsFail_ShowsErrorMessageInSpanish', async () => {
      tournaments$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(text()).toContain('No se pudo completar la solicitud. Intenta de nuevo.');
      expect(text()).not.toContain('Cargando torneos…');
    });

    it('render_NoTournaments_ShowsEmptyMessage', async () => {
      tournaments$.next([]);
      await render();

      expect(text()).toContain('No hay torneos disponibles.');
    });
  });

  describe('validation', () => {
    beforeEach(async () => {
      await loadTournaments();
    });

    it('render_Initially_ShowsNoErrorMessages', () => {
      expect(text()).toContain('Mundial 2026');
      expect(text()).not.toContain('obligatorio');
      expect(text()).not.toContain('caracteres');
    });

    it('submit_EmptyForm_ShowsRequiredMessagesInSpanishAndDoesNotCreate', async () => {
      component.submit();
      await render();

      expect(text()).toContain(NAME_REQUIRED);
      expect(text()).toContain(TOURNAMENT_REQUIRED);
      expect(createLeague).not.toHaveBeenCalled();
    });

    it('submit_WhitespaceOnlyName_ShowsRequiredMessage', async () => {
      component.form.setValue({ name: '    ', tournamentId: 1 });

      component.submit();
      await render();

      expect(text()).toContain(NAME_REQUIRED);
      expect(createLeague).not.toHaveBeenCalled();
    });

    // El backend recorta el nombre antes de medirlo: los espacios no cuentan para el mínimo.
    it.each([['ab'], ['  ab  '], ['a'.repeat(51)]])(
      'submit_NameOutOfLength_ShowsLengthMessageAndDoesNotCreate (%s)',
      async (name) => {
        component.form.setValue({ name, tournamentId: 1 });

        component.submit();
        await render();

        expect(text()).toContain(NAME_LENGTH);
        expect(createLeague).not.toHaveBeenCalled();
      },
    );

    it.each([['abc'], ['a'.repeat(50)]])('submit_NameAtLengthBoundary_Creates (%s)', (name) => {
      component.form.setValue({ name, tournamentId: 1 });

      component.submit();

      expect(createLeague).toHaveBeenCalledWith({ name, tournamentId: 1 });
    });

    it('submit_NameWithoutTournament_ShowsTournamentRequiredAndDoesNotCreate', async () => {
      component.form.setValue({ name: 'Los del barrio', tournamentId: null });

      component.submit();
      await render();

      expect(text()).toContain(TOURNAMENT_REQUIRED);
      expect(text()).not.toContain(NAME_REQUIRED);
      expect(createLeague).not.toHaveBeenCalled();
    });
  });

  describe('submit', () => {
    beforeEach(async () => {
      await loadTournaments();
    });

    it('submit_ValidForm_CreatesWithTrimmedNameAndTournament', () => {
      component.form.setValue({ name: '  Los del barrio  ', tournamentId: 2 });

      component.submit();

      expect(createLeague).toHaveBeenCalledWith({ name: 'Los del barrio', tournamentId: 2 });
    });

    it('submit_Pending_DisablesSubmitButtonAndIgnoresSecondSubmit', async () => {
      component.form.setValue({ name: 'Los del barrio', tournamentId: 2 });

      component.submit();
      component.submit();
      await render();

      expect(createLeague).toHaveBeenCalledTimes(1);
      expect(submitButton()?.disabled).toBe(true);
    });

    it('submit_Succeeds_ShowsInviteCode', async () => {
      await createSuccessfully();

      expect(component.createdLeague()).toEqual(created);
      expect(text()).toContain('QWER5678');
    });

    it('submit_ServerRejects_ShowsServerMessageAndNoCode', async () => {
      component.form.setValue({ name: 'Los del barrio', tournamentId: 2 });

      component.submit();
      created$.error(
        new HttpErrorResponse({ status: 404, error: { title: 'El torneo no existe.' } }),
      );
      await render();

      expect(text()).toContain('El torneo no existe.');
      expect(text()).not.toContain('QWER5678');
      expect(submitButton()?.disabled).toBe(false);
    });
  });

  describe('copy invite code', () => {
    it('copyInviteCode_AfterCreate_WritesCodeToClipboardAndConfirms', async () => {
      await createSuccessfully();

      await component.copyInviteCode();
      await render();

      expect(writeText).toHaveBeenCalledWith('QWER5678');
      expect(text()).toContain('Código copiado.');
    });

    it('copyButton_Clicked_WritesCodeToClipboard', async () => {
      await createSuccessfully();

      const button = buttonWithText('Copiar');
      expect(button).toBeDefined();
      button!.click();
      await fixture.whenStable();

      expect(writeText).toHaveBeenCalledWith('QWER5678');
    });

    it('copyInviteCode_ClipboardFails_ShowsErrorInSpanish', async () => {
      writeText.mockRejectedValue(new Error('denegado'));
      await createSuccessfully();

      await component.copyInviteCode();
      await render();

      expect(text()).toContain('No se pudo copiar el código.');
      expect(text()).not.toContain('Código copiado.');
    });
  });
});
