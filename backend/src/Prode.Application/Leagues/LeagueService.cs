using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;

namespace Prode.Application.Leagues;

// Casos de uso de ligas: crear, unirse con código de invitación y consultar.
public sealed class LeagueService
{
    public const int NameMinLength = 3;
    public const int NameMaxLength = 50;

    // Con 31^8 combinaciones una colisión es rarísima; el límite solo evita un bucle infinito
    // si el generador estuviera roto.
    private const int MaxInviteCodeAttempts = 10;

    private readonly ILeagueRepository _leagues;
    private readonly ITournamentRepository _tournaments;
    private readonly IInviteCodeGenerator _inviteCodes;
    private readonly TimeProvider _timeProvider;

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
        _leagues = leagues;
        _tournaments = tournaments;
        _inviteCodes = inviteCodes;
        _timeProvider = timeProvider;
    }

    // El creador queda como dueño y como primer miembro.
    public async Task<LeagueResult<LeagueDto>> CreateAsync(int userId, CreateLeagueRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new Dictionary<string, string[]>();
        var name = request.Name?.Trim() ?? string.Empty;

        if (name.Length is < NameMinLength or > NameMaxLength)
            errors["name"] = [LeagueMessages.NameLength];
        if (request.TournamentId is null)
            errors["tournamentId"] = [LeagueMessages.TournamentRequired];

        if (errors.Count > 0)
            return LeagueResult.Invalid<LeagueDto>(errors);

        var tournament = await _tournaments.GetByIdAsync(request.TournamentId!.Value, cancellationToken);
        if (tournament is null)
            return LeagueResult.NotFound<LeagueDto>(LeagueMessages.TournamentNotFound);

        if (tournament.Status == TournamentStatus.Finished)
        {
            return LeagueResult.Invalid<LeagueDto>(
                new Dictionary<string, string[]> { ["tournamentId"] = [LeagueMessages.TournamentFinished] },
                LeagueMessages.TournamentFinished);
        }

        var inviteCode = await GenerateUniqueInviteCodeAsync(cancellationToken);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var league = new League
        {
            Name = name,
            InviteCode = inviteCode,
            OwnerUserId = userId,
            CreatedAtUtc = now,
            IsActive = true,
            Tournaments = [new LeagueTournament { TournamentId = tournament.Id, AddedAtUtc = now }],
            Members = [new LeagueMember { UserId = userId, JoinedAtUtc = now }]
        };

        await _leagues.AddAsync(league, cancellationToken);

        return LeagueResult.Success(ToDto(league));
    }

    // El código no distingue mayúsculas de minúsculas: se normaliza antes de buscar.
    public async Task<LeagueResult<LeagueDto>> JoinAsync(int userId, JoinLeagueRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var inviteCode = request.InviteCode?.Trim() ?? string.Empty;
        if (inviteCode.Length == 0)
        {
            return LeagueResult.Invalid<LeagueDto>(
                new Dictionary<string, string[]> { ["inviteCode"] = [LeagueMessages.InviteCodeRequired] });
        }

        var league = await _leagues.GetByInviteCodeAsync(inviteCode.ToUpperInvariant(), cancellationToken);
        if (league is null)
            return LeagueResult.NotFound<LeagueDto>(LeagueMessages.InviteCodeNotFound);

        if (league.Members.Any(m => m.UserId == userId))
            return LeagueResult.Conflict<LeagueDto>(LeagueMessages.AlreadyMember);

        var member = new LeagueMember
        {
            LeagueId = league.Id,
            UserId = userId,
            JoinedAtUtc = _timeProvider.GetUtcNow().UtcDateTime
        };
        await _leagues.AddMemberAsync(member, cancellationToken);

        return LeagueResult.Success(ToDto(league));
    }

    public async Task<IReadOnlyList<LeagueDto>> ListMineAsync(int userId, CancellationToken cancellationToken = default)
    {
        var leagues = await _leagues.ListByMemberAsync(userId, cancellationToken);
        return leagues.Select(ToDto).ToList();
    }

    // Un no miembro recibe lo mismo que si la liga no existiera, para no revelar que existe.
    public async Task<LeagueResult<LeagueDetailDto>> GetDetailAsync(int userId, int leagueId, CancellationToken cancellationToken = default)
    {
        var league = await _leagues.GetByIdAsync(leagueId, cancellationToken);
        if (league is null || league.Members.All(m => m.UserId != userId))
            return LeagueResult.NotFound<LeagueDetailDto>(LeagueMessages.LeagueNotFound);

        var members = league.Members
            .OrderBy(m => m.JoinedAtUtc)
            .ThenBy(m => m.UserId)
            .Select(m => new LeagueMemberDto(m.UserId, m.User.DisplayName, m.JoinedAtUtc))
            .ToList();

        return LeagueResult.Success(new LeagueDetailDto(
            league.Id, league.Name, league.InviteCode, GetTournamentId(league), league.OwnerUserId, members));
    }

    private async Task<string> GenerateUniqueInviteCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxInviteCodeAttempts; attempt++)
        {
            var code = _inviteCodes.Generate();
            if (!await _leagues.InviteCodeExistsAsync(code, cancellationToken))
                return code;
        }

        throw new InvalidOperationException($"No se pudo generar un código de invitación único en {MaxInviteCodeAttempts} intentos.");
    }

    private static LeagueDto ToDto(League league) =>
        new(league.Id, league.Name, league.InviteCode, GetTournamentId(league), league.OwnerUserId, league.Members.Count);

    // Por ahora cada liga se crea sobre un único torneo.
    private static int GetTournamentId(League league) => league.Tournaments.Single().TournamentId;
}
