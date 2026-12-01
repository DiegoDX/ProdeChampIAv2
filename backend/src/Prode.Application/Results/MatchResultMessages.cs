namespace Prode.Application.Results;

// Mensajes que ve el usuario final.
public static class MatchResultMessages
{
    public const string ValidationFailed = "Los datos del resultado del partido son inválidos.";
    public const string GoalsRequired = "Los goles son obligatorios.";
    public const string GoalsNegative = "Los goles no pueden ser negativos.";
    public const string MatchNotFound = "El partido no existe.";
    public const string MatchNotStarted = "El partido todavía no comenzó; no se puede cargar su resultado.";
}
