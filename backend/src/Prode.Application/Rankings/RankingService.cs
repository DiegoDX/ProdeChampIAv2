using Prode.Application.Leagues;
using Prode.Application.Predictions;
using Prode.Domain.Ranking;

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

    // Junta los puntos de cada miembro y delega el orden y las posiciones en RankingCalculator.
    // Un no miembro recibe lo mismo que si la liga no existiera, para no revelar que existe.
    public async Task<LeagueResult<IReadOnlyList<RankingEntryDto>>> GetAsync(
        int userId, int leagueId, CancellationToken cancellationToken = default)
    {
        var league = await _leagues.GetByIdAsync(leagueId, cancellationToken);
        if (league is null || league.Members.All(m => m.UserId != userId))
            return LeagueResult.NotFound<IReadOnlyList<RankingEntryDto>>(LeagueMessages.LeagueNotFound);

        var predictions = await _predictions.ListByLeagueAsync(leagueId, cancellationToken);
        var specials = await _predictions.ListSpecialByLeagueAsync(leagueId, cancellationToken);

        var matchPointsByUser = predictions.ToLookup(p => p.UserId, p => p.Points);
        var specialPointsByUser = specials.ToLookup(s => s.UserId, s => s.Points);

        // Se parte de los miembros: quien no pronosticó nada aparece con 0 puntos.
        var members = league.Members.Select(m => new RankingMember(
            m.UserId,
            m.User.DisplayName,
            matchPointsByUser[m.UserId].ToList(),
            specialPointsByUser[m.UserId].ToList()));

        IReadOnlyList<RankingEntryDto> ranking = RankingCalculator.Calculate(members)
            .Select(e => new RankingEntryDto(e.Position, e.UserId, e.DisplayName, e.TotalPoints, e.ExactHits, e.OutcomeHits))
            .ToList();

        return LeagueResult.Success(ranking);
    }
}
