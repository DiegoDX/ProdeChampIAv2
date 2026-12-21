using Prode.Application.Predictions;
using Prode.Application.SpecialPredictions;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;
using Prode.Domain.Scoring;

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

    // Resultado final ya cargado (si hay) y nombres de goleador escritos por los usuarios.
    // Antes del cierre se rechaza, porque el administrador también juega y vería lo que eligieron los demás.
    public async Task<MatchResultOutcome<FinalResultDto>> GetAsync(int tournamentId, CancellationToken cancellationToken = default)
    {
        var tournament = await _tournaments.GetByIdAsync(tournamentId, cancellationToken);
        if (tournament is null)
            return MatchResultOutcome.NotFound<FinalResultDto>(FinalResultMessages.TournamentNotFound);

        if (!await IsClosedAsync(tournamentId, cancellationToken))
            return MatchResultOutcome.Conflict<FinalResultDto>(FinalResultMessages.PredictionsStillOpen);

        var acceptedNames = await _tournaments.ListTopScorerNamesAsync(tournamentId, cancellationToken);
        var predictions = await _predictions.ListSpecialByTournamentAsync(tournamentId, cancellationToken);

        return MatchResultOutcome.Success(ToDto(tournament.ChampionTeamId, acceptedNames, predictions));
    }

    // Marca el torneo como finalizado y calcula los puntos de todos sus pronósticos especiales, en todas las ligas.
    // Es idempotente: volver a cargarlo (por ejemplo, para corregirlo) reemplaza los datos y recalcula todo.
    public async Task<MatchResultOutcome<FinalResultDto>> SetAsync(
        int tournamentId, SetFinalResultRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tournament = await _tournaments.GetByIdAsync(tournamentId, cancellationToken);
        if (tournament is null)
            return MatchResultOutcome.NotFound<FinalResultDto>(FinalResultMessages.TournamentNotFound);

        var errors = new Dictionary<string, string[]>();
        if (request.ChampionTeamId is null)
            errors["championTeamId"] = [FinalResultMessages.ChampionRequired];
        else if (!await _tournaments.HasTeamAsync(tournamentId, request.ChampionTeamId.Value, cancellationToken))
            errors["championTeamId"] = [FinalResultMessages.ChampionNotInTournament];

        ValidateTopScorerNames(request.TopScorerNames, errors);
        if (errors.Count > 0)
            return MatchResultOutcome.Invalid<FinalResultDto>(errors, FinalResultMessages.ValidationFailed);

        // Mientras los usuarios puedan cambiar su pronóstico no se carga el resultado: la respuesta
        // incluye los nombres escritos, y los puntos quedarían calculados sobre datos que aún cambian.
        if (!await IsClosedAsync(tournamentId, cancellationToken))
            return MatchResultOutcome.Conflict<FinalResultDto>(FinalResultMessages.PredictionsStillOpen);

        var acceptedNames = request.TopScorerNames!
            .Select(name => name!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        tournament.ChampionTeamId = request.ChampionTeamId;
        tournament.Status = TournamentStatus.Finished;

        var predictions = await _predictions.ListSpecialByTournamentAsync(tournamentId, cancellationToken);
        foreach (var prediction in predictions)
        {
            prediction.Points = PredictionScorer.ScoreSpecial(
                prediction.ChampionTeamId, tournament.ChampionTeamId, prediction.TopScorerName, acceptedNames);
        }

        await _tournaments.SaveFinalResultAsync(tournament, acceptedNames, predictions, cancellationToken);

        return MatchResultOutcome.Success(ToDto(tournament.ChampionTeamId, acceptedNames, predictions));
    }

    // La lista puede ir vacía si nadie acertó, pero cada nombre tiene los mismos límites que al pronosticar.
    private static void ValidateTopScorerNames(IReadOnlyList<string?>? names, Dictionary<string, string[]> errors)
    {
        if (names is null)
            errors["topScorerNames"] = [FinalResultMessages.TopScorerNamesRequired];
        else if (names.Any(string.IsNullOrWhiteSpace))
            errors["topScorerNames"] = [FinalResultMessages.TopScorerNameBlank];
        else if (names.Any(name => name!.Trim().Length > SpecialPredictionService.MaxTopScorerLength))
            errors["topScorerNames"] = [FinalResultMessages.TopScorerNameTooLong];
    }

    private async Task<bool> IsClosedAsync(int tournamentId, CancellationToken cancellationToken)
    {
        var matches = await _tournaments.GetMatchesAsync(tournamentId, status: null, cancellationToken);
        return SpecialPredictionLock.IsClosed(matches, _timeProvider.GetUtcNow().UtcDateTime);
    }

    // Nombres escritos sin repetir, con el mismo criterio con que se puntúan (sin distinguir mayúsculas ni
    // espacios en los extremos). Se muestra la grafía del primero que se escribió.
    private static FinalResultDto ToDto(
        int? championTeamId, IReadOnlyList<string> acceptedNames, IReadOnlyList<SpecialPrediction> predictions)
    {
        var written = predictions
            .GroupBy(p => p.TopScorerName.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new WrittenTopScorerDto(g.Key, g.Count()))
            .OrderByDescending(w => w.Count)
            .ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new FinalResultDto(championTeamId, acceptedNames, written);
    }
}
