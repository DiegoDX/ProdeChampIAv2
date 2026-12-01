import type { Mock, MockInstance } from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { LeagueDto } from '../league.models';
import { LeagueService } from '../league.service';
import { JoinLeagueComponent } from './join-league.component';

const CODE_REQUIRED = 'El código de invitación es obligatorio.';

const joined: LeagueDto = {
  id: 3,
  name: 'Los del barrio',
  inviteCode: 'QWER5678',
  tournamentId: 2,
  ownerUserId: 7,
  membersCount: 2,
};

describe('JoinLeagueComponent', () => {
  let fixture: ComponentFixture<JoinLeagueComponent>;
  let component: JoinLeagueComponent;
  let joined$: Subject<LeagueDto>;
  let joinLeague: Mock;
  let router: Router;
  let navigateByUrl: MockInstance<Router['navigateByUrl']>;

  beforeEach(async () => {
    joined$ = new Subject<LeagueDto>();
    joinLeague = vi.fn(() => joined$.asObservable());
    await TestBed.configureTestingModule({
      imports: [JoinLeagueComponent],
      providers: [provideRouter([]), { provide: LeagueService, useValue: { joinLeague } }],
    }).compileComponents();

    router = TestBed.inject(Router);
    navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(JoinLeagueComponent);
    component = fixture.componentInstance;
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  function submitButton(): HTMLButtonElement | null {
    return (fixture.nativeElement as HTMLElement).querySelector('button[type="submit"]');
  }

  function navigatedUrls(): string[] {
    return navigateByUrl.mock.calls.map(([url]) =>
      typeof url === 'string' ? url : router.serializeUrl(url as UrlTree),
    );
  }

  describe('validation', () => {
    it('render_Initially_ShowsNoErrorMessages', () => {
      expect(submitButton()).not.toBeNull();
      expect(text()).not.toContain(CODE_REQUIRED);
    });

    it('submit_EmptyCode_ShowsRequiredMessageInSpanishAndDoesNotJoin', async () => {
      component.submit();
      await render();

      expect(text()).toContain(CODE_REQUIRED);
      expect(joinLeague).not.toHaveBeenCalled();
    });

    it('submit_WhitespaceOnlyCode_ShowsRequiredMessageAndDoesNotJoin', async () => {
      component.form.setValue({ inviteCode: '   ' });

      component.submit();
      await render();

      expect(text()).toContain(CODE_REQUIRED);
      expect(joinLeague).not.toHaveBeenCalled();
    });
  });

  describe('submit', () => {
    it('submit_WithCode_JoinsWithTrimmedCode', () => {
      component.form.setValue({ inviteCode: '  QWER5678 ' });

      component.submit();

      expect(joinLeague).toHaveBeenCalledWith({ inviteCode: 'QWER5678' });
    });

    it('submit_JoinSucceeds_NavigatesToLeagueDetail', () => {
      component.form.setValue({ inviteCode: 'QWER5678' });

      component.submit();
      joined$.next(joined);
      joined$.complete();

      expect(navigatedUrls()).toEqual(['/leagues/3']);
    });

    it('submit_Pending_DisablesSubmitButtonAndIgnoresSecondSubmit', async () => {
      component.form.setValue({ inviteCode: 'QWER5678' });

      component.submit();
      component.submit();
      await render();

      expect(joinLeague).toHaveBeenCalledTimes(1);
      expect(submitButton()?.disabled).toBe(true);
    });

    it('submit_UnknownCode_ShowsServerMessageAndStaysOnPage', async () => {
      component.form.setValue({ inviteCode: 'NOEXISTE' });

      component.submit();
      joined$.error(
        new HttpErrorResponse({
          status: 404,
          error: { title: 'No existe ninguna liga con ese código de invitación.' },
        }),
      );
      await render();

      expect(text()).toContain('No existe ninguna liga con ese código de invitación.');
      expect(navigateByUrl).not.toHaveBeenCalled();
      expect(submitButton()?.disabled).toBe(false);
    });

    it('submit_AlreadyMember_ShowsServerMessage', async () => {
      component.form.setValue({ inviteCode: 'QWER5678' });

      component.submit();
      joined$.error(
        new HttpErrorResponse({ status: 409, error: { title: 'Ya eres miembro de esta liga.' } }),
      );
      await render();

      expect(text()).toContain('Ya eres miembro de esta liga.');
    });

    it('submit_ServerUnreachable_ShowsGenericMessage', async () => {
      component.form.setValue({ inviteCode: 'QWER5678' });

      component.submit();
      joined$.error(new HttpErrorResponse({ status: 0 }));
      await render();

      expect(text()).toContain('No se pudo completar la solicitud. Intenta de nuevo.');
    });
  });
});
