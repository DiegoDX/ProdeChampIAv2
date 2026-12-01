// Interfaz que refleja RankingEntryDto del backend (Prode.Application.Rankings.RankingContracts).
export interface RankingEntryDto {
  // Posición ya calculada por el backend; los empatados comparten posición (1, 1, 3).
  position: number;
  userId: number;
  displayName: string;
  totalPoints: number;
  exactHits: number;
  outcomeHits: number;
}
