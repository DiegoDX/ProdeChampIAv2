using Microsoft.Extensions.Time.Testing;
using Prode.Application.Predictions;
using Prode.Application.Results;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;
using Prode.Domain.Scoring;

namespace Prode.UnitTests.Application;

// Prueba el resultado final del torneo (issue #12): ver los goleadores escritos, cargar o corregir campeón
// y goleadores aceptados, y calcular los puntos de los pronósticos especiales. Repositorios en memoria y reloj falso.
// Los repositorios devuelven copias (como una consulta sin seguimiento): un cambio solo queda guardado
// si el caso de uso llama a SaveFinalResultAsync.
//
// Manejo del reloj: FakeTimeProvider no permite retroceder ("Cannot go back in time"). El reloj arranca en
// ClockStart, anterior a todos los instantes de los tests, y cada test lo mueve solo hacia adelante.
public sealed class FinalResultServiceTests
{
    private const int TournamentId = 10;
    private const int OtherTournamentId = 11;
    private const int UnknownTournamentId = 9999;
    private const int LeagueId = 100;
    private const int OtherLeagueId = 101;
    private const int ForeignLeagueId = 102; // liga de otro torneo

    private const int AnaId = 1;
    private const int BetoId = 2;
    private const int CarlaId = 3;
    private const int DarioId = 4;

    private const int AtlId = 1;
    private const int BorId = 2;
    private const int CesId = 3;
    private const int DunId = 4;
    private const int ForeignTeamId = 5; // juega solo en otro torneo

