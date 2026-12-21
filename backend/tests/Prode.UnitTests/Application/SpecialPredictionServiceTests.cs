using Microsoft.Extensions.Time.Testing;
using Prode.Application.Leagues;
using Prode.Application.Predictions;
using Prode.Application.SpecialPredictions;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;

namespace Prode.UnitTests.Application;

// Prueba el pronóstico de campeón y goleador (issue #12) con repositorios en memoria y un reloj falso.
// El campeón y el goleador se cierran al comenzar el primer partido del torneo (comparación en UTC).
//
// Manejo del reloj: FakeTimeProvider no permite retroceder ("Cannot go back in time"). Por eso el reloj
// arranca en ClockStart, anterior a todos los instantes que usan los tests, y cada test lo mueve solo
// hacia adelante con MoveClockTo. xUnit crea una instancia de la clase por test, así que cada test
// empieza con un reloj nuevo.
public sealed class SpecialPredictionServiceTests
{
    private const int AnaId = 1;
    private const int BetoId = 2;
    private const int OutsiderId = 3;
    private const int LeagueId = 100;
    private const int OtherLeagueId = 101;
    private const int TournamentId = 10;
    private const int OtherTournamentId = 11;

    private const int AtlId = 1;
    private const int BorId = 2;
    private const int CesId = 3;
    private const int DunId = 4;
    private const int ForeignTeamId = 5; // juega solo en otro torneo
    private const int UnknownTeamId = 9999;

