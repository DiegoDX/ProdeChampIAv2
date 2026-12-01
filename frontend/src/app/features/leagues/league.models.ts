// Interfaces que reflejan los DTO de ligas del backend (Prode.Application.Leagues.LeagueContracts).

export interface CreateLeagueRequest {
  name: string;
  tournamentId: number;
}

export interface JoinLeagueRequest {
  inviteCode: string;
}

export interface LeagueDto {
  id: number;
  name: string;
  inviteCode: string;
  tournamentId: number;
  ownerUserId: number;
  membersCount: number;
}

export interface LeagueMemberDto {
  userId: number;
  displayName: string;
  // Fecha en UTC, en formato ISO 8601.
  joinedAtUtc: string;
}

export interface LeagueDetailDto {
  id: number;
  name: string;
  inviteCode: string;
  tournamentId: number;
  ownerUserId: number;
  members: LeagueMemberDto[];
}
