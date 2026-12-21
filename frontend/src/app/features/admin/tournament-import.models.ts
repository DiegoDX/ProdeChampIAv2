// Interfaces que reflejan los DTO del backend (Prode.Application.Tournaments.TournamentContracts).
export interface ImportTournamentResponse {
  id: number;
  name: string;
  teamsCount: number;
  matchesCount: number;
}

// Un mensaje de la respuesta 400, con la clave del API que indica dónde está (ej. "teams[0].code").
export interface ImportValidationError {
  key: string;
  message: string;
}
