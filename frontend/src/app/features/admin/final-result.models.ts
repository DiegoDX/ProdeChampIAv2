// Interfaces que reflejan los DTO del backend (Prode.Application.Results.FinalResultContracts).
export interface SetFinalResultRequest {
  championTeamId: number;
  topScorerNames: string[];
}

export interface WrittenTopScorerDto {
  name: string;
  count: number;
}

export interface FinalResultDto {
  championTeamId: number | null;
  topScorerNames: string[];
  writtenTopScorers: WrittenTopScorerDto[];
}
