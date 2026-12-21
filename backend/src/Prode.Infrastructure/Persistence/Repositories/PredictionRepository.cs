using Microsoft.EntityFrameworkCore;
using Prode.Application.Predictions;
using Prode.Domain.Entities;

namespace Prode.Infrastructure.Persistence.Repositories;

public sealed class PredictionRepository(ProdeDbContext context) : IPredictionRepository
{
    // Consulta con seguimiento: el caso de uso modifica el pronóstico devuelto y luego llama a UpdateAsync.
    public Task<Prediction?> GetAsync(int leagueId, int userId, int matchId, CancellationToken cancellationToken) =>
        context.Predictions.SingleOrDefaultAsync(
            p => p.LeagueId == leagueId && p.UserId == userId && p.MatchId == matchId, cancellationToken);

    public async Task AddAsync(Prediction prediction, CancellationToken cancellationToken)
    {
        context.Predictions.Add(prediction);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Prediction prediction, CancellationToken cancellationToken)
    {
        context.Predictions.Update(prediction);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Prediction>> ListByUserAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
        await context.Predictions
            .AsNoTracking()
            .Include(p => p.Match).ThenInclude(m => m.HomeTeam)
            .Include(p => p.Match).ThenInclude(m => m.AwayTeam)
            .Where(p => p.LeagueId == leagueId && p.UserId == userId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Prediction>> ListByMatchAsync(int leagueId, int matchId, CancellationToken cancellationToken) =>
        await context.Predictions
            .AsNoTracking()
            .Include(p => p.User)
            .Where(p => p.LeagueId == leagueId && p.MatchId == matchId)
            .ToListAsync(cancellationToken);

    // Pronósticos del partido en todas las ligas, sin seguimiento: el guardado lo hace SaveMatchResultAsync.
    public async Task<IReadOnlyList<Prediction>> ListAllByMatchAsync(int matchId, CancellationToken cancellationToken) =>
        await context.Predictions
            .AsNoTracking()
            .Where(p => p.MatchId == matchId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Prediction>> ListByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
        await context.Predictions
            .AsNoTracking()
            .Where(p => p.LeagueId == leagueId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SpecialPrediction>> ListSpecialByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
        await context.SpecialPredictions
            .AsNoTracking()
            .Where(s => s.LeagueId == leagueId)
            .ToListAsync(cancellationToken);

    // Pendiente de implementar (issue #12).
    public Task<SpecialPrediction?> GetSpecialAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    // Pendiente de implementar (issue #12).
    public Task AddSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    // Pendiente de implementar (issue #12).
    public Task UpdateSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    // Pendiente de implementar (issue #12).
    public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByTournamentAsync(int tournamentId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