    // El primer partido del torneo es el de FirstKickoff, aunque se cargue en el medio de la lista.
    private static readonly DateTime FirstKickoff = new(2026, 6, 15, 19, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SecondKickoff = new(2026, 6, 15, 22, 0, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset AtFirstKickoff = new(FirstKickoff);
    private static readonly DateTimeOffset OneSecondBeforeFirstKickoff = AtFirstKickoff.AddSeconds(-1);
    private static readonly DateTimeOffset AfterClose = AtFirstKickoff.AddDays(40);

    private static readonly DateTimeOffset ClockStart = AtFirstKickoff.AddDays(-30);

    private readonly FakeTournamentRepository _tournaments = new();
    private readonly FakePredictionRepository _predictions = new();
    private readonly FakeTimeProvider _time = new(ClockStart);
    private readonly FinalResultService _service;

    public FinalResultServiceTests()
    {
        var atl = new Team { Id = AtlId, Name = "Atlántida", Code = "ATL" };
        var bor = new Team { Id = BorId, Name = "Borealia", Code = "BOR" };
        var ces = new Team { Id = CesId, Name = "Costa Esmeralda", Code = "CES" };
        var dun = new Team { Id = DunId, Name = "Dunas del Sur", Code = "DUN" };
        _tournaments.Teams[TournamentId] = [AtlId, BorId, CesId, DunId];
        _tournaments.Teams[OtherTournamentId] = [ForeignTeamId];
        _tournaments.Stored.Add(new Tournament { Id = TournamentId, Name = "Copa Ficticia", Status = TournamentStatus.InProgress });
        _tournaments.Stored.Add(new Tournament { Id = OtherTournamentId, Name = "Otra Copa", Status = TournamentStatus.InProgress });

        // Orden de carga distinto al orden por fecha: el primero de la lista NO es el primer partido.
        _tournaments.Matches.Add(NewMatch(1001, TournamentId, ces, dun, SecondKickoff));
        _tournaments.Matches.Add(NewMatch(1000, TournamentId, atl, bor, FirstKickoff));
        _tournaments.Matches.Add(NewMatch(2000, OtherTournamentId, atl, ces, FirstKickoff.AddDays(-10)));

        // Pronósticos especiales del torneo, en dos ligas:
        _predictions.Add(LeagueId, AnaId, TournamentId, AtlId, "Messi");
        _predictions.Add(LeagueId, BetoId, TournamentId, BorId, "messi");
        _predictions.Add(LeagueId, CarlaId, TournamentId, CesId, "Lionel Messi");
        _predictions.Add(LeagueId, DarioId, TournamentId, DunId, "Haaland");
        _predictions.Add(OtherLeagueId, AnaId, TournamentId, CesId, "MESSI");
        _predictions.Add(OtherLeagueId, BetoId, TournamentId, AtlId, "Haaland");
        // Pronóstico de otro torneo: nunca se toca ni se cuenta.
        _predictions.Add(ForeignLeagueId, AnaId, OtherTournamentId, ForeignTeamId, "Messi");

        _tournaments.Predictions = _predictions;
        _service = new FinalResultService(_tournaments, _predictions, _time);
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

    private void MoveClockTo(DateTimeOffset instant) => _time.SetUtcNow(instant);

    private Task<MatchResultOutcome<FinalResultDto>> SetAsync(
        int? championTeamId, IReadOnlyList<string>? topScorerNames, int tournamentId = TournamentId) =>
        _service.SetAsync(tournamentId, new SetFinalResultRequest(championTeamId, topScorerNames));

    private int? StoredPoints(int leagueId, int userId) =>
        _predictions.Specials.Single(s => s.LeagueId == leagueId && s.UserId == userId).Points;

    private Tournament StoredTournament(int tournamentId = TournamentId) =>
        _tournaments.Stored.Single(t => t.Id == tournamentId);

    // --- Ver los goleadores escritos: solo después del cierre ---

    [Fact]
    public async Task Get_OneSecondBeforeFirstKickoff_ReturnsConflict()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await _service.GetAsync(TournamentId);

        Assert.Equal(MatchResultError.Conflict, result.Error);
        Assert.Equal(FinalResultMessages.PredictionsStillOpen, result.Message);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task Get_AtExactFirstKickoff_ReturnsWrittenNames()
    {
        MoveClockTo(AtFirstKickoff);

        var result = await _service.GetAsync(TournamentId);

        Assert.True(result.Succeeded);
        Assert.NotEmpty(result.Value!.WrittenTopScorers);
    }

    // El primer partido se decide por la hora de inicio más temprana, no por el orden de carga.
    [Fact]
    public async Task Get_FirstMatchInLoadOrderIsNotTheEarliest_ClosesAtEarliestKickoff()
    {
        Assert.NotEqual(FirstKickoff, _tournaments.Matches[0].KickoffUtc);
        MoveClockTo(AtFirstKickoff);

        var result = await _service.GetAsync(TournamentId);

        Assert.True(result.Succeeded);
    }

    // Un partido más temprano de otro torneo no abre este torneo.
    [Fact]
    public async Task Get_OnlyOtherTournamentHasStarted_ReturnsConflict()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff.AddDays(-5));

        var result = await _service.GetAsync(TournamentId);

        Assert.Equal(MatchResultError.Conflict, result.Error);
    }

    // "Messi", "messi" y "MESSI" son el mismo nombre: se cuenta una vez con su cantidad, sin importar la liga.
    // Se muestra la grafía del primero que se escribió. Orden: más escritos primero, y por nombre si empatan.
    [Fact]
    public async Task Get_AfterClose_ReturnsDistinctNamesIgnoringCaseWithCountsAcrossLeagues()
    {
        MoveClockTo(AfterClose);

        var result = await _service.GetAsync(TournamentId);

        Assert.True(result.Succeeded);
        Assert.Equal(
            [
                new WrittenTopScorerDto("Messi", 3),
                new WrittenTopScorerDto("Haaland", 2),
                new WrittenTopScorerDto("Lionel Messi", 1)
            ],
            result.Value!.WrittenTopScorers);
    }

    [Fact]
    public async Task Get_NamesDifferingOnlyInSurroundingSpaces_AreCountedTogether()
    {
        _predictions.Add(LeagueId, 5, TournamentId, AtlId, "  haaland ");
        MoveClockTo(AfterClose);

        var result = await _service.GetAsync(TournamentId);

        Assert.Equal(3, result.Value!.WrittenTopScorers.Single(w => w.Name == "Haaland").Count);
    }

    [Fact]
    public async Task Get_EqualCounts_OrdersByName()
    {
        _predictions.Specials.RemoveAll(s => s.Id != 4 && s.Id != 3); // quedan "Lionel Messi" y "Haaland", uno cada uno
        MoveClockTo(AfterClose);

        var result = await _service.GetAsync(TournamentId);

        Assert.Equal(["Haaland", "Lionel Messi"], result.Value!.WrittenTopScorers.Select(w => w.Name));
    }

    [Fact]
    public async Task Get_NoPredictionsWritten_ReturnsEmptyList()
    {
        _predictions.Specials.Clear();
        MoveClockTo(AfterClose);

        var result = await _service.GetAsync(TournamentId);

        Assert.True(result.Succeeded);
        Assert.Empty(result.Value!.WrittenTopScorers);
    }

    [Fact]
    public async Task Get_BeforeFinalResultIsSet_ReturnsNoChampionAndNoAcceptedNames()
    {
        MoveClockTo(AfterClose);

        var result = await _service.GetAsync(TournamentId);

        Assert.Null(result.Value!.ChampionTeamId);
        Assert.Empty(result.Value.TopScorerNames);
    }

    [Fact]
    public async Task Get_AfterFinalResultIsSet_ReturnsChampionAndAcceptedNames()
    {
        MoveClockTo(AfterClose);
        await SetAsync(AtlId, ["Messi", "Lionel Messi"]);

        var result = await _service.GetAsync(TournamentId);

        Assert.True(result.Succeeded);
        Assert.Equal(AtlId, result.Value!.ChampionTeamId);
        Assert.Equal(["Lionel Messi", "Messi"], result.Value.TopScorerNames.Order());
        Assert.Equal(3, result.Value.WrittenTopScorers.Count);
    }

    [Fact]
    public async Task Get_UnknownTournament_ReturnsNotFound()
    {
        MoveClockTo(AfterClose);

        var result = await _service.GetAsync(UnknownTournamentId);

        Assert.Equal(MatchResultError.NotFound, result.Error);
        Assert.Equal(FinalResultMessages.TournamentNotFound, result.Message);
    }

    // --- Cargar el resultado final: puntos de todos los pronósticos especiales, en todas las ligas ---

    [Fact]
    public async Task Set_SeveralAcceptedNames_ScoresChampionAndAnyAcceptedNameInAllLeagues()
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(AtlId, ["Messi", "Lionel Messi"]);

        Assert.True(result.Succeeded);
        Assert.Equal(20, StoredPoints(LeagueId, AnaId));        // campeón + "Messi"
        Assert.Equal(10, StoredPoints(LeagueId, BetoId));       // "messi" (otra grafía)
        Assert.Equal(10, StoredPoints(LeagueId, CarlaId));      // "Lionel Messi" (otra variante aceptada)
        Assert.Equal(0, StoredPoints(LeagueId, DarioId));
        Assert.Equal(10, StoredPoints(OtherLeagueId, AnaId));   // "MESSI"
        Assert.Equal(10, StoredPoints(OtherLeagueId, BetoId));  // solo el campeón
        Assert.Null(StoredPoints(ForeignLeagueId, AnaId));      // otro torneo: no se toca
    }

