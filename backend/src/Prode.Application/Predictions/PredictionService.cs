using Prode.Application.Leagues;
using Prode.Application.Tournaments;

namespace Prode.Application.Predictions;

// Casos de uso de pronósticos de partidos: cargar o editar el propio y consultar.
// Stub del issue #8: los tests se escriben antes que la implementación.
public sealed class PredictionService
{
    public const int MinGoals = 0;
    public const int MaxGoals = 20;

    public PredictionService(
        ILeagueRepository leagues,
        ITournamentRepository tournaments,
        IPredictionRepository predictions,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(leagues);
        ArgumentNullException.ThrowIfNull(tournaments);
        ArgumentNullException.ThrowIfNull(predictions);
        ArgumentNullException.ThrowIfNull(timeProvider);
    }

    // Crea o actualiza el pronóstico del usuario para el partido.
    public Task<PredictionResult<PredictionDto>> UpsertAsync(
        int userId, int leagueId, int matchId, UpsertPredictionRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    // Pronósticos del usuario en la liga, con los datos del partido.
    public Task<PredictionResult<IReadOnlyList<MyPredictionDto>>> ListMineAsync(
        int userId, int leagueId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    // Pronósticos de todos los miembros para el partido; solo desde que el partido comienza.
    public Task<PredictionResult<IReadOnlyList<MatchPredictionDto>>> ListByMatchAsync(
        int userId, int leagueId, int matchId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
