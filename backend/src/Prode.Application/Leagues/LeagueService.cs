using Prode.Application.Tournaments;

namespace Prode.Application.Leagues;

// Casos de uso de ligas: crear, unirse con código de invitación y consultar.
// STUB (issue #7): sin implementar todavía; los tests definen el comportamiento esperado.
public sealed class LeagueService
{
    public const int NameMinLength = 3;
    public const int NameMaxLength = 50;

    public LeagueService(
        ILeagueRepository leagues,
        ITournamentRepository tournaments,
        IInviteCodeGenerator inviteCodes,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(leagues);
        ArgumentNullException.ThrowIfNull(tournaments);
        ArgumentNullException.ThrowIfNull(inviteCodes);
        ArgumentNullException.ThrowIfNull(timeProvider);
    }

    public Task<LeagueResult<LeagueDto>> CreateAsync(int userId, CreateLeagueRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public Task<LeagueResult<LeagueDto>> JoinAsync(int userId, JoinLeagueRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<LeagueDto>> ListMineAsync(int userId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public Task<LeagueResult<LeagueDetailDto>> GetDetailAsync(int userId, int leagueId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
