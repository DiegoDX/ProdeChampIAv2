using Prode.Application.Leagues;
using Prode.Application.Predictions;
using Prode.Application.Tournaments;

namespace Prode.Application.SpecialPredictions;

// Casos de uso del pronóstico de campeón y goleador: cargar o editar el propio y consultar.
public sealed class SpecialPredictionService
{
    public const int MaxTopScorerLength = 100;

    private readonly ILeagueRepository _leagues;
    private readonly ITournamentRepository _tournaments;
    private readonly IPredictionRepository _predictions;
    private readonly TimeProvider _timeProvider;

    public SpecialPredictionService(
        ILeagueRepository leagues,
        ITournamentRepository tournaments,
        IPredictionRepository predictions,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(leagues);
        ArgumentNullException.ThrowIfNull(tournaments);
        ArgumentNullException.ThrowIfNull(predictions);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _leagues = leagues;
        _tournaments = tournaments;
        _predictions = predictions;
        _timeProvider = timeProvider;
    }

    // Pendiente de implementar (issue #12).
    public Task<PredictionResult<SpecialPredictionDto>> UpsertAsync(
        int userId, int leagueId, UpsertSpecialPredictionRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    // Pendiente de implementar (issue #12).
    public Task<PredictionResult<SpecialPredictionDto>> GetMineAsync(
        int userId, int leagueId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    // Pendiente de implementar (issue #12).
    public Task<PredictionResult<IReadOnlyList<MemberSpecialPredictionDto>>> ListByLeagueAsync(
        int userId, int leagueId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
