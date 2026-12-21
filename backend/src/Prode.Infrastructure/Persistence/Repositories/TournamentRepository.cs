using Microsoft.EntityFrameworkCore;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;

namespace Prode.Infrastructure.Persistence.Repositories;

public sealed class TournamentRepository(ProdeDbContext context) : ITournamentRepository
{
    // Consulta con seguimiento: los equipos devueltos se reutilizan en el torneo que se guarda después.
    public async Task<IReadOnlyList<Team>> GetTeamsByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        await context.Teams.Where(t => codes.Contains(t.Code)).ToListAsync(cancellationToken);

    // Un único SaveChanges guarda torneo, equipos nuevos y partidos dentro de la misma transacción.
    public async Task AddAsync(Tournament tournament, CancellationToken cancellationToken)
    {
        context.Tournaments.Add(tournament);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Tournament>> ListAsync(CancellationToken cancellationToken) =>
        await context.Tournaments.AsNoTracking().OrderBy(t => t.Id).ToListAsync(cancellationToken);

    public Task<bool> ExistsAsync(int tournamentId, CancellationToken cancellationToken) =>
        context.Tournaments.AnyAsync(t => t.Id == tournamentId, cancellationToken);

    public Task<Tournament?> GetByIdAsync(int tournamentId, CancellationToken cancellationToken) =>
        context.Tournaments.AsNoTracking().SingleOrDefaultAsync(t => t.Id == tournamentId, cancellationToken);

    public async Task<IReadOnlyList<Match>> GetMatchesAsync(int tournamentId, MatchStatus? status, CancellationToken cancellationToken)
    {
        var query = context.Matches
            .AsNoTracking()
            .Include(m => m.HomeTeam)
            .Include(m => m.AwayTeam)
            .Where(m => m.TournamentId == tournamentId);

        if (status is not null)
            query = query.Where(m => m.Status == status);

        return await query
            .OrderBy(m => m.KickoffUtc)
            .ThenBy(m => m.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Match?> GetMatchByIdAsync(int matchId, CancellationToken cancellationToken) =>
        context.Matches
            .AsNoTracking()
            .Include(m => m.HomeTeam)
            .Include(m => m.AwayTeam)
            .SingleOrDefaultAsync(m => m.Id == matchId, cancellationToken);

    // El partido y los pronósticos llegan sin seguimiento (desde consultas AsNoTracking): se adjuntan
    // marcando solo las columnas que cambian, y un único SaveChanges guarda todo en la misma transacción.
    public async Task SaveMatchResultAsync(Match match, IReadOnlyCollection<Prediction> predictions, CancellationToken cancellationToken)
    {
        var matchEntry = context.Entry(match);
        matchEntry.State = EntityState.Unchanged;
        matchEntry.Property(m => m.HomeGoals).IsModified = true;
        matchEntry.Property(m => m.AwayGoals).IsModified = true;
        matchEntry.Property(m => m.Status).IsModified = true;

        foreach (var prediction in predictions)
        {
            var predictionEntry = context.Entry(prediction);
            predictionEntry.State = EntityState.Unchanged;
            predictionEntry.Property(p => p.Points).IsModified = true;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> HasTeamAsync(int tournamentId, int teamId, CancellationToken cancellationToken) =>
        context.TournamentTeams.AnyAsync(tt => tt.TournamentId == tournamentId && tt.TeamId == teamId, cancellationToken);

    public async Task<IReadOnlyList<string>> ListTopScorerNamesAsync(int tournamentId, CancellationToken cancellationToken) =>
        await context.TournamentTopScorers
            .Where(ts => ts.TournamentId == tournamentId)
            .OrderBy(ts => ts.Id)
            .Select(ts => ts.Name)
            .ToListAsync(cancellationToken);

    // El borrado de los nombres anteriores se ejecuta directo en la base, así que hace falta una transacción
    // explícita para que todo (torneo, nombres y puntos) se guarde o se descarte junto.
    public async Task SaveFinalResultAsync(
        Tournament tournament,
        IReadOnlyCollection<string> topScorerNames,
        IReadOnlyCollection<SpecialPrediction> specialPredictions,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        await context.TournamentTopScorers
            .Where(ts => ts.TournamentId == tournament.Id)
            .ExecuteDeleteAsync(cancellationToken);
        context.TournamentTopScorers.AddRange(
            topScorerNames.Select(name => new TournamentTopScorer { TournamentId = tournament.Id, Name = name }));

        // El torneo y los pronósticos llegan sin seguimiento: se marcan solo las columnas que cambian.
        var tournamentEntry = context.Entry(tournament);
        tournamentEntry.State = EntityState.Unchanged;
        tournamentEntry.Property(t => t.Status).IsModified = true;
        tournamentEntry.Property(t => t.ChampionTeamId).IsModified = true;

        foreach (var prediction in specialPredictions)
        {
            var predictionEntry = context.Entry(prediction);
            predictionEntry.State = EntityState.Unchanged;
            predictionEntry.Property(p => p.Points).IsModified = true;
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
