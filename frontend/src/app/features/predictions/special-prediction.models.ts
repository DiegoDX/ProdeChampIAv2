// Interfaces que reflejan los DTO del pronóstico de campeón y goleador del backend
// (Prode.Application.SpecialPredictions.SpecialPredictionContracts).

export interface UpsertSpecialPredictionRequest {
  championTeamId: number;
  topScorerName: string;
}

export interface SpecialPredictionDto {
  id: number;
  leagueId: number;
  championTeamId: number;
  topScorerName: string;
  // null hasta que el administrador carga el resultado final del torneo.
  points: number | null;
}
