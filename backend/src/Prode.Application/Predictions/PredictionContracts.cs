using Prode.Application.Tournaments;

namespace Prode.Application.Predictions;

// Contratos de entrada y salida de los casos de uso de pronósticos.
// Los campos de entrada son anulables para poder validar cuerpos incompletos y responder con mensajes claros.
public sealed record UpsertPredictionRequest(int? HomeGoals, int? AwayGoals);

public sealed record PredictionDto(int Id, int LeagueId, int MatchId, int HomeGoals, int AwayGoals);

// Pronóstico propio con los datos del partido.
public sealed record MyPredictionDto(int Id, MatchDto Match, int HomeGoals, int AwayGoals, int? Points);

// Pronóstico de un miembro de la liga para un partido.
public sealed record MatchPredictionDto(int UserId, string DisplayName, int HomeGoals, int AwayGoals, int? Points);
