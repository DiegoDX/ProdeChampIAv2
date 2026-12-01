using Prode.Application.Predictions;
using Prode.Application.Tournaments;

namespace Prode.Application.Results;

// Casos de uso de resultados reales (solo administrador): cargar o corregir el resultado de un partido
// y calcular los puntos de todos sus pronósticos, en todas las ligas.
public sealed class MatchResultService
{
    private readonly ITournamentRepository _tournaments;
    private readonly IPredictionRepository _predictions;
    private readonly TimeProvider _timeProvider;

    public MatchResultService(ITournamentRepository tournaments, IPredictionRepository predictions, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(tournaments);
        ArgumentNullException.ThrowIfNull(predictions);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _tournaments = tournaments;
        _predictions = predictions;
        _timeProvider = timeProvider;
    }

    // Pendiente de implementar (issue #9).
    public Task<MatchResultOutcome<MatchDto>> SetResultAsync(
        int matchId, SetMatchResultRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
