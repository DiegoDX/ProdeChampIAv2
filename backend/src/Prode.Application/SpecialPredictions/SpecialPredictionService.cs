using Prode.Application.Leagues;
using Prode.Application.Predictions;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Scoring;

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

    // Crea o actualiza el campeón y el goleador del usuario en la liga. Se cierra al comenzar el primer partido del torneo.
    public async Task<PredictionResult<SpecialPredictionDto>> UpsertAsync(
        int userId, int leagueId, UpsertSpecialPredictionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Primero la pertenencia: a un no miembro no se le revela nada más de la liga.
        var league = await GetLeagueForMemberAsync(userId, leagueId, cancellationToken);
        if (league is null)
            return PredictionResult.NotFound<SpecialPredictionDto>(LeagueMessages.LeagueNotFound);

        var tournamentId = GetTournamentId(league);
        var topScorerName = request.TopScorerName?.Trim() ?? string.Empty;

        var errors = new Dictionary<string, string[]>();
        if (request.ChampionTeamId is null)
            errors["championTeamId"] = [SpecialPredictionMessages.ChampionRequired];
        else if (!await _tournaments.HasTeamAsync(tournamentId, request.ChampionTeamId.Value, cancellationToken))
            errors["championTeamId"] = [SpecialPredictionMessages.ChampionNotInTournament];

        if (topScorerName.Length == 0)
            errors["topScorerName"] = [SpecialPredictionMessages.TopScorerRequired];
        else if (topScorerName.Length > MaxTopScorerLength)
            errors["topScorerName"] = [SpecialPredictionMessages.TopScorerTooLong];

        if (errors.Count > 0)
            return PredictionResult.Invalid<SpecialPredictionDto>(errors, SpecialPredictionMessages.ValidationFailed);

        if (await IsClosedAsync(tournamentId, cancellationToken))
            return PredictionResult.Conflict<SpecialPredictionDto>(SpecialPredictionMessages.Closed);

        var championTeamId = request.ChampionTeamId!.Value;

        var prediction = await _predictions.GetSpecialAsync(leagueId, userId, cancellationToken);
        if (prediction is null)
        {
            prediction = new SpecialPrediction
            {
                LeagueId = leagueId,
                UserId = userId,
                TournamentId = tournamentId,
                ChampionTeamId = championTeamId,
                TopScorerName = topScorerName
            };
            await _predictions.AddSpecialAsync(prediction, cancellationToken);
        }
        else
        {
            prediction.ChampionTeamId = championTeamId;
            prediction.TopScorerName = topScorerName;
            await _predictions.UpdateSpecialAsync(prediction, cancellationToken);
        }

        return PredictionResult.Success(ToDto(prediction));
    }

    // Campeón y goleador del usuario en la liga. Si todavía no eligió, responde "no encontrado" con su propio mensaje.
    public async Task<PredictionResult<SpecialPredictionDto>> GetMineAsync(
        int userId, int leagueId, CancellationToken cancellationToken = default)
    {
        if (await GetLeagueForMemberAsync(userId, leagueId, cancellationToken) is null)
            return PredictionResult.NotFound<SpecialPredictionDto>(LeagueMessages.LeagueNotFound);

        var prediction = await _predictions.GetSpecialAsync(leagueId, userId, cancellationToken);
        return prediction is null
            ? PredictionResult.NotFound<SpecialPredictionDto>(SpecialPredictionMessages.NotChosenYet)
            : PredictionResult.Success(ToDto(prediction));
    }

    // Campeón y goleador de todos los miembros. Antes del cierre están ocultos para que nadie copie.
    public async Task<PredictionResult<IReadOnlyList<MemberSpecialPredictionDto>>> ListByLeagueAsync(
        int userId, int leagueId, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueForMemberAsync(userId, leagueId, cancellationToken);
        if (league is null)
            return PredictionResult.NotFound<IReadOnlyList<MemberSpecialPredictionDto>>(LeagueMessages.LeagueNotFound);

        if (!await IsClosedAsync(GetTournamentId(league), cancellationToken))
            return PredictionResult.Forbidden<IReadOnlyList<MemberSpecialPredictionDto>>(SpecialPredictionMessages.Hidden);

        var predictions = await _predictions.ListSpecialByLeagueAsync(leagueId, cancellationToken);
        IReadOnlyList<MemberSpecialPredictionDto> dtos = predictions
            .OrderBy(p => p.User.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.UserId)
            .Select(p => new MemberSpecialPredictionDto(
                p.UserId,
                p.User.DisplayName,
                new TeamDto(p.ChampionTeam.Id, p.ChampionTeam.Name, p.ChampionTeam.Code),
                p.TopScorerName,
                p.Points))
            .ToList();
        return PredictionResult.Success(dtos);
    }

    private static SpecialPredictionDto ToDto(SpecialPrediction prediction) =>
        new(prediction.Id, prediction.LeagueId, prediction.ChampionTeamId, prediction.TopScorerName, prediction.Points);

    // Por ahora cada liga juega un solo torneo.
    private static int GetTournamentId(League league) => league.Tournaments.Single().TournamentId;

    private async Task<bool> IsClosedAsync(int tournamentId, CancellationToken cancellationToken)
    {
        var matches = await _tournaments.GetMatchesAsync(tournamentId, status: null, cancellationToken);
        return SpecialPredictionLock.IsClosed(matches, _timeProvider.GetUtcNow().UtcDateTime);
    }

    // Liga si existe y el usuario es miembro; si no, null (el llamador responde 404 en ambos casos).
    private async Task<League?> GetLeagueForMemberAsync(int userId, int leagueId, CancellationToken cancellationToken)
    {
        var league = await _leagues.GetByIdAsync(leagueId, cancellationToken);
        return league is not null && league.Members.Any(m => m.UserId == userId) ? league : null;
    }
}
