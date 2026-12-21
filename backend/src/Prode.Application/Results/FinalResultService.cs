using Prode.Application.Predictions;
using Prode.Application.Tournaments;

namespace Prode.Application.Results;

// Casos de uso del resultado final del torneo (solo administrador): ver los goleadores escritos,
// cargar o corregir campeón y goleadores aceptados, y calcular los puntos de los pronósticos especiales.
public sealed class FinalResultService
{
    private readonly ITournamentRepository _tournaments;
    private readonly IPredictionRepository _predictions;
    private readonly TimeProvider _timeProvider;

    public FinalResultService(ITournamentRepository tournaments, IPredictionRepository predictions, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(tournaments);
        ArgumentNullException.ThrowIfNull(predictions);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _tournaments = tournaments;
        _predictions = predictions;
        _timeProvider = timeProvider;
    }

    // Pendiente de implementar (issue #12).
    public Task<MatchResultOutcome<FinalResultDto>> GetAsync(int tournamentId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    // Pendiente de implementar (issue #12).
    public Task<MatchResultOutcome<FinalResultDto>> SetAsync(
        int tournamentId, SetFinalResultRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