    [Fact]
    public async Task Set_SeveralAcceptedNamesMatchingSameWriter_AddsTopScorerPointsOnlyOnce()
    {
        MoveClockTo(AfterClose);

        await SetAsync(BorId, ["Messi", "MESSI", "Lionel Messi"]);

        Assert.Equal(ScoringRules.Champion + ScoringRules.TopScorer, StoredPoints(LeagueId, BetoId)); // BOR + "messi"
    }

    [Fact]
    public async Task Set_SingleAcceptedName_OtherVariantsDoNotScore()
    {
        MoveClockTo(AfterClose);

        await SetAsync(AtlId, ["Messi"]);

        Assert.Equal(0, StoredPoints(LeagueId, CarlaId)); // "Lionel Messi" no está aceptado
    }

    [Fact]
    public async Task Set_AcceptedNameWithDifferentCaseAndSpaces_StillMatches()
    {
        MoveClockTo(AfterClose);

        await SetAsync(DunId, ["  MESSI "]);

        Assert.Equal(10, StoredPoints(LeagueId, AnaId));
        Assert.Equal(10, StoredPoints(LeagueId, BetoId));
        Assert.Equal(10, StoredPoints(OtherLeagueId, AnaId));
        Assert.Equal(10, StoredPoints(LeagueId, DarioId)); // campeón DUN, escribió "Haaland": solo suma el campeón
    }

