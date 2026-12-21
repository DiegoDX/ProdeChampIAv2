import {
  Component,
  ElementRef,
  OnInit,
  afterRenderEffect,
  inject,
  input,
  numberAttribute,
  signal,
  viewChild,
} from '@angular/core';
import {
  FormArray,
  FormBuilder,
  FormControl,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatchDto, TeamDto } from '../../../core/tournaments/tournament.models';
import { TournamentService } from '../../../core/tournaments/tournament.service';
import { httpErrorMessage } from '../../../shared/http-error-message';
import { FinalResultDto, WrittenTopScorerDto } from '../final-result.models';
import { FinalResultService } from '../final-result.service';

// Carga y corrección del campeón y los goleadores de un torneo. El id llega del parámetro de ruta
// `/admin/tournaments/:id/final-result` por enlace de inputs del router (withComponentInputBinding).
@Component({
  selector: 'app-final-result',
  imports: [RouterLink, ReactiveFormsModule],
  templateUrl: './final-result.component.html',
  styleUrl: './final-result.component.css',
})
export class FinalResultComponent implements OnInit {
  private readonly tournamentService = inject(TournamentService);
  private readonly finalResultService = inject(FinalResultService);
  private readonly formBuilder = inject(FormBuilder);

  readonly id = input.required<number, unknown>({ transform: numberAttribute });

  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly teams = signal<TeamDto[]>([]);
  protected readonly scorers = signal<WrittenTopScorerDto[]>([]);

  protected readonly step = signal<'editing' | 'confirming' | 'saving'>('editing');
  protected readonly submitted = signal(false);
  protected readonly saved = signal(false);
  protected readonly saveError = signal<string | null>(null);

  protected readonly form = this.formBuilder.group({
    championTeamId: [null as number | null, Validators.required],
    // Una casilla por nombre, en el mismo orden que `scorers`.
    acceptedScorers: new FormArray<FormControl<boolean>>([]),
  });

  private readonly confirmation = viewChild<ElementRef<HTMLElement>>('confirmation');
  private readonly saveButton = viewChild<ElementRef<HTMLElement>>('saveButton');

  constructor() {
    // La confirmación reemplaza al botón "Guardar" (y al revés). Sin mover el foco, quien usa teclado o
    // lector de pantalla lo perdería y no se enteraría del cambio.
    let previousStep = this.step();
    afterRenderEffect(() => {
      const step = this.step();
      if (step === previousStep) {
        return;
      }
      previousStep = step;
      const target = step === 'confirming' ? this.confirmation() : this.saveButton();
      target?.nativeElement.focus();
    });
  }

  ngOnInit(): void {
    forkJoin({
      matches: this.tournamentService.getMatches(this.id()),
      result: this.finalResultService.getFinalResult(this.id()),
    }).subscribe({
      next: ({ matches, result }) => {
        this.teams.set(uniqueTeams(matches));
        this.showResult(result);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.loadError.set(httpErrorMessage(error));
        this.loading.set(false);
      },
    });
  }

  // Guardar finaliza el torneo: primero pide confirmación. La selección se bloquea hasta terminar,
  // para que se envíe exactamente lo que se confirmó.
  protected askConfirmation(): void {
    if (this.step() !== 'editing') {
      return;
    }
    this.submitted.set(true);
    if (this.form.invalid) {
      return;
    }
    this.saveError.set(null);
    this.saved.set(false);
    this.step.set('confirming');
    this.form.disable();
  }

  protected backToEditing(): void {
    this.step.set('editing');
    this.form.enable();
  }

  protected save(): void {
    if (this.step() !== 'confirming') {
      return;
    }
    this.step.set('saving');

    const { championTeamId, acceptedScorers } = this.form.getRawValue();
    const topScorerNames = this.scorers()
      .filter((_, index) => acceptedScorers[index])
      .map((scorer) => scorer.name);

    this.finalResultService
      .setFinalResult(this.id(), { championTeamId: championTeamId!, topScorerNames })
      .subscribe({
        next: (result) => {
          this.showResult(result);
          this.saved.set(true);
          this.backToEditing();
        },
        error: (error: unknown) => {
          this.saveError.set(httpErrorMessage(error));
          this.backToEditing();
        },
      });
  }

  private showResult(result: FinalResultDto): void {
    // El API compara los nombres sin distinguir mayúsculas.
    const accepted = new Set(result.topScorerNames.map(normalizeName));
    const written = new Set(result.writtenTopScorers.map((scorer) => normalizeName(scorer.name)));
    // Un nombre aceptado que nadie escribió (cargado fuera de la app) también se muestra: si no, se
    // perdería sin aviso al corregir el resultado.
    const unwritten = result.topScorerNames
      .filter((name) => !written.has(normalizeName(name)))
      .map((name) => ({ name, count: 0 }));
    const scorers = [...result.writtenTopScorers, ...unwritten];

    this.scorers.set(scorers);
    this.form.setControl(
      'acceptedScorers',
      new FormArray(
        scorers.map((scorer) => this.createCheckbox(accepted.has(normalizeName(scorer.name)))),
      ),
    );
    this.form.controls.championTeamId.setValue(result.championTeamId);
    this.form.markAsPristine();
    this.submitted.set(false);
  }

  private createCheckbox(checked: boolean): FormControl<boolean> {
    return this.formBuilder.nonNullable.control(checked);
  }
}

function normalizeName(name: string): string {
  return name.trim().toUpperCase();
}

// Cada equipo una sola vez, aunque juegue varios partidos, en orden alfabético.
function uniqueTeams(matches: MatchDto[]): TeamDto[] {
  const teams = matches.flatMap((match) => [match.homeTeam, match.awayTeam]);
  return [...new Map(teams.map((team) => [team.id, team])).values()].sort((a, b) =>
    a.name.localeCompare(b.name, 'es'),
  );
}
