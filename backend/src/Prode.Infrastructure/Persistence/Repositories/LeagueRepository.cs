using Microsoft.EntityFrameworkCore;
using Prode.Application.Leagues;
using Prode.Domain.Entities;

namespace Prode.Infrastructure.Persistence.Repositories;

public sealed class LeagueRepository(ProdeDbContext context) : ILeagueRepository
{
    public Task<bool> InviteCodeExistsAsync(string inviteCode, CancellationToken cancellationToken) =>
        context.Leagues.AnyAsync(l => l.InviteCode == inviteCode, cancellationToken);

    // Consulta con seguimiento: al agregar un miembro después, EF lo suma a league.Members.
    public Task<League?> GetByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken) =>
        context.Leagues
            .Include(l => l.Members)
            .Include(l => l.Tournaments)
            .SingleOrDefaultAsync(l => l.InviteCode == inviteCode, cancellationToken);

    public Task<League?> GetByIdAsync(int leagueId, CancellationToken cancellationToken) =>
        context.Leagues
            .AsNoTracking()
            .Include(l => l.Members).ThenInclude(m => m.User)
            .Include(l => l.Tournaments)
            .SingleOrDefaultAsync(l => l.Id == leagueId, cancellationToken);

    public async Task<IReadOnlyList<League>> ListByMemberAsync(int userId, CancellationToken cancellationToken) =>
        await context.Leagues
            .AsNoTracking()
            .Include(l => l.Members)
            .Include(l => l.Tournaments)
            .Where(l => l.Members.Any(m => m.UserId == userId))
            .OrderBy(l => l.Id)
            .ToListAsync(cancellationToken);

    // Un único SaveChanges guarda la liga, su torneo y su primer miembro en la misma transacción.
    public async Task AddAsync(League league, CancellationToken cancellationToken)
    {
        context.Leagues.Add(league);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task AddMemberAsync(LeagueMember member, CancellationToken cancellationToken)
    {
        context.LeagueMembers.Add(member);
        await context.SaveChangesAsync(cancellationToken);
    }
}