    // El primer partido del torneo es el de FirstKickoff, aunque se cargue en el medio de la lista.
    private static readonly DateTime FirstKickoff = new(2026, 6, 15, 19, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SecondKickoff = new(2026, 6, 15, 22, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ThirdKickoff = new(2026, 6, 20, 19, 0, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset AtFirstKickoff = new(FirstKickoff);
    private static readonly DateTimeOffset OneSecondBeforeFirstKickoff = AtFirstKickoff.AddSeconds(-1);

    // Anterior a todos los instantes de los tests: desde aquí el reloj solo avanza.
    private static readonly DateTimeOffset ClockStart = AtFirstKickoff.AddDays(-30);

    private readonly FakeLeagueRepository _leagues = new();
    private readonly FakeTournamentRepository _tournaments = new();
    private readonly FakePredictionRepository _predictions;
    private readonly FakeTimeProvider _time = new(ClockStart);
    private readonly SpecialPredictionService _service;

    public SpecialPredictionServiceTests()
    {
        var atl = new Team { Id = AtlId, Name = "Atlántida", Code = "ATL" };
        var bor = new Team { Id = BorId, Name = "Borealia", Code = "BOR" };
        var ces = new Team { Id = CesId, Name = "Costa Esmeralda", Code = "CES" };
        var dun = new Team { Id = DunId, Name = "Dunas del Sur", Code = "DUN" };
        var far = new Team { Id = ForeignTeamId, Name = "Farallón", Code = "FAR" };
        _tournaments.Teams[TournamentId] = [AtlId, BorId, CesId, DunId];
        _tournaments.Teams[OtherTournamentId] = [ForeignTeamId, AtlId];

        // Orden de carga distinto al orden por fecha: el primero de la lista NO es el primer partido.
        _tournaments.Matches.Add(NewMatch(1001, TournamentId, ces, dun, SecondKickoff));
        _tournaments.Matches.Add(NewMatch(1000, TournamentId, atl, bor, FirstKickoff));
        _tournaments.Matches.Add(NewMatch(1002, TournamentId, atl, ces, ThirdKickoff));
        _tournaments.Matches.Add(NewMatch(2000, OtherTournamentId, far, atl, FirstKickoff.AddDays(-10)));

        _predictions = new FakePredictionRepository(_leagues, [atl, bor, ces, dun, far]);

        SeedLeague(LeagueId, TournamentId, AnaId, BetoId);
        SeedLeague(OtherLeagueId, TournamentId, AnaId, BetoId);

        _service = new SpecialPredictionService(_leagues, _tournaments, _predictions, _time);
    }

    private static Match NewMatch(int id, int tournamentId, Team home, Team away, DateTime kickoffUtc) => new()
    {
        Id = id,
        TournamentId = tournamentId,
        HomeTeamId = home.Id,
        HomeTeam = home,
        AwayTeamId = away.Id,
        AwayTeam = away,
        KickoffUtc = kickoffUtc,
        Stage = MatchStage.Group,
        Status = MatchStatus.Scheduled
    };

    private void SeedLeague(int id, int tournamentId, params int[] memberIds) =>
        _leagues.Leagues.Add(new League
        {
            Id = id,
            Name = $"Liga {id}",
            InviteCode = $"CODE{id}",
            OwnerUserId = memberIds[0],
            CreatedAtUtc = FirstKickoff.AddDays(-60),
            Tournaments = [new LeagueTournament { LeagueId = id, TournamentId = tournamentId }],
            Members = memberIds
                .Select(userId => new LeagueMember
                {
                    LeagueId = id,
                    UserId = userId,
                    User = new User { Id = userId, DisplayName = $"Usuario {userId}", Email = $"u{userId}@prode.test" },
                    JoinedAtUtc = FirstKickoff.AddDays(-60)
                })
                .ToList()
        });

    // Mueve el reloj hacia adelante. Todos los instantes usados son posteriores a ClockStart.
    private void MoveClockTo(DateTimeOffset instant) => _time.SetUtcNow(instant);

    private SpecialPrediction SeedSpecial(int leagueId, int userId, int championTeamId, string topScorerName, int? points = null)
    {
        var special = new SpecialPrediction
        {
            Id = _predictions.Specials.Count + 1,
            LeagueId = leagueId,
            UserId = userId,
            TournamentId = TournamentId,
            ChampionTeamId = championTeamId,
            TopScorerName = topScorerName,
            Points = points
        };
        _predictions.Specials.Add(special);
        return special;
    }

    private Task<PredictionResult<SpecialPredictionDto>> UpsertAsync(
        int userId, int? championTeamId, string? topScorerName, int leagueId = LeagueId) =>
        _service.UpsertAsync(userId, leagueId, new UpsertSpecialPredictionRequest(championTeamId, topScorerName));

    private static (int ChampionTeamId, string TopScorerName) Picks(SpecialPrediction special) =>
        (special.ChampionTeamId, special.TopScorerName);

    // --- Cargar: cierre al comenzar el primer partido del torneo ---

    [Fact]
    public async Task Upsert_OneSecondBeforeFirstKickoff_CreatesPrediction()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, "Messi");

        Assert.True(result.Succeeded);
        var stored = Assert.Single(_predictions.Specials);
        Assert.Equal((LeagueId, AnaId, TournamentId, AtlId, "Messi"), (stored.LeagueId, stored.UserId, stored.TournamentId, stored.ChampionTeamId, stored.TopScorerName));
        Assert.Null(stored.Points);
        Assert.Equal(new SpecialPredictionDto(stored.Id, LeagueId, AtlId, "Messi", null), result.Value);
    }

    [Fact]
    public async Task Upsert_AtExactFirstKickoff_ReturnsConflictAndSavesNothing()
    {
        MoveClockTo(AtFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, "Messi");

        Assert.Equal(PredictionError.Conflict, result.Error);
        Assert.Equal(SpecialPredictionMessages.Closed, result.Message);
        Assert.Null(result.Value);
        Assert.Empty(_predictions.Specials);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(60 * 60 * 3)] // con el primer partido terminado y el segundo en juego
    [InlineData(60 * 60 * 24 * 10)] // con todos los partidos del torneo ya jugados
    public async Task Upsert_AfterFirstKickoff_ReturnsConflictAndSavesNothing(int secondsAfterKickoff)
    {
        MoveClockTo(AtFirstKickoff.AddSeconds(secondsAfterKickoff));

        var result = await UpsertAsync(AnaId, AtlId, "Messi");

        Assert.Equal(PredictionError.Conflict, result.Error);
        Assert.Equal(SpecialPredictionMessages.Closed, result.Message);
        Assert.Empty(_predictions.Specials);
    }

    // El primer partido se decide por la hora de inicio más temprana, no por el orden en que se cargaron.
    // El partido que viene primero en la lista empieza a las 22:00: si se usara ese, a las 19:00 seguiría abierto.
    [Fact]
    public async Task Upsert_FirstMatchInLoadOrderIsNotTheEarliest_ClosesAtEarliestKickoff()
    {
        Assert.NotEqual(FirstKickoff, _tournaments.Matches[0].KickoffUtc);
        MoveClockTo(AtFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, "Messi");

        Assert.Equal(PredictionError.Conflict, result.Error);
        Assert.Empty(_predictions.Specials);
    }

    // Un partido de otro torneo, más temprano, no adelanta el cierre de este torneo.
    [Fact]
    public async Task Upsert_EarlierMatchInOtherTournament_DoesNotCloseThisTournament()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff.AddDays(-5));

