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
            .Include(s => s.User)
            .Include(s => s.ChampionTeam)
            .Where(s => s.LeagueId == leagueId)
            .ToListAsync(cancellationToken);

    // Consulta con seguimiento: el caso de uso modifica el pronóstico devuelto y luego llama a UpdateSpecialAsync.
    public Task<SpecialPrediction?> GetSpecialAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
        context.SpecialPredictions.SingleOrDefaultAsync(
            s => s.LeagueId == leagueId && s.UserId == userId, cancellationToken);

    public async Task AddSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken)
    {
        context.SpecialPredictions.Add(prediction);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken)
    {
        context.SpecialPredictions.Update(prediction);
        await context.SaveChangesAsync(cancellationToken);
    }

    // Sin seguimiento: el guardado lo hace SaveFinalResultAsync. En orden de carga, para que al agrupar
    // los nombres de goleador se muestre siempre la misma grafía.
    public async Task<IReadOnlyList<SpecialPrediction>> ListSpecialByTournamentAsync(int tournamentId, CancellationToken cancellationToken) =>
        await context.SpecialPredictions
            .AsNoTracking()
            .Where(s => s.TournamentId == tournamentId)
            .OrderBy(s => s.Id)
            .ToListAsync(cancellationToken);
}
