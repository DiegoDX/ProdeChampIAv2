using Prode.Application.Tournaments;

namespace Prode.Application.Predictions;
//Son "contratos" porque fijan cómo se comunican el frontend y el backend:
//qué datos manda el frontend y qué datos recibe de vuelta. Este archivo no tiene lógica, solo define formas de datos.
// Los campos de entrada son anulables para poder validar cuerpos incompletos y responder con mensajes claros.
//Las formas de los datos que entran(Request) y salen(Dto)
public sealed record UpsertPredictionRequest(int? HomeGoals, int? AwayGoals);

public sealed record PredictionDto(int Id, int LeagueId, int MatchId, int HomeGoals, int AwayGoals);

// Pronóstico propio con los datos del partido.
public sealed record MyPredictionDto(int Id, MatchDto Match, int HomeGoals, int AwayGoals, int? Points);

// Pronóstico de un miembro de la liga para un partido.
public sealed record MatchPredictionDto(int UserId, string DisplayName, int HomeGoals, int AwayGoals, int? Points);
