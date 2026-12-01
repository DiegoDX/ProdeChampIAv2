namespace Prode.Application.Leagues;

// Contratos de entrada y salida de los casos de uso de ligas.
// Los campos de entrada son anulables para poder validar cuerpos incompletos y responder con mensajes claros.
public sealed record CreateLeagueRequest(string? Name, int? TournamentId);

public sealed record JoinLeagueRequest(string? InviteCode);

public sealed record LeagueDto(int Id, string Name, string InviteCode, int TournamentId, int OwnerUserId, int MembersCount);

public sealed record LeagueMemberDto(int UserId, string DisplayName, DateTime JoinedAtUtc);

public sealed record LeagueDetailDto(
    int Id,
    string Name,
    string InviteCode,
    int TournamentId,
    int OwnerUserId,
    IReadOnlyList<LeagueMemberDto> Members);