        var result = await UpsertAsync(AnaId, AtlId, "Messi");

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Upsert_EditOneSecondBeforeFirstKickoff_ReplacesChampionAndScorer()
    {
        var existing = SeedSpecial(LeagueId, AnaId, AtlId, "Messi");
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, BorId, "Haaland");

        Assert.True(result.Succeeded);
        var stored = Assert.Single(_predictions.Specials);
        Assert.Same(existing, stored);
        Assert.Equal((BorId, "Haaland"), Picks(stored));
        Assert.Equal(new SpecialPredictionDto(existing.Id, LeagueId, BorId, "Haaland", null), result.Value);
    }

    [Fact]
    public async Task Upsert_EditAtExactFirstKickoff_ReturnsConflictAndKeepsOriginal()
    {
        var existing = SeedSpecial(LeagueId, AnaId, AtlId, "Messi");
        MoveClockTo(AtFirstKickoff);

        var result = await UpsertAsync(AnaId, BorId, "Haaland");

        Assert.Equal(PredictionError.Conflict, result.Error);
        Assert.Equal((AtlId, "Messi"), Picks(existing));
    }

    [Fact]
    public async Task Upsert_TwiceBeforeClose_KeepsASingleRowPerUserAndLeague()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        await UpsertAsync(AnaId, AtlId, "Messi");
        var result = await UpsertAsync(AnaId, CesId, "Mbappé");

        Assert.True(result.Succeeded);
        Assert.Equal((CesId, "Mbappé"), Picks(Assert.Single(_predictions.Specials)));
    }

    // Cada liga tiene su propio pronóstico especial.
    [Fact]
    public async Task Upsert_SameUserInTwoLeagues_KeepsIndependentPredictions()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        await UpsertAsync(AnaId, AtlId, "Messi", LeagueId);
        await UpsertAsync(AnaId, BorId, "Haaland", OtherLeagueId);

        Assert.Equal((AtlId, "Messi"), Picks(_predictions.Specials.Single(s => s.LeagueId == LeagueId)));
        Assert.Equal((BorId, "Haaland"), Picks(_predictions.Specials.Single(s => s.LeagueId == OtherLeagueId)));
    }

    // --- Goleador: obligatorio, sin espacios al inicio ni al final, hasta 100 caracteres ---

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Upsert_EmptyOrBlankTopScorer_ReturnsValidationErrorAndSavesNothing(string? topScorerName)
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, topScorerName);

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal(SpecialPredictionMessages.ValidationFailed, result.Message);
        Assert.Equal([SpecialPredictionMessages.TopScorerRequired], result.ValidationErrors["topScorerName"]);
        Assert.Empty(_predictions.Specials);
    }

    [Fact]
    public async Task Upsert_TopScorerOf100Characters_Succeeds()
    {
        var name = new string('a', 100);
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, name);

        Assert.True(result.Succeeded);
        Assert.Equal(name, Assert.Single(_predictions.Specials).TopScorerName);
    }

    [Fact]
    public async Task Upsert_TopScorerOf101Characters_ReturnsValidationErrorAndSavesNothing()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, new string('a', 101));

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal([SpecialPredictionMessages.TopScorerTooLong], result.ValidationErrors["topScorerName"]);
        Assert.Empty(_predictions.Specials);
    }

    [Fact]
    public async Task Upsert_TopScorerWithSurroundingSpaces_StoresItTrimmed()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, "  Lionel Messi \t");

        Assert.True(result.Succeeded);
        Assert.Equal("Lionel Messi", Assert.Single(_predictions.Specials).TopScorerName);
        Assert.Equal("Lionel Messi", result.Value!.TopScorerName);
    }

    // El largo se mide después de recortar los espacios: 100 caracteres con espacios alrededor son válidos.
    [Fact]
    public async Task Upsert_TopScorerOf100CharactersPlusSurroundingSpaces_Succeeds()
    {
        var name = new string('a', 100);
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, $"  {name}  ");

        Assert.True(result.Succeeded);
        Assert.Equal(name, Assert.Single(_predictions.Specials).TopScorerName);
    }

    [Fact]
    public async Task Upsert_TopScorerOf101CharactersAfterTrim_ReturnsValidationError()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, $"  {new string('a', 101)}  ");

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal([SpecialPredictionMessages.TopScorerTooLong], result.ValidationErrors["topScorerName"]);
    }

    // --- Campeón: obligatorio y del torneo de la liga ---

    [Fact]
    public async Task Upsert_MissingChampion_ReturnsValidationErrorAndSavesNothing()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, null, "Messi");

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal([SpecialPredictionMessages.ChampionRequired], result.ValidationErrors["championTeamId"]);
        Assert.Empty(_predictions.Specials);
    }

    [Theory]
    [InlineData(ForeignTeamId)] // juega solo en otro torneo
    [InlineData(UnknownTeamId)] // no existe
    public async Task Upsert_ChampionNotInLeagueTournament_ReturnsValidationErrorAndSavesNothing(int championTeamId)
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, championTeamId, "Messi");

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal(SpecialPredictionMessages.ValidationFailed, result.Message);
        Assert.Equal([SpecialPredictionMessages.ChampionNotInTournament], result.ValidationErrors["championTeamId"]);
        Assert.Empty(_predictions.Specials);
    }

    // Un equipo que juega en dos torneos sí es válido para el torneo de la liga.
    [Fact]
    public async Task Upsert_ChampionThatAlsoPlaysInOtherTournament_Succeeds()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, AtlId, "Messi");

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Upsert_ChampionAndTopScorerInvalid_ReportsBothFields()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(AnaId, ForeignTeamId, " ");

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal(["championTeamId", "topScorerName"], result.ValidationErrors.Keys.Order());
        Assert.Empty(_predictions.Specials);
    }

    // --- Pertenencia a la liga ---

    [Theory]
    [InlineData(OutsiderId, LeagueId)] // no miembro
    [InlineData(AnaId, 9999)] // la liga no existe
    public async Task Upsert_NonMemberOrUnknownLeague_ReturnsLeagueNotFoundAndSavesNothing(int userId, int leagueId)
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await UpsertAsync(userId, AtlId, "Messi", leagueId);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
        Assert.Empty(_predictions.Specials);
    }

    // A un no miembro no se le revela nada más de la liga, tampoco que el torneo ya empezó.
    [Fact]
    public async Task Upsert_NonMemberAfterClose_ReturnsLeagueNotFoundNotConflict()
    {
        MoveClockTo(AtFirstKickoff);

        var result = await UpsertAsync(OutsiderId, AtlId, "Messi");

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
    }

    // --- Ver el propio pronóstico ---

    [Fact]
    public async Task GetMine_WithPrediction_ReturnsOwnPredictionOfThatLeagueOnly()
    {
        var mine = SeedSpecial(LeagueId, AnaId, AtlId, "Messi");
        SeedSpecial(LeagueId, BetoId, BorId, "Haaland");
        SeedSpecial(OtherLeagueId, AnaId, CesId, "Mbappé");

        var result = await _service.GetMineAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Equal(new SpecialPredictionDto(mine.Id, LeagueId, AtlId, "Messi", null), result.Value);
    }

    // Después del cierre el propio pronóstico se sigue viendo (en solo lectura), con sus puntos.
    [Fact]
    public async Task GetMine_AfterClose_StillReturnsPredictionWithPoints()
    {
        var mine = SeedSpecial(LeagueId, AnaId, AtlId, "Messi", points: 20);
        MoveClockTo(AtFirstKickoff.AddDays(40));

        var result = await _service.GetMineAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Equal(new SpecialPredictionDto(mine.Id, LeagueId, AtlId, "Messi", 20), result.Value);
    }

    [Fact]
    public async Task GetMine_WithoutPrediction_ReturnsNotFoundWithSpanishMessage()
    {
        SeedSpecial(LeagueId, BetoId, BorId, "Haaland");

        var result = await _service.GetMineAsync(AnaId, LeagueId);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(SpecialPredictionMessages.NotChosenYet, result.Message);
        Assert.Null(result.Value);
    }

    [Theory]
    [InlineData(OutsiderId, LeagueId)]
    [InlineData(AnaId, 9999)]
    public async Task GetMine_NonMemberOrUnknownLeague_ReturnsLeagueNotFound(int userId, int leagueId)
    {
        var result = await _service.GetMineAsync(userId, leagueId);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
    }

    // --- Pronósticos de los demás: ocultos hasta el cierre ---

    [Fact]
    public async Task ListByLeague_OneSecondBeforeFirstKickoff_ReturnsForbiddenAndHidesEverything()
    {
        SeedSpecial(LeagueId, AnaId, AtlId, "Messi");
        SeedSpecial(LeagueId, BetoId, BorId, "Haaland");
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await _service.ListByLeagueAsync(AnaId, LeagueId);

        Assert.Equal(PredictionError.Forbidden, result.Error);
        Assert.Equal(SpecialPredictionMessages.Hidden, result.Message);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task ListByLeague_AtExactFirstKickoff_ReturnsMembersPredictionsOrderedByName()
    {
        SeedSpecial(LeagueId, BetoId, BorId, "Haaland", points: 10);
        SeedSpecial(LeagueId, AnaId, AtlId, "Messi");
        SeedSpecial(OtherLeagueId, AnaId, CesId, "Mbappé"); // otra liga: no aparece
        MoveClockTo(AtFirstKickoff);

        var result = await _service.ListByLeagueAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Equal(
            [
                new MemberSpecialPredictionDto(AnaId, "Usuario 1", new TeamDto(AtlId, "Atlántida", "ATL"), "Messi", null),
                new MemberSpecialPredictionDto(BetoId, "Usuario 2", new TeamDto(BorId, "Borealia", "BOR"), "Haaland", 10)
            ],
            result.Value!);
    }

    [Fact]
    public async Task ListByLeague_AfterClose_ReturnsMembersPredictions()
    {
        SeedSpecial(LeagueId, BetoId, BorId, "Haaland");
        MoveClockTo(AtFirstKickoff.AddHours(1));

        var result = await _service.ListByLeagueAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Equal([BetoId], result.Value!.Select(p => p.UserId));
    }

    [Fact]
    public async Task ListByLeague_AfterCloseWithoutPredictions_ReturnsEmptyList()
    {
        MoveClockTo(AtFirstKickoff);

        var result = await _service.ListByLeagueAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Empty(result.Value!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ListByLeague_NonMember_ReturnsLeagueNotFoundBeforeAndAfterClose(bool afterClose)
    {
        SeedSpecial(LeagueId, AnaId, AtlId, "Messi");
        MoveClockTo(afterClose ? AtFirstKickoff : OneSecondBeforeFirstKickoff);

        var result = await _service.ListByLeagueAsync(OutsiderId, LeagueId);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
        Assert.Null(result.Value);
    }

    // --- Mensajes en español ---

    public static TheoryData<string> AllMessages =>
    [
        SpecialPredictionMessages.ValidationFailed,
        SpecialPredictionMessages.ChampionRequired,
        SpecialPredictionMessages.ChampionNotInTournament,
        SpecialPredictionMessages.TopScorerRequired,
        SpecialPredictionMessages.TopScorerTooLong,
        SpecialPredictionMessages.Closed,
        SpecialPredictionMessages.Hidden,
        SpecialPredictionMessages.NotChosenYet
    ];

    // Control mínimo de idioma: cada mensaje contiene una palabra en español del dominio.
    [Theory]
    [MemberData(nameof(AllMessages))]
    public void Messages_AreInSpanish(string message)
    {
        string[] spanishWords = ["campeón", "goleador", "pronóstico", "torneo", "equipo"];

        Assert.Contains(spanishWords, w => message.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    // Repositorio de ligas en memoria: solo las lecturas que usa el caso de uso.
    private sealed class FakeLeagueRepository : ILeagueRepository
    {
        public List<League> Leagues { get; } = [];

        public Task<League?> GetByIdAsync(int leagueId, CancellationToken cancellationToken) =>
            Task.FromResult(Leagues.SingleOrDefault(l => l.Id == leagueId));

        public Task<IReadOnlyList<League>> ListByMemberAsync(int userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> InviteCodeExistsAsync(string inviteCode, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<League?> GetByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(League league, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddMemberAsync(LeagueMember member, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    // Repositorio de torneos en memoria. Los partidos se devuelven en el orden en que se cargaron
    // (sin ordenar por fecha) para que el caso de uso decida cuál es el primero.
    private sealed class FakeTournamentRepository : ITournamentRepository
    {
        public List<Match> Matches { get; } = [];
        public Dictionary<int, int[]> Teams { get; } = [];

        public Task<IReadOnlyList<Match>> GetMatchesAsync(int tournamentId, MatchStatus? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Match>>(Matches
                .Where(m => m.TournamentId == tournamentId && (status is null || m.Status == status))
                .ToList());

        public Task<bool> HasTeamAsync(int tournamentId, int teamId, CancellationToken cancellationToken) =>
            Task.FromResult(Teams.TryGetValue(tournamentId, out var teams) && teams.Contains(teamId));

        public Task<Tournament?> GetByIdAsync(int tournamentId, CancellationToken cancellationToken) =>
            Task.FromResult<Tournament?>(new Tournament { Id = tournamentId, Name = $"Torneo {tournamentId}" });

        public Task<bool> ExistsAsync(int tournamentId, CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<Match?> GetMatchByIdAsync(int matchId, CancellationToken cancellationToken) =>
            Task.FromResult(Matches.SingleOrDefault(m => m.Id == matchId));

        public Task SaveMatchResultAsync(Match match, IReadOnlyCollection<Prediction> predictions, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<string>> ListTopScorerNamesAsync(int tournamentId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SaveFinalResultAsync(
            Tournament tournament,
            IReadOnlyCollection<string> topScorerNames,
            IReadOnlyCollection<SpecialPrediction> specialPredictions,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Team>> GetTeamsByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(Tournament tournament, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Tournament>> ListAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    // Repositorio de pronósticos en memoria: asigna ids al guardar y, al listar, completa el usuario y
    // el equipo campeón de cada pronóstico como lo haría un Include en la base.
    private sealed class FakePredictionRepository(FakeLeagueRepository leagues, IReadOnlyList<Team> teams) : IPredictionRepository
    {
        public List<SpecialPrediction> Specials { get; } = [];

        public Task<SpecialPrediction?> GetSpecialAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
            Task.FromResult(Specials.SingleOrDefault(s => s.LeagueId == leagueId && s.UserId == userId));

        public Task AddSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken)
        {
            prediction.Id = Specials.Count == 0 ? 1 : Specials.Max(s => s.Id) + 1;
            Specials.Add(prediction);
            return Task.CompletedTask;
        }

        // El pronóstico devuelto por GetSpecialAsync es la misma instancia guardada: los cambios ya quedan aplicados.
        public Task UpdateSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken)
        {
            Assert.Contains(prediction, Specials);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SpecialPrediction>>(Specials
                .Where(s => s.LeagueId == leagueId)
                .Select(Load)
                .ToList());

        public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByTournamentAsync(int tournamentId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Prediction?> GetAsync(int leagueId, int userId, int matchId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(Prediction prediction, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task UpdateAsync(Prediction prediction, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Prediction>> ListByUserAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Prediction>> ListByMatchAsync(int leagueId, int matchId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Prediction>> ListAllByMatchAsync(int matchId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Prediction>> ListByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        private SpecialPrediction Load(SpecialPrediction special)
        {
            special.User = leagues.Leagues
                .SelectMany(l => l.Members)
                .First(m => m.UserId == special.UserId)
                .User;
            special.ChampionTeam = teams.Single(t => t.Id == special.ChampionTeamId);
            return special;
        }
    }
}
