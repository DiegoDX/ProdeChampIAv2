import { Component, OnInit, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CurrentTime } from '../../../core/clock/current-time';
import { MatchDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { httpErrorMessage } from '../../../shared/http-error-message';
import { MatchResultFormComponent } from '../match-result-form/match-result-form.component';
import { SetMatchResultRequest } from '../match-result.models';
import { MatchResultService } from '../match-result.service';

// Estado del último guardado de un partido.
interface SaveState {
  status: 'saving' | 'saved' | 'failed';
  error: string | null;
}

// Carga y corrección de los resultados de un torneo. El id llega del parámetro de ruta
// `/admin/tournaments/:id/results` por enlace de inputs del router (withComponentInputBinding).
@Component({
  selector: 'app-match-results',
  imports: [RouterLink, MatchResultFormComponent],
  templateUrl: './match-results.component.html',
  styleUrl: './match-results.component.css',
})
export class MatchResultsComponent implements OnInit {
  private readonly tournamentService = inject(TournamentService);
  private readonly matchResultService = inject(MatchResultService);
  private readonly currentTime = inject(CurrentTime);

  readonly id = input.required<number, unknown>({ transform: numberAttribute });

  private readonly matches = signal<MatchDto[]>([]);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  // Un estado por partido: se pueden guardar varios a la vez sin que se pisen.
  protected readonly saveStates = signal<ReadonlyMap<number, SaveState>>(new Map());

  // Partidos comenzados, del más reciente al más antiguo. Usa la hora reactiva para que un partido
  // aparezca solo si empieza con la pantalla abierta.
  protected readonly startedMatches = computed(() => {
    const now = this.currentTime.now().getTime();
    return this.matches()
      .filter((match) => now >= Date.parse(match.kickoffUtc))
      .sort((a, b) => Date.parse(b.kickoffUtc) - Date.parse(a.kickoffUtc));
  });

  ngOnInit(): void {
    this.tournamentService.getMatches(this.id()).subscribe({
      next: (matches) => {
        this.matches.set(matches);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.loadError.set(httpErrorMessage(error));
        this.loading.set(false);
      },
    });
  }

  protected saveResult(matchId: number, request: SetMatchResultRequest): void {
    this.setSaveState(matchId, { status: 'saving', error: null });
    this.matchResultService.setResult(matchId, request).subscribe({
      next: (updated) => {
        // Solo cambia el objeto de este partido: los demás formularios conservan lo escrito.
        this.matches.update((matches) => matches.map((m) => (m.id === matchId ? updated : m)));
        this.setSaveState(matchId, { status: 'saved', error: null });
      },
      error: (error: unknown) =>
        this.setSaveState(matchId, { status: 'failed', error: httpErrorMessage(error) }),
    });
  }

  private setSaveState(matchId: number, state: SaveState): void {
    this.saveStates.update((states) => new Map(states).set(matchId, state));
  }
}
