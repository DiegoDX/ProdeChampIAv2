using Prode.Application.Leagues;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;

namespace Prode.Application.Predictions;

// Casos de uso de pronósticos de partidos: cargar o editar el propio y consultar.
public sealed class PredictionService
{
    public const int MinGoals = 0;
    public const int MaxGoals = 20;

    private readonly ILeagueRepository _leagues;
    private readonly ITournamentRepository _tournaments;
    private readonly IPredictionRepository _predictions;
    private readonly TimeProvider _timeProvider;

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
        _leagues = leagues;
        _tournaments = tournaments;
        _predictions = predictions;
        _timeProvider = timeProvider;
    }

    // Crea o actualiza el pronóstico del usuario para el partido. Se cierra al comenzar el partido.
    public async Task<PredictionResult<PredictionDto>> UpsertAsync(
        int userId, int leagueId, int matchId, UpsertPredictionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Primero la pertenencia: a un no miembro no se le revela nada más de la liga.
        var league = await GetLeagueForMemberAsync(userId, leagueId, cancellationToken);
        if (league is null)
            return PredictionResult.NotFound<PredictionDto>(LeagueMessages.LeagueNotFound);

        var errors = new Dictionary<string, string[]>();
        ValidateGoals(request.HomeGoals, "homeGoals", errors);
        ValidateGoals(request.AwayGoals, "awayGoals", errors);
        if (errors.Count > 0)
            return PredictionResult.Invalid<PredictionDto>(errors);

        var match = await GetLeagueMatchAsync(league, matchId, cancellationToken);
        if (match is null)
            return PredictionResult.NotFound<PredictionDto>(PredictionMessages.MatchNotFound);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (HasStarted(match, now))
            return PredictionResult.Conflict<PredictionDto>(PredictionMessages.MatchStarted);

        var homeGoals = request.HomeGoals!.Value;
        var awayGoals = request.AwayGoals!.Value;

        var prediction = await _predictions.GetAsync(leagueId, userId, matchId, cancellationToken);
        if (prediction is null)
        {
            prediction = new Prediction
            {
                LeagueId = leagueId,
                UserId = userId,
                MatchId = matchId,
                HomeGoals = homeGoals,
                AwayGoals = awayGoals,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            await _predictions.AddAsync(prediction, cancellationToken);
        }
        else
        {
            prediction.HomeGoals = homeGoals;
            prediction.AwayGoals = awayGoals;
            prediction.UpdatedAtUtc = now;
            await _predictions.UpdateAsync(prediction, cancellationToken);
        }

        return PredictionResult.Success(new PredictionDto(prediction.Id, leagueId, matchId, homeGoals, awayGoals));
    }

    // Pronósticos del usuario en la liga, con los datos del partido, ordenados por inicio del partido.
    public async Task<PredictionResult<IReadOnlyList<MyPredictionDto>>> ListMineAsync(
        int userId, int leagueId, CancellationToken cancellationToken = default)
    {
        if (await GetLeagueForMemberAsync(userId, leagueId, cancellationToken) is null)
            return PredictionResult.NotFound<IReadOnlyList<MyPredictionDto>>(LeagueMessages.LeagueNotFound);

        var predictions = await _predictions.ListByUserAsync(leagueId, userId, cancellationToken);
        IReadOnlyList<MyPredictionDto> dtos = predictions
            .OrderBy(p => p.Match.KickoffUtc)
            .ThenBy(p => p.MatchId)
            .Select(p => new MyPredictionDto(p.Id, MatchMapping.ToDto(p.Match), p.HomeGoals, p.AwayGoals, p.Points))
            .ToList();
        return PredictionResult.Success(dtos);
    }

    // Pronósticos de todos los miembros para el partido. Antes del inicio están ocultos para que nadie copie.
    public async Task<PredictionResult<IReadOnlyList<MatchPredictionDto>>> ListByMatchAsync(
        int userId, int leagueId, int matchId, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueForMemberAsync(userId, leagueId, cancellationToken);
        if (league is null)
            return PredictionResult.NotFound<IReadOnlyList<MatchPredictionDto>>(LeagueMessages.LeagueNotFound);

        var match = await GetLeagueMatchAsync(league, matchId, cancellationToken);
        if (match is null)
            return PredictionResult.NotFound<IReadOnlyList<MatchPredictionDto>>(PredictionMessages.MatchNotFound);

        if (!HasStarted(match, _timeProvider.GetUtcNow().UtcDateTime))
            return PredictionResult.Forbidden<IReadOnlyList<MatchPredictionDto>>(PredictionMessages.PredictionsHidden);

        var predictions = await _predictions.ListByMatchAsync(leagueId, matchId, cancellationToken);
        IReadOnlyList<MatchPredictionDto> dtos = predictions
            .OrderBy(p => p.User.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.UserId)
            .Select(p => new MatchPredictionDto(p.UserId, p.User.DisplayName, p.HomeGoals, p.AwayGoals, p.Points))
            .ToList();
        return PredictionResult.Success(dtos);
    }

    // El partido se cierra desde el instante exacto del inicio (comparación en UTC).
    private static bool HasStarted(Match match, DateTime utcNow) => utcNow >= match.KickoffUtc;

    private static void ValidateGoals(int? goals, string field, Dictionary<string, string[]> errors)
    {
        if (goals is null)
            errors[field] = [PredictionMessages.GoalsRequired];
        else if (goals is < MinGoals or > MaxGoals)
            errors[field] = [PredictionMessages.GoalsRange];
    }

    // Liga si existe y el usuario es miembro; si no, null (el llamador responde 404 en ambos casos).
    private async Task<League?> GetLeagueForMemberAsync(int userId, int leagueId, CancellationToken cancellationToken)
    {
        var league = await _leagues.GetByIdAsync(leagueId, cancellationToken);
        return league is not null && league.Members.Any(m => m.UserId == userId) ? league : null;
    }

    // Partido si existe y pertenece a un torneo de la liga; si no, null.
    private async Task<Match?> GetLeagueMatchAsync(League league, int matchId, CancellationToken cancellationToken)
    {
        var match = await _tournaments.GetMatchByIdAsync(matchId, cancellationToken);
        return match is not null && league.Tournaments.Any(t => t.TournamentId == match.TournamentId) ? match : null;
    }
}
