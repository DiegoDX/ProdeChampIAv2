namespace Prode.Application.Results;

// Contratos del resultado final del torneo (solo administrador). Sin lógica, solo formas de datos.
// Los campos de entrada son anulables para poder validar cuerpos incompletos y responder con mensajes claros.
public sealed record SetFinalResultRequest(int? ChampionTeamId, IReadOnlyList<string?>? TopScorerNames);

// Nombre de goleador escrito por los usuarios, sin repetir (sin distinguir mayúsculas), con su cantidad.
public sealed record WrittenTopScorerDto(string Name, int Count);

// Resultado final cargado (campeón y nombres aceptados; vacíos si todavía no hay) y nombres escritos por los usuarios.
public sealed record FinalResultDto(
    int? ChampionTeamId,
    IReadOnlyList<string> TopScorerNames,
    IReadOnlyList<WrittenTopScorerDto> WrittenTopScorers);
