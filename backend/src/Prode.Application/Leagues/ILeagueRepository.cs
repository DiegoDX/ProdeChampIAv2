using Prode.Domain.Entities;

namespace Prode.Application.Leagues;

// Acceso a ligas y sus miembros persistidos. El código de invitación se recibe ya normalizado (mayúsculas).
public interface ILeagueRepository
{
    Task<bool> InviteCodeExistsAsync(string inviteCode, CancellationToken cancellationToken);

    // Liga con sus miembros y torneos, o null si no existe.
    Task<League?> GetByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken);

    // Liga con sus miembros (incluido el usuario de cada uno) y torneos, o null si no existe.
    Task<League?> GetByIdAsync(int leagueId, CancellationToken cancellationToken);

    // Ligas donde el usuario es miembro, con sus miembros y torneos.
    Task<IReadOnlyList<League>> ListByMemberAsync(int userId, CancellationToken cancellationToken);

    // Guarda la liga con sus miembros y torneos en una sola operación.
    Task AddAsync(League league, CancellationToken cancellationToken);

    Task AddMemberAsync(LeagueMember member, CancellationToken cancellationToken);
}
