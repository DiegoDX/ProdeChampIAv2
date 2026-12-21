import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TournamentDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { httpErrorMessage } from '../../../shared/http-error-message';

// Pantalla inicial de la zona de administración: los torneos cargados, incluidos los finalizados.
@Component({
  selector: 'app-admin-home',
  imports: [RouterLink],
  templateUrl: './admin-home.component.html',
  styleUrl: './admin-home.component.css',
})
export class AdminHomeComponent implements OnInit {
  private readonly tournamentService = inject(TournamentService);

  readonly tournaments = signal<TournamentDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.tournamentService.getTournaments().subscribe({
      next: (tournaments) => {
        this.tournaments.set(tournaments);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.error.set(httpErrorMessage(error));
        this.loading.set(false);
      },
    });
  }
}
