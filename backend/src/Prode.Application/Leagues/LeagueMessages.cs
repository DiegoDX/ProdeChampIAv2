namespace Prode.Application.Leagues;

// Mensajes que ve el usuario final.
public static class LeagueMessages
{
    public const string ValidationFailed = "Los datos de la liga son inválidos.";
    public const string NameLength = "El nombre de la liga debe tener entre 3 y 50 caracteres.";
    public const string TournamentRequired = "El torneo es obligatorio.";
    public const string TournamentNotFound = "El torneo no existe.";
    public const string TournamentFinished = "No se puede crear una liga para un torneo finalizado.";
    public const string InviteCodeRequired = "El código de invitación es obligatorio.";
    public const string InviteCodeNotFound = "No existe ninguna liga con ese código de invitación.";
    public const string AlreadyMember = "Ya eres miembro de esta liga.";
    public const string LeagueNotFound = "La liga no existe.";
}
