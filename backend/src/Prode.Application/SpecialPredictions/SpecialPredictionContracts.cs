using Prode.Application.Tournaments;

namespace Prode.Application.SpecialPredictions;

// Contratos del pronóstico de campeón y goleador. Este archivo no tiene lógica, solo define formas de datos.
// Los campos de entrada son anulables para poder validar cuerpos incompletos y responder con mensajes claros.
public sealed record UpsertSpecialPredictionRequest(int? ChampionTeamId, string? TopScorerName);

public sealed record SpecialPredictionDto(int Id, int LeagueId, int ChampionTeamId, string TopScorerName, int? Points);

// Pronóstico de campeón y goleador de un miembro de la liga (visible desde el primer partido del torneo).
public sealed record MemberSpecialPredictionDto(int UserId, string DisplayName, TeamDto ChampionTeam, string TopScorerName, int? Points);
