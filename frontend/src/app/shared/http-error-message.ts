import { HttpErrorResponse } from '@angular/common/http';

export const GENERIC_ERROR_MESSAGE = 'No se pudo completar la solicitud. Intenta de nuevo.';

// Mensaje para mostrar al usuario: el título del ProblemDetails del backend (ya en español)
// o un mensaje genérico si no hay respuesta del servidor.
export function httpErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const title = (error.error as { title?: unknown } | null)?.title;
    if (typeof title === 'string' && title.trim().length > 0) {
      return title;
    }
  }
  return GENERIC_ERROR_MESSAGE;
}
