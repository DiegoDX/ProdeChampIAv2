// Interfaz que refleja LeagueDto del backend (Prode.Application.Leagues.LeagueContracts).
export interface LeagueDto {
  id: number;
  name: string;
  inviteCode: string;
  tournamentId: number;
  ownerUserId: number;
  membersCount: number;
}
