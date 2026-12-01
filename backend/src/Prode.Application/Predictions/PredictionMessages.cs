namespace Prode.Application.Predictions;

// Mensajes que ve el usuario final.
public static class PredictionMessages
{
    public const string ValidationFailed = "Los datos del pronóstico son inválidos.";
    public const string GoalsRequired = "Los goles son obligatorios.";
    public const string GoalsRange = "Los goles deben ser un número entero entre 0 y 20.";
    public const string MatchNotFound = "El partido no existe en el torneo de esta liga.";
    public const string MatchStarted = "El partido ya comenzó; no se pueden cargar ni modificar pronósticos";
    public const string PredictionsHidden = "Los pronósticos de los demás miembros se pueden ver recién cuando comienza el partido.";
}
