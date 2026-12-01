// Interfaces que reflejan los DTO de torneos del backend (Prode.Application.Tournaments.TournamentContracts).

export interface TournamentDto {
  id: number;
  name: string;
  status: string;
}

export interface TeamDto {
  id: number;
  name: string;
  code: string;
}

// "Scheduled" o "Finished" (MatchStatus del dominio).
export type MatchStatus = 'Scheduled' | 'Finished';

export interface MatchDto {
  id: number;
  homeTeam: TeamDto;
  awayTeam: TeamDto;
  // Fecha y hora de inicio en UTC, en formato ISO 8601 (termina en "Z").
  kickoffUtc: string;
  stage: string;
  status: MatchStatus;
  // Goles al final del tiempo reglamentario más la prórroga; null hasta que se carga el resultado.
  homeGoals: number | null;
  awayGoals: number | null;
}
