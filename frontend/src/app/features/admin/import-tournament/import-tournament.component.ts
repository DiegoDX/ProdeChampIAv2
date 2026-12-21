import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { httpErrorMessage } from '../../../shared/http-error-message';
import { ImportTournamentResponse, ImportValidationError } from '../tournament-import.models';
import { TournamentImportService } from '../tournament-import.service';
import { ImportErrorLocationPipe } from './import-error-location.pipe';

const INVALID_FILE_MESSAGE =
  'El archivo no se puede leer como un torneo en formato JSON. Revísalo y vuelve a elegirlo.';

// El API responde 400 sin lista de errores cuando un dato es de otro tipo (ej. un número como nombre).
const UNREADABLE_DATA_MESSAGE =
  'El archivo tiene algún dato con un tipo incorrecto (por ejemplo, un número donde va un texto). ' +
  'No se guardó nada.';

// Importación de un torneo desde un archivo JSON. Aquí solo se comprueba que el archivo sea un objeto
// JSON; las reglas del torneo las valida el backend.
@Component({
  selector: 'app-import-tournament',
  imports: [RouterLink, ImportErrorLocationPipe],
  templateUrl: './import-tournament.component.html',
  styleUrl: './import-tournament.component.css',
})
export class ImportTournamentComponent {
  private readonly importService = inject(TournamentImportService);

  protected readonly fileName = signal<string | null>(null);
  protected readonly sending = signal(false);
  protected readonly imported = signal<ImportTournamentResponse | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly validationErrors = signal<ImportValidationError[]>([]);

  private readonly content = signal<Record<string, unknown> | null>(null);
  private selectedFile: File | null = null;

  protected readonly preview = computed(() => {
    const content = this.content();
    if (!content) {
      return null;
    }
    const { name, teams, matches } = content;
    return {
      name: typeof name === 'string' && name.trim() ? name : 'Sin nombre',
      teams: countLabel(teams, 'equipo'),
      matches: countLabel(matches, 'partido'),
    };
  });

  // El backend no detecta torneos repetidos: tras el éxito no se puede reenviar el mismo archivo.
  protected readonly canImport = computed(
    () => this.content() !== null && !this.sending() && this.imported() === null,
  );

  // El navegador no avisa si se elige de nuevo el mismo archivo. Se limpia la selección para poder
  // recargarlo después de corregirlo, salvo si ya se importó.
  protected prepareSelection(input: HTMLInputElement): void {
    if (this.imported() === null) {
      input.value = '';
    }
  }

  protected async selectFile(input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    if (!file || this.sending()) {
      return;
    }

    this.selectedFile = file;
    this.fileName.set(null);
    this.content.set(null);
    this.imported.set(null);
    this.clearErrors();

    const content = await readJsonObject(file);
    // Mientras se leía pudo elegirse otro archivo: solo cuenta el último.
    if (this.selectedFile !== file) {
      return;
    }
    this.fileName.set(file.name);
    this.content.set(content);
    if (!content) {
      this.error.set(INVALID_FILE_MESSAGE);
    }
  }

  protected importTournament(): void {
    const content = this.content();
    if (!content || !this.canImport()) {
      return;
    }

    this.sending.set(true);
    this.clearErrors();
    this.importService.importTournament(content).subscribe({
      next: (response) => {
        this.imported.set(response);
        this.sending.set(false);
      },
      error: (error: unknown) => {
        this.showError(error);
        this.sending.set(false);
      },
    });
  }

  private showError(error: unknown): void {
    const validationErrors = toValidationErrors(error);
    const isUnreadable =
      error instanceof HttpErrorResponse && error.status === 400 && validationErrors.length === 0;

    this.validationErrors.set(validationErrors);
    this.error.set(isUnreadable ? UNREADABLE_DATA_MESSAGE : httpErrorMessage(error));
  }

  private clearErrors(): void {
    this.error.set(null);
    this.validationErrors.set([]);
  }
}

// Contenido del archivo, o null si no se puede leer o no es un objeto JSON.
async function readJsonObject(file: File): Promise<Record<string, unknown> | null> {
  try {
    const content: unknown = JSON.parse(await file.text());
    return typeof content === 'object' && content !== null && !Array.isArray(content)
      ? (content as Record<string, unknown>)
      : null;
  } catch {
    return null;
  }
}

function countLabel(list: unknown, noun: string): string {
  const count = Array.isArray(list) ? list.length : 0;
  return `${count} ${noun}${count === 1 ? '' : 's'}`;
}

// Un elemento por mensaje: un mismo campo puede tener varios.
function toValidationErrors(error: unknown): ImportValidationError[] {
  if (!(error instanceof HttpErrorResponse)) {
    return [];
  }
  const errors = (error.error as { errors?: Record<string, string[]> } | null)?.errors ?? {};
  return Object.entries(errors).flatMap(([key, messages]) =>
    messages.map((message) => ({ key, message })),
  );
}