    [Fact]
    public async Task Set_EmptyAcceptedList_ScoresOnlyChampion()
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(AtlId, []);

        Assert.True(result.Succeeded);
        Assert.Equal(10, StoredPoints(LeagueId, AnaId));
        Assert.Equal(0, StoredPoints(LeagueId, BetoId));
        Assert.Equal(0, StoredPoints(LeagueId, CarlaId));
        Assert.Equal(0, StoredPoints(LeagueId, DarioId));
        Assert.Equal(0, StoredPoints(OtherLeagueId, AnaId));
        Assert.Equal(10, StoredPoints(OtherLeagueId, BetoId));
        Assert.Empty(_tournaments.AcceptedNames[TournamentId]);
        Assert.Equal(TournamentStatus.Finished, StoredTournament().Status);
    }

    // Quien no acertó nada queda con 0 puntos (calculados), no con null (sin calcular).
    [Fact]
    public async Task Set_PredictionThatHitsNothing_StoresZeroPointsNotNull()
    {
        MoveClockTo(AfterClose);

        await SetAsync(CesId, ["Otro Goleador"]);

        Assert.Equal(0, StoredPoints(LeagueId, AnaId));
        Assert.Equal(0, StoredPoints(LeagueId, DarioId));
    }

    [Fact]
    public async Task Set_AfterClose_MarksTournamentFinishedAndStoresChampionAndTrimmedNames()
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(AtlId, ["  Messi ", "Lionel Messi"]);

        Assert.True(result.Succeeded);
        var tournament = StoredTournament();
        Assert.Equal((TournamentStatus.Finished, (int?)AtlId), (tournament.Status, tournament.ChampionTeamId));
        Assert.Equal(["Lionel Messi", "Messi"], _tournaments.AcceptedNames[TournamentId].Order());
        Assert.Equal(AtlId, result.Value!.ChampionTeamId);
        Assert.Equal(["Lionel Messi", "Messi"], result.Value.TopScorerNames.Order());
        Assert.Equal(TournamentStatus.InProgress, StoredTournament(OtherTournamentId).Status);
    }

    // --- Corrección: se puede volver a cargar y recalcula todo ---

    [Fact]
    public async Task Set_Correction_LowersAndRaisesPointsAndReplacesAcceptedNames()
    {
        MoveClockTo(AfterClose);
        await SetAsync(AtlId, ["Messi", "Lionel Messi"]);
        Assert.Equal(20, StoredPoints(LeagueId, AnaId));
        Assert.Equal(0, StoredPoints(LeagueId, DarioId));

        // Se corrige: el campeón era BOR y el goleador Haaland.
        var result = await SetAsync(BorId, ["Haaland"]);

        Assert.True(result.Succeeded);
        Assert.Equal(0, StoredPoints(LeagueId, AnaId));         // bajó de 20 a 0
        Assert.Equal(10, StoredPoints(LeagueId, BetoId));       // sigue en 10, ahora por el campeón y no por el goleador
        Assert.Equal(0, StoredPoints(LeagueId, CarlaId));       // bajó de 10 a 0
        Assert.Equal(10, StoredPoints(LeagueId, DarioId));      // subió de 0 a 10 (acertó "Haaland")
        Assert.Equal(0, StoredPoints(OtherLeagueId, AnaId));    // bajó de 10 a 0
        Assert.Equal(10, StoredPoints(OtherLeagueId, BetoId));  // sigue en 10, ahora por el goleador y no por el campeón
        Assert.Equal(["Haaland"], _tournaments.AcceptedNames[TournamentId]);
        Assert.Equal((TournamentStatus.Finished, (int?)BorId), (StoredTournament().Status, StoredTournament().ChampionTeamId));
    }

    [Fact]
    public async Task Set_CorrectionToEmptyList_RemovesPreviousAcceptedNamesAndTheirPoints()
    {
        MoveClockTo(AfterClose);
        await SetAsync(DunId, ["Messi"]);

        await SetAsync(DunId, []);

        Assert.Empty(_tournaments.AcceptedNames[TournamentId]);
        Assert.Equal(10, StoredPoints(LeagueId, DarioId)); // solo el campeón
        Assert.Equal(0, StoredPoints(LeagueId, AnaId));
    }

    [Fact]
    public async Task Set_SameRequestTwice_IsIdempotent()
    {
        MoveClockTo(AfterClose);
        await SetAsync(AtlId, ["Messi", "Lionel Messi"]);
        var firstPoints = _predictions.Specials.Select(s => (s.Id, s.Points)).ToList();

        var result = await SetAsync(AtlId, ["Messi", "Lionel Messi"]);

        Assert.True(result.Succeeded);
        Assert.Equal(firstPoints, _predictions.Specials.Select(s => (s.Id, s.Points)));
        Assert.Equal(2, _tournaments.AcceptedNames[TournamentId].Count);
        Assert.Equal(TournamentStatus.Finished, StoredTournament().Status);
    }

    // --- Validación ---

    [Fact]
    public async Task Set_ChampionNotInTournament_ReturnsValidationErrorAndSavesNothing()
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(ForeignTeamId, ["Messi"]);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal(FinalResultMessages.ValidationFailed, result.Message);
        Assert.Equal([FinalResultMessages.ChampionNotInTournament], result.ValidationErrors["championTeamId"]);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Set_UnknownChampion_ReturnsValidationErrorAndSavesNothing()
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(9999, []);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([FinalResultMessages.ChampionNotInTournament], result.ValidationErrors["championTeamId"]);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Set_MissingChampion_ReturnsValidationErrorAndSavesNothing()
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(null, ["Messi"]);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([FinalResultMessages.ChampionRequired], result.ValidationErrors["championTeamId"]);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Set_MissingNamesList_ReturnsValidationErrorAndSavesNothing()
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(AtlId, null);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([FinalResultMessages.TopScorerNamesRequired], result.ValidationErrors["topScorerNames"]);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Set_UnknownTournament_ReturnsNotFoundAndSavesNothing()
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(AtlId, ["Messi"], UnknownTournamentId);

        Assert.Equal(MatchResultError.NotFound, result.Error);
        Assert.Equal(FinalResultMessages.TournamentNotFound, result.Message);
        AssertNothingSaved();
    }

    // Una corrección inválida no pisa lo que ya estaba cargado.
    [Fact]
    public async Task Set_InvalidCorrection_KeepsPreviousFinalResultAndPoints()
    {
        MoveClockTo(AfterClose);
        await SetAsync(AtlId, ["Messi"]);
        var savesBefore = _tournaments.SaveCalls;

        var result = await SetAsync(ForeignTeamId, ["Haaland"]);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal(savesBefore, _tournaments.SaveCalls);
        Assert.Equal((int?)AtlId, StoredTournament().ChampionTeamId);
        Assert.Equal(["Messi"], _tournaments.AcceptedNames[TournamentId]);
        Assert.Equal(20, StoredPoints(LeagueId, AnaId));
    }

    // Cargar el resultado tampoco se permite antes del cierre: la respuesta mostraría los nombres escritos.
    [Fact]
    public async Task Set_OneSecondBeforeFirstKickoff_ReturnsConflictAndSavesNothing()
    {
        MoveClockTo(OneSecondBeforeFirstKickoff);

        var result = await SetAsync(AtlId, ["Messi"]);

        Assert.Equal(MatchResultError.Conflict, result.Error);
        Assert.Equal(FinalResultMessages.PredictionsStillOpen, result.Message);
        Assert.Null(result.Value);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Set_AtExactFirstKickoff_Succeeds()
    {
        MoveClockTo(AtFirstKickoff);

        Assert.True((await SetAsync(AtlId, ["Messi"])).Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Set_BlankNameInList_ReturnsValidationErrorAndSavesNothing(string? name)
    {
        MoveClockTo(AfterClose);

        var result = await _service.SetAsync(TournamentId, new SetFinalResultRequest(AtlId, ["Messi", name]));

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([FinalResultMessages.TopScorerNameBlank], result.ValidationErrors["topScorerNames"]);
        AssertNothingSaved();
    }

    // El largo se mide sin los espacios de los extremos, igual que al pronosticar.
    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public async Task Set_NameLengthAtLimit_IsValidatedAfterTrimming(int length, bool valid)
    {
        MoveClockTo(AfterClose);

        var result = await SetAsync(AtlId, [$"  {new string('a', length)}  "]);

        Assert.Equal(valid, result.Succeeded);
        if (!valid)
        {
            Assert.Equal([FinalResultMessages.TopScorerNameTooLong], result.ValidationErrors["topScorerNames"]);
            AssertNothingSaved();
        }
    }

    [Fact]
    public async Task Set_RepeatedNamesIgnoringCaseAndSpaces_StoresEachOnce()
    {
        MoveClockTo(AfterClose);

        await SetAsync(AtlId, ["Messi", " MESSI ", "Lionel Messi"]);

        Assert.Equal(["Messi", "Lionel Messi"], _tournaments.AcceptedNames[TournamentId]);
    }

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _tournaments.SaveCalls);
        Assert.Equal(TournamentStatus.InProgress, StoredTournament().Status);
        Assert.Null(StoredTournament().ChampionTeamId);
        Assert.All(_predictions.Specials, s => Assert.Null(s.Points));
    }

    // --- Mensajes en español ---

    public static TheoryData<string> AllMessages =>
    [
        FinalResultMessages.ValidationFailed,
        FinalResultMessages.ChampionRequired,
        FinalResultMessages.ChampionNotInTournament,
        FinalResultMessages.TopScorerNamesRequired,
        FinalResultMessages.TopScorerNameBlank,
        FinalResultMessages.TopScorerNameTooLong,
        FinalResultMessages.TournamentNotFound,
        FinalResultMessages.PredictionsStillOpen
    ];

    // Control mínimo de idioma: cada mensaje contiene una palabra en español del dominio.
    [Theory]
    [MemberData(nameof(AllMessages))]
    public void Messages_AreInSpanish(string message)
    {
        string[] spanishWords = ["campeón", "goleador", "resultado", "torneo", "equipo"];

        Assert.Contains(spanishWords, w => message.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    // Repositorio de torneos en memoria: devuelve copias del torneo y guarda el resultado final
    // (torneo, nombres aceptados y puntos) solo al llamar a SaveFinalResultAsync. Los partidos se devuelven
    // en el orden en que se cargaron (sin ordenar por fecha).
    private sealed class FakeTournamentRepository : ITournamentRepository
    {
        public List<Tournament> Stored { get; } = [];
        public List<Match> Matches { get; } = [];
        public Dictionary<int, int[]> Teams { get; } = [];
        public Dictionary<int, List<string>> AcceptedNames { get; } = new() { [10] = [], [11] = [] };
        public int SaveCalls { get; private set; }
        public FakePredictionRepository? Predictions { get; set; }

        public Task<Tournament?> GetByIdAsync(int tournamentId, CancellationToken cancellationToken) =>
            Task.FromResult(Stored.Where(t => t.Id == tournamentId).Select(Copy).SingleOrDefault());

        public Task<bool> ExistsAsync(int tournamentId, CancellationToken cancellationToken) =>
            Task.FromResult(Stored.Any(t => t.Id == tournamentId));

        public Task<IReadOnlyList<Match>> GetMatchesAsync(int tournamentId, MatchStatus? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Match>>(Matches
                .Where(m => m.TournamentId == tournamentId && (status is null || m.Status == status))
                .ToList());

        public Task<bool> HasTeamAsync(int tournamentId, int teamId, CancellationToken cancellationToken) =>
            Task.FromResult(Teams.TryGetValue(tournamentId, out var teams) && teams.Contains(teamId));

        public Task<IReadOnlyList<string>> ListTopScorerNamesAsync(int tournamentId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(AcceptedNames.GetValueOrDefault(tournamentId, []).ToList());

        public Task SaveFinalResultAsync(
            Tournament tournament,
            IReadOnlyCollection<string> topScorerNames,
            IReadOnlyCollection<SpecialPrediction> specialPredictions,
            CancellationToken cancellationToken)
        {
            SaveCalls++;
            var stored = Stored.Single(t => t.Id == tournament.Id);
            stored.Status = tournament.Status;
            stored.ChampionTeamId = tournament.ChampionTeamId;
            AcceptedNames[tournament.Id] = topScorerNames.ToList();
            Predictions!.Apply(specialPredictions);
            return Task.CompletedTask;
        }

        public Task<Match?> GetMatchByIdAsync(int matchId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SaveMatchResultAsync(Match match, IReadOnlyCollection<Prediction> predictions, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Team>> GetTeamsByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(Tournament tournament, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Tournament>> ListAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        private static Tournament Copy(Tournament t) => new()
        {
            Id = t.Id,
            Name = t.Name,
            Status = t.Status,
            ChampionTeamId = t.ChampionTeamId
        };
    }

    // Repositorio de pronósticos en memoria: devuelve copias; los puntos quedan guardados solo
    // cuando el repositorio de torneos guarda el resultado final.
    private sealed class FakePredictionRepository : IPredictionRepository
    {
        public List<SpecialPrediction> Specials { get; } = [];

        public void Add(int leagueId, int userId, int tournamentId, int championTeamId, string topScorerName) =>
            Specials.Add(new SpecialPrediction
            {
                Id = Specials.Count + 1,
                LeagueId = leagueId,
                UserId = userId,
                TournamentId = tournamentId,
                ChampionTeamId = championTeamId,
                TopScorerName = topScorerName
            });

        public void Apply(IReadOnlyCollection<SpecialPrediction> predictions)
        {
            foreach (var prediction in predictions)
                Specials.Single(s => s.Id == prediction.Id).Points = prediction.Points;
        }

        public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByTournamentAsync(int tournamentId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SpecialPrediction>>(Specials
                .Where(s => s.TournamentId == tournamentId)
                .OrderBy(s => s.Id)
                .Select(Copy)
                .ToList());

        public Task<SpecialPrediction?> GetSpecialAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task UpdateSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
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

        private static SpecialPrediction Copy(SpecialPrediction s) => new()
        {
            Id = s.Id,
            LeagueId = s.LeagueId,
            UserId = s.UserId,
            TournamentId = s.TournamentId,
            ChampionTeamId = s.ChampionTeamId,
            TopScorerName = s.TopScorerName,
            Points = s.Points
        };
    }
}
