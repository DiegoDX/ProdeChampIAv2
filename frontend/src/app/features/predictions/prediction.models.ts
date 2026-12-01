import { MatchDto } from '../../core/tournaments/tournament.models';

// Interfaces que reflejan los DTO de pronósticos del backend (Prode.Application.Predictions.PredictionContracts).

export interface UpsertPredictionRequest {
  homeGoals: number;
  awayGoals: number;
}

export interface PredictionDto {
  id: number;
  leagueId: number;
  matchId: number;
  homeGoals: number;
  awayGoals: number;
}

// Pronóstico propio con los datos del partido.
export interface MyPredictionDto {
  id: number;
  match: MatchDto;
  homeGoals: number;
  awayGoals: number;
  // null mientras el partido no tiene resultado.
  points: number | null;
}

// Pronóstico de un miembro de la liga para un partido.
export interface MatchPredictionDto {
  userId: number;
  displayName: string;
  homeGoals: number;
  awayGoals: number;
  points: number | null;
}
