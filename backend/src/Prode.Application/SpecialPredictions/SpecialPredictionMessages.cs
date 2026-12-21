namespace Prode.Application.SpecialPredictions;

// Mensajes que ve el usuario final.
public static class SpecialPredictionMessages
{
    public const string ValidationFailed = "Los datos del pronóstico de campeón y goleador son inválidos.";
    public const string ChampionRequired = "El campeón es obligatorio.";
    public const string ChampionNotInTournament = "El equipo elegido no pertenece al torneo de la liga.";
    public const string TopScorerRequired = "El goleador es obligatorio.";
    public const string TopScorerTooLong = "El goleador no puede tener más de 100 caracteres.";
    public const string Closed = "El primer partido del torneo ya comenzó; no se pueden cargar ni modificar el campeón y el goleador.";
    public const string Hidden = "El campeón y el goleador de los demás miembros se pueden ver recién cuando comienza el primer partido del torneo.";
    public const string NotChosenYet = "Todavía no elegiste campeón y goleador en esta liga.";
}
