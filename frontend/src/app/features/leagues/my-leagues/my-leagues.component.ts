import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { httpErrorMessage } from '../../../shared/http-error-message';
import { LeagueDto } from '../league.models';
import { LeagueService } from '../league.service';

// Pantalla de inicio: las ligas del usuario y el botón para cerrar sesión.
@Component({
  selector: 'app-my-leagues',
  imports: [RouterLink],
  templateUrl: './my-leagues.component.html',
  styleUrl: './my-leagues.component.css',
})
export class MyLeaguesComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly leagueService = inject(LeagueService);
  private readonly router = inject(Router);

  readonly currentUser = this.auth.currentUser;
  readonly leagues = signal<LeagueDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.leagueService.getMyLeagues().subscribe({
      next: (leagues) => {
        this.leagues.set(leagues);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.error.set(httpErrorMessage(error));
        this.loading.set(false);
      },
    });
  }

  logout(): void {
    this.auth.logout();
    void this.router.navigateByUrl('/login');
  }
}
