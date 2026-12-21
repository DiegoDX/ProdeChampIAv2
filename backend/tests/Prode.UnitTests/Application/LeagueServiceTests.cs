using Microsoft.Extensions.Time.Testing;
using Prode.Application.Leagues;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;

namespace Prode.UnitTests.Application;

// Prueba los casos de uso de ligas con repositorios en memoria, un generador de códigos controlado y un reloj falso.
public sealed class LeagueServiceTests
{
    private const int OwnerId = 1;
    private const int OtherUserId = 2;
    private const int ThirdUserId = 3;
    private const int UpcomingTournamentId = 10;
    private const int InProgressTournamentId = 11;
    private const int FinishedTournamentId = 12;

    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeLeagueRepository _leagues = new();
    private readonly FakeTournamentRepository _tournaments = new();
    private readonly FakeInviteCodeGenerator _codes = new();
    private readonly FakeTimeProvider _time = new(Now);
    private readonly LeagueService _service;

    public LeagueServiceTests()
    {
        _tournaments.Add(new Tournament { Id = UpcomingTournamentId, Name = "Copa Próxima", Status = TournamentStatus.Upcoming });
        _tournaments.Add(new Tournament { Id = InProgressTournamentId, Name = "Copa en Juego", Status = TournamentStatus.InProgress });
        _tournaments.Add(new Tournament { Id = FinishedTournamentId, Name = "Copa Terminada", Status = TournamentStatus.Finished });
        _service = new LeagueService(_leagues, _tournaments, _codes, _time);
    }

    private static CreateLeagueRequest ValidCreateRequest(string name = "Los Pibes") => new(name, UpcomingTournamentId);

    private async Task<LeagueDto> CreateLeagueAsync(string code = "ABCD2345", int ownerId = OwnerId)
    {
        _codes.Enqueue(code);
        var result = await _service.CreateAsync(ownerId, ValidCreateRequest());
        Assert.True(result.Succeeded);
        return result.Value!;
    }

    // Liga guardada directamente en el repositorio, con los usuarios cargados como lo haría la base.
    private League SeedLeague(int id, string code, int ownerId, params int[] otherMemberIds)
    {
        var league = new League
        {
            Id = id,
            Name = $"Liga {id}",
            InviteCode = code,
            OwnerUserId = ownerId,
            CreatedAtUtc = Now.UtcDateTime.AddDays(-1),
            Tournaments = [new LeagueTournament { LeagueId = id, TournamentId = UpcomingTournamentId }],
            Members = new[] { ownerId }.Concat(otherMemberIds)
                .Select(userId => new LeagueMember
                {
                    LeagueId = id,
                    UserId = userId,
                    User = new User { Id = userId, DisplayName = $"Usuario {userId}", Email = $"u{userId}@prode.test" },
                    JoinedAtUtc = Now.UtcDateTime.AddDays(-1)
                })
                .ToList()
        };
        _leagues.Leagues.Add(league);
        return league;
    }

    // --- Crear liga ---

