namespace Prode.Application.Results;

// Mensajes que ve el usuario final.
public static class FinalResultMessages
{
    public const string ValidationFailed = "Los datos del resultado final son inválidos.";
    public const string ChampionRequired = "El campeón es obligatorio.";
    public const string ChampionNotInTournament = "El equipo campeón no pertenece al torneo.";
    public const string TopScorerNamesRequired = "La lista de goleadores es obligatoria (puede ir vacía).";
    public const string TopScorerNameBlank = "Los nombres de goleador no pueden estar vacíos.";
    public const string TopScorerNameTooLong = "Los nombres de goleador no pueden tener más de 100 caracteres.";
    public const string TournamentNotFound = "El torneo no existe.";
    public const string PredictionsStillOpen = "Todavía no comenzó el primer partido del torneo; los pronósticos de campeón y goleador siguen abiertos.";
}
