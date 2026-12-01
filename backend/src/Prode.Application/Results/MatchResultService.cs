using Prode.Application.Predictions;
using Prode.Application.Tournaments;
using Prode.Domain.Enums;
using Prode.Domain.Scoring;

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

    // Los goles son los del final del tiempo reglamentario más la prórroga; los penales no cuentan.
    // Es idempotente: volver a cargar el resultado (por ejemplo, para corregirlo) recalcula todos los puntos.
    public async Task<MatchResultOutcome<MatchDto>> SetResultAsync(
        int matchId, SetMatchResultRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new Dictionary<string, string[]>();
        ValidateGoals(request.HomeGoals, "homeGoals", errors);
        ValidateGoals(request.AwayGoals, "awayGoals", errors);
        if (errors.Count > 0)
            return MatchResultOutcome.Invalid<MatchDto>(errors);

        var match = await _tournaments.GetMatchByIdAsync(matchId, cancellationToken);
        if (match is null)
            return MatchResultOutcome.NotFound<MatchDto>(MatchResultMessages.MatchNotFound);

        // Desde el instante exacto del inicio ya se puede cargar (comparación en UTC).
        if (_timeProvider.GetUtcNow().UtcDateTime < match.KickoffUtc)
            return MatchResultOutcome.Conflict<MatchDto>(MatchResultMessages.MatchNotStarted);

        var homeGoals = request.HomeGoals!.Value;
        var awayGoals = request.AwayGoals!.Value;

        match.HomeGoals = homeGoals;
        match.AwayGoals = awayGoals;
        match.Status = MatchStatus.Finished;

        var predictions = await _predictions.ListAllByMatchAsync(matchId, cancellationToken);
        foreach (var prediction in predictions)
            prediction.Points = PredictionScorer.ScoreMatch(prediction.HomeGoals, prediction.AwayGoals, homeGoals, awayGoals);

        await _tournaments.SaveMatchResultAsync(match, predictions, cancellationToken);

        return MatchResultOutcome.Success(MatchMapping.ToDto(match));
    }

    private static void ValidateGoals(int? goals, string field, Dictionary<string, string[]> errors)
    {
        if (goals is null)
            errors[field] = [MatchResultMessages.GoalsRequired];
        else if (goals < 0)
            errors[field] = [MatchResultMessages.GoalsNegative];
    }
}