    [Fact]
    public async Task Create_ValidRequest_CreatorIsOwnerAndOnlyMember()
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, ValidCreateRequest());

        Assert.True(result.Succeeded);
        var league = Assert.Single(_leagues.Leagues);
        Assert.Equal(OwnerId, league.OwnerUserId);
        var member = Assert.Single(league.Members);
        Assert.Equal(OwnerId, member.UserId);
    }

    [Fact]
    public async Task Create_ValidRequest_StoresNameTournamentCodeAndUtcTimes()
    {
        _codes.Enqueue("ABCD2345");

        await _service.CreateAsync(OwnerId, ValidCreateRequest("Los Pibes"));

        var league = _leagues.Leagues.Single();
        Assert.Equal("Los Pibes", league.Name);
        Assert.Equal("ABCD2345", league.InviteCode);
        Assert.Equal(UpcomingTournamentId, Assert.Single(league.Tournaments).TournamentId);
        Assert.True(league.IsActive);
        Assert.Equal(Now.UtcDateTime, league.CreatedAtUtc);
        Assert.Equal(Now.UtcDateTime, league.Members.Single().JoinedAtUtc);
    }

    [Fact]
    public async Task Create_ValidRequest_ReturnsLeagueWithInviteCode()
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, ValidCreateRequest("Los Pibes"));

        var league = _leagues.Leagues.Single();
        Assert.Equal(new LeagueDto(league.Id, "Los Pibes", "ABCD2345", UpcomingTournamentId, OwnerId, 1), result.Value);
    }

    [Fact]
    public async Task Create_TournamentInProgress_IsAllowed()
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, new CreateLeagueRequest("Los Pibes", InProgressTournamentId));

        Assert.True(result.Succeeded);
        Assert.Single(_leagues.Leagues);
    }

    // El código debe ser único: si el generado ya existe, se pide otro.
    [Fact]
    public async Task Create_GeneratedCodeAlreadyExists_UsesAnotherCode()
    {
        SeedLeague(50, "TAKEN234", OtherUserId);
        _codes.Enqueue("TAKEN234");
        _codes.Enqueue("FREE2345");

        var result = await _service.CreateAsync(OwnerId, ValidCreateRequest());

        Assert.True(result.Succeeded);
        Assert.Equal("FREE2345", result.Value!.InviteCode);
        Assert.Equal(2, _leagues.Leagues.Select(l => l.InviteCode).Distinct().Count());
    }

    [Fact]
    public async Task Create_FinishedTournament_ReturnsValidationErrorAndSavesNothing()
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, new CreateLeagueRequest("Los Pibes", FinishedTournamentId));

        Assert.Equal(LeagueError.Validation, result.Error);
        Assert.Equal([LeagueMessages.TournamentFinished], result.ValidationErrors["tournamentId"]);
        Assert.Empty(_leagues.Leagues);
    }

    [Fact]
    public async Task Create_UnknownTournament_ReturnsNotFoundAndSavesNothing()
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, new CreateLeagueRequest("Los Pibes", 999));

        Assert.Equal(LeagueError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.TournamentNotFound, result.Message);
        Assert.Empty(_leagues.Leagues);
    }

    [Fact]
    public async Task Create_MissingTournament_ReturnsValidationErrorAndSavesNothing()
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, new CreateLeagueRequest("Los Pibes", null));

        Assert.Equal(LeagueError.Validation, result.Error);
        Assert.Equal([LeagueMessages.TournamentRequired], result.ValidationErrors["tournamentId"]);
        Assert.Empty(_leagues.Leagues);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(50)]
    public async Task Create_NameAtLengthLimit_IsAccepted(int length)
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, ValidCreateRequest(new string('L', length)));

        Assert.True(result.Succeeded);
        Assert.Equal(length, _leagues.Leagues.Single().Name.Length);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(51)]
    public async Task Create_NameOutsideLengthLimit_ReturnsValidationErrorAndSavesNothing(int length)
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, ValidCreateRequest(new string('L', length)));

        Assert.Equal(LeagueError.Validation, result.Error);
        Assert.Equal([LeagueMessages.NameLength], result.ValidationErrors["name"]);
        Assert.Empty(_leagues.Leagues);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_MissingName_ReturnsValidationErrorAndSavesNothing(string? name)
    {
        _codes.Enqueue("ABCD2345");

        var result = await _service.CreateAsync(OwnerId, new CreateLeagueRequest(name, UpcomingTournamentId));

        Assert.Equal(LeagueError.Validation, result.Error);
        Assert.Equal([LeagueMessages.NameLength], result.ValidationErrors["name"]);
        Assert.Empty(_leagues.Leagues);
    }

    // --- Unirse con código ---

    [Fact]
    public async Task Join_ValidCode_AddsUserAsMemberAndReturnsLeague()
    {
        var created = await CreateLeagueAsync("ABCD2345");
        _time.Advance(TimeSpan.FromHours(1));

        var result = await _service.JoinAsync(OtherUserId, new JoinLeagueRequest("ABCD2345"));

        Assert.True(result.Succeeded);
        Assert.Equal(created with { MembersCount = 2 }, result.Value);
        var league = _leagues.Leagues.Single();
        var newMember = Assert.Single(league.Members, m => m.UserId == OtherUserId);
        Assert.Equal(Now.UtcDateTime.AddHours(1), newMember.JoinedAtUtc);
        Assert.Equal(OwnerId, league.OwnerUserId);
    }

    // La búsqueda por código no distingue mayúsculas de minúsculas.
    [Theory]
    [InlineData("abcd2345")]
    [InlineData("AbCd2345")]
    [InlineData("ABCD2345")]
    public async Task Join_CodeWithAnyCase_FindsLeague(string code)
    {
        await CreateLeagueAsync("ABCD2345");

        var result = await _service.JoinAsync(OtherUserId, new JoinLeagueRequest(code));

        Assert.True(result.Succeeded);
        Assert.Contains(_leagues.Leagues.Single().Members, m => m.UserId == OtherUserId);
    }

    [Fact]
    public async Task Join_UnknownCode_ReturnsNotFound()
    {
        await CreateLeagueAsync("ABCD2345");

        var result = await _service.JoinAsync(OtherUserId, new JoinLeagueRequest("ZZZZ9999"));

        Assert.Equal(LeagueError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.InviteCodeNotFound, result.Message);
        Assert.DoesNotContain(_leagues.Leagues.Single().Members, m => m.UserId == OtherUserId);
    }

    [Fact]
    public async Task Join_Twice_ReturnsConflictAndDoesNotDuplicateMember()
    {
        await CreateLeagueAsync("ABCD2345");
        await _service.JoinAsync(OtherUserId, new JoinLeagueRequest("ABCD2345"));

        var result = await _service.JoinAsync(OtherUserId, new JoinLeagueRequest("abcd2345"));

        Assert.Equal(LeagueError.Conflict, result.Error);
        Assert.Equal(LeagueMessages.AlreadyMember, result.Message);
        Assert.Single(_leagues.Leagues.Single().Members, m => m.UserId == OtherUserId);
    }

    // El creador ya es miembro: unirse a su propia liga también es "dos veces".
    [Fact]
    public async Task Join_OwnerJoinsOwnLeague_ReturnsConflict()
    {
        await CreateLeagueAsync("ABCD2345");

        var result = await _service.JoinAsync(OwnerId, new JoinLeagueRequest("ABCD2345"));

        Assert.Equal(LeagueError.Conflict, result.Error);
        Assert.Equal(LeagueMessages.AlreadyMember, result.Message);
        Assert.Single(_leagues.Leagues.Single().Members);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Join_MissingCode_ReturnsValidationError(string? code)
    {
        var result = await _service.JoinAsync(OtherUserId, new JoinLeagueRequest(code));

        Assert.Equal(LeagueError.Validation, result.Error);
        Assert.Equal([LeagueMessages.InviteCodeRequired], result.ValidationErrors["inviteCode"]);
    }

    // --- Mis ligas ---

    [Fact]
    public async Task ListMine_ReturnsOnlyLeaguesWhereUserIsMember()
    {
        SeedLeague(1, "AAAA2345", OwnerId);
        SeedLeague(2, "BBBB2345", OtherUserId, OwnerId);
        SeedLeague(3, "CCCC2345", OtherUserId);
        SeedLeague(4, "DDDD2345", ThirdUserId, OtherUserId);

        var leagues = await _service.ListMineAsync(OwnerId);

        Assert.Equal([1, 2], leagues.Select(l => l.Id).Order());
    }

    [Fact]
    public async Task ListMine_MapsLeagueData()
    {
        SeedLeague(2, "BBBB2345", OtherUserId, OwnerId, ThirdUserId);

        var leagues = await _service.ListMineAsync(OwnerId);

        Assert.Equal([new LeagueDto(2, "Liga 2", "BBBB2345", UpcomingTournamentId, OtherUserId, 3)], leagues);
    }

    [Fact]
    public async Task ListMine_UserWithoutLeagues_ReturnsEmptyList()
    {
        SeedLeague(1, "AAAA2345", OtherUserId);

        var leagues = await _service.ListMineAsync(OwnerId);

        Assert.Empty(leagues);
    }

    // --- Detalle de liga ---

    [Fact]
    public async Task GetDetail_Member_ReturnsLeagueWithMembers()
    {
        SeedLeague(7, "GGGG2345", OwnerId, OtherUserId);

        var result = await _service.GetDetailAsync(OtherUserId, 7);

        Assert.True(result.Succeeded);
        var detail = result.Value!;
        Assert.Equal((7, "Liga 7", "GGGG2345", UpcomingTournamentId, OwnerId),
            (detail.Id, detail.Name, detail.InviteCode, detail.TournamentId, detail.OwnerUserId));
        Assert.Equal(
            [new LeagueMemberDto(OwnerId, "Usuario 1", Now.UtcDateTime.AddDays(-1)), new LeagueMemberDto(OtherUserId, "Usuario 2", Now.UtcDateTime.AddDays(-1))],
            detail.Members.OrderBy(m => m.UserId));
    }

    // Para no revelar que la liga existe, un no miembro recibe lo mismo que si no existiera.
    [Fact]
    public async Task GetDetail_NonMember_ReturnsNotFound()
    {
        SeedLeague(7, "GGGG2345", OwnerId, OtherUserId);

        var result = await _service.GetDetailAsync(ThirdUserId, 7);

        Assert.Equal(LeagueError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task GetDetail_UnknownLeague_ReturnsNotFound()
    {
        var result = await _service.GetDetailAsync(OwnerId, 999);

        Assert.Equal(LeagueError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
    }

    // --- Mensajes en español ---

    public static TheoryData<string> AllMessages =>
    [
        LeagueMessages.ValidationFailed,
        LeagueMessages.NameLength,
        LeagueMessages.TournamentRequired,
        LeagueMessages.TournamentNotFound,
        LeagueMessages.TournamentFinished,
        LeagueMessages.InviteCodeRequired,
        LeagueMessages.InviteCodeNotFound,
        LeagueMessages.AlreadyMember,
        LeagueMessages.LeagueNotFound
    ];

    // Control mínimo de idioma: cada mensaje contiene una palabra en español del dominio.
    [Theory]
    [MemberData(nameof(AllMessages))]
    public void Messages_AreInSpanish(string message)
    {
        string[] spanishWords = ["liga", "torneo", "código", "nombre", "miembro", "datos"];

        Assert.Contains(spanishWords, w => message.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    // Repositorio de ligas en memoria: asigna ids al guardar y busca el código tal como lo recibe
    // (igual que una columna con collation sensible a mayúsculas), así el caso de uso debe normalizarlo.
    private sealed class FakeLeagueRepository : ILeagueRepository
    {
        public List<League> Leagues { get; } = [];

        public Task<bool> InviteCodeExistsAsync(string inviteCode, CancellationToken cancellationToken) =>
            Task.FromResult(Leagues.Any(l => l.InviteCode == inviteCode));

        public Task<League?> GetByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken) =>
            Task.FromResult(Leagues.SingleOrDefault(l => l.InviteCode == inviteCode));

        public Task<League?> GetByIdAsync(int leagueId, CancellationToken cancellationToken) =>
            Task.FromResult(Leagues.SingleOrDefault(l => l.Id == leagueId));

        public Task<IReadOnlyList<League>> ListByMemberAsync(int userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<League>>(Leagues.Where(l => l.Members.Any(m => m.UserId == userId)).OrderBy(l => l.Id).ToList());

        public Task AddAsync(League league, CancellationToken cancellationToken)
        {
            league.Id = Leagues.Count == 0 ? 1 : Leagues.Max(l => l.Id) + 1;
            foreach (var member in league.Members)
                member.LeagueId = league.Id;
            foreach (var tournament in league.Tournaments)
                tournament.LeagueId = league.Id;
            Leagues.Add(league);
            return Task.CompletedTask;
        }

        public Task AddMemberAsync(LeagueMember member, CancellationToken cancellationToken)
        {
            Leagues.Single(l => l.Id == member.LeagueId).Members.Add(member);
            return Task.CompletedTask;
        }
    }

    // Repositorio de torneos en memoria: solo lo que usan los casos de uso de ligas.
    private sealed class FakeTournamentRepository : ITournamentRepository
    {
        private readonly List<Tournament> _tournaments = [];

        public void Add(Tournament tournament) => _tournaments.Add(tournament);

        public Task<Tournament?> GetByIdAsync(int tournamentId, CancellationToken cancellationToken) =>
            Task.FromResult(_tournaments.SingleOrDefault(t => t.Id == tournamentId));

        public Task<bool> ExistsAsync(int tournamentId, CancellationToken cancellationToken) =>
            Task.FromResult(_tournaments.Any(t => t.Id == tournamentId));

        public Task<IReadOnlyList<Tournament>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Tournament>>(_tournaments.ToList());

        public Task<IReadOnlyList<Team>> GetTeamsByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(Tournament tournament, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Match>> GetMatchesAsync(int tournamentId, MatchStatus? status, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Match?> GetMatchByIdAsync(int matchId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> HasTeamAsync(int tournamentId, int teamId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<string>> ListTopScorerNamesAsync(int tournamentId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SaveFinalResultAsync(
            Tournament tournament,
            IReadOnlyCollection<string> topScorerNames,
            IReadOnlyCollection<SpecialPrediction> specialPredictions,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SaveMatchResultAsync(Match match, IReadOnlyCollection<Prediction> predictions, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    // Generador controlado: devuelve los códigos encolados en orden.
    private sealed class FakeInviteCodeGenerator : IInviteCodeGenerator
    {
        private readonly Queue<string> _codes = new();

        public void Enqueue(string code) => _codes.Enqueue(code);

        public string Generate() => _codes.Count > 0
            ? _codes.Dequeue()
            : throw new InvalidOperationException("El test no encoló suficientes códigos.");
    }
}
