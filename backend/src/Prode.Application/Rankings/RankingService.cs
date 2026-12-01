using Prode.Application.Leagues;
using Prode.Application.Predictions;

namespace Prode.Application.Rankings;

// Caso de uso del ranking de una liga (solo miembros).
public sealed class RankingService
{
    private readonly ILeagueRepository _leagues;
    private readonly IPredictionRepository _predictions;

    public RankingService(ILeagueRepository leagues, IPredictionRepository predictions)
    {
        ArgumentNullException.ThrowIfNull(leagues);
        ArgumentNullException.ThrowIfNull(predictions);
        _leagues = leagues;
        _predictions = predictions;
    }

    // Pendiente de implementar (issue #9).
    public Task<LeagueResult<IReadOnlyList<RankingEntryDto>>> GetAsync(
        int userId, int leagueId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
