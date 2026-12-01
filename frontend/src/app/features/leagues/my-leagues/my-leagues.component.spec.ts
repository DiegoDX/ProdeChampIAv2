import type { Mock, MockInstance } from 'vitest';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { UserDto } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import { LeagueDto } from '../league.models';
import { LeagueService } from '../league.service';
import { MyLeaguesComponent } from './my-leagues.component';

const user: UserDto = { id: 7, email: 'ana@prode.test', displayName: 'Ana', isAdmin: false };
const league: LeagueDto = {
  id: 1,
  name: 'Los del barrio',
  inviteCode: 'ABCD2345',
  tournamentId: 1,
  ownerUserId: 7,
  membersCount: 4,
};

describe('MyLeaguesComponent', () => {
  let fixture: ComponentFixture<MyLeaguesComponent>;
  let leagues$: Subject<LeagueDto[]>;
  let logout: Mock;
  let navigateByUrl: MockInstance<Router['navigateByUrl']>;

  beforeEach(async () => {
    leagues$ = new Subject<LeagueDto[]>();
    logout = vi.fn();
    await TestBed.configureTestingModule({
      imports: [MyLeaguesComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { currentUser: signal(user).asReadonly(), logout } },
        { provide: LeagueService, useValue: { getMyLeagues: () => leagues$.asObservable() } },
      ],
    }).compileComponents();

    navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(MyLeaguesComponent);
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  it('render_WhileLoading_ShowsLoadingMessage', () => {
    expect(text()).toContain('Cargando tus ligas…');
  });

  it('render_WithLeagues_ShowsNameMembersAndInviteCode', async () => {
    leagues$.next([league]);
    await render();

    expect(text()).not.toContain('Cargando');
    expect(text()).toContain('Los del barrio');
    expect(text()).toContain('4 miembros');
    expect(text()).toContain('ABCD2345');
  });

  it('render_NoLeagues_ShowsEmptyMessage', async () => {
    leagues$.next([]);
    await render();

    expect(text()).toContain('Todavía no participas en ninguna liga.');
  });

  it('render_LoadFails_ShowsErrorMessageInSpanish', async () => {
    leagues$.error(new HttpErrorResponse({ status: 0 }));
    await render();

    expect(text()).not.toContain('Cargando');
    expect(text()).toContain('No se pudo completar la solicitud. Intenta de nuevo.');
  });

  it('render_Always_GreetsCurrentUser', () => {
    expect(text()).toContain('Hola, Ana');
  });

  it('logout_Clicked_ClosesSessionAndGoesToLogin', () => {
    const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>(
      'button[type="button"]',
    );

    button!.click();

    expect(logout).toHaveBeenCalledTimes(1);
    expect(navigateByUrl).toHaveBeenCalledWith('/login');
  });
});
