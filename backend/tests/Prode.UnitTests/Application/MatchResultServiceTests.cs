using Microsoft.Extensions.Time.Testing;
using Prode.Application.Predictions;
using Prode.Application.Results;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;

namespace Prode.UnitTests.Application;

// Prueba la carga y corrección de resultados reales con repositorios en memoria y un reloj falso.
// Los repositorios devuelven copias (como una consulta sin seguimiento): un cambio solo queda guardado
// si el caso de uso llama a SaveMatchResultAsync.
public sealed class MatchResultServiceTests
{
    private const int AnaId = 1;
    private const int BetoId = 2;
    private const int CarlaId = 3;
    private const int LeagueId = 100;
    private const int OtherLeagueId = 101;
    private const int TournamentId = 10;
    private const int MatchId = 1000;
    private const int OtherMatchId = 1001;
    private const int KnockoutMatchId = 1002;

    private static readonly DateTime Kickoff = new(2026, 6, 15, 19, 0, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset AtKickoff = new(Kickoff);
    private static readonly DateTimeOffset OneSecondBeforeKickoff = AtKickoff.AddSeconds(-1);
    private static readonly DateTimeOffset AfterMatch = AtKickoff.AddHours(2);

    private readonly FakePredictionRepository _predictions = new();
    private readonly FakeTournamentRepository _tournaments;
    private readonly FakeTimeProvider _time = new(AfterMatch);
    private readonly MatchResultService _service;

    public MatchResultServiceTests()
    {
        var atl = new Team { Id = 1, Name = "Atlántida", Code = "ATL" };
        var bor = new Team { Id = 2, Name = "Borealia", Code = "BOR" };
        var ces = new Team { Id = 3, Name = "Costa Esmeralda", Code = "CES" };

        _tournaments = new FakeTournamentRepository(_predictions);
        _tournaments.Matches.Add(NewMatch(MatchId, atl, bor, MatchStage.Group));
        _tournaments.Matches.Add(NewMatch(OtherMatchId, bor, ces, MatchStage.Group));
        _tournaments.Matches.Add(NewMatch(KnockoutMatchId, atl, ces, MatchStage.Knockout));

        _service = new MatchResultService(_tournaments, _predictions, _time);
    }

    private static Match NewMatch(int id, Team home, Team away, MatchStage stage) => new()
    {
        Id = id,
        TournamentId = TournamentId,
        HomeTeamId = home.Id,
        HomeTeam = home,
        AwayTeamId = away.Id,
        AwayTeam = away,
        KickoffUtc = Kickoff,
        Stage = stage,
        Status = MatchStatus.Scheduled
    };

    private Prediction SeedPrediction(int leagueId, int userId, int matchId, int homeGoals, int awayGoals, int? points = null)
    {
        var prediction = new Prediction
        {
            Id = _predictions.Predictions.Count + 1,
            LeagueId = leagueId,
            UserId = userId,
            MatchId = matchId,
            HomeGoals = homeGoals,
            AwayGoals = awayGoals,
            Points = points,
            CreatedAtUtc = Kickoff.AddDays(-1),
            UpdatedAtUtc = Kickoff.AddDays(-1)
        };
        _predictions.Predictions.Add(prediction);
        return prediction;
    }

    private Task<MatchResultOutcome<MatchDto>> SetResultAsync(int matchId, int? homeGoals, int? awayGoals) =>
        _service.SetResultAsync(matchId, new SetMatchResultRequest(homeGoals, awayGoals));

    private Match StoredMatch(int matchId) => _tournaments.Matches.Single(m => m.Id == matchId);

    private int? StoredPoints(int leagueId, int userId, int matchId) =>
        _predictions.Predictions.Single(p => p.LeagueId == leagueId && p.UserId == userId && p.MatchId == matchId).Points;

    // --- Cargar resultado: puntos de todos los pronósticos ---

    [Fact]
    public async Task SetResult_AfterKickoff_ScoresAllPredictionsOfMatchInAllLeagues()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);        // exacto
        SeedPrediction(LeagueId, BetoId, MatchId, 1, 0);       // ganador
        SeedPrediction(LeagueId, CarlaId, MatchId, 0, 0);      // fallo
        SeedPrediction(OtherLeagueId, AnaId, MatchId, 1, 2);   // fallo
        SeedPrediction(OtherLeagueId, BetoId, MatchId, 3, 1);  // ganador

        var result = await SetResultAsync(MatchId, 2, 1);

        Assert.True(result.Succeeded);
        Assert.Equal(5, StoredPoints(LeagueId, AnaId, MatchId));
        Assert.Equal(3, StoredPoints(LeagueId, BetoId, MatchId));
        Assert.Equal(0, StoredPoints(LeagueId, CarlaId, MatchId));
        Assert.Equal(0, StoredPoints(OtherLeagueId, AnaId, MatchId));
        Assert.Equal(3, StoredPoints(OtherLeagueId, BetoId, MatchId));
    }

    [Theory]
    [InlineData(2, 1, 2, 1, 5)] // Resultado exacto
    [InlineData(3, 0, 2, 1, 3)] // Solo ganador local
    [InlineData(0, 2, 1, 3, 3)] // Solo ganador visitante
    [InlineData(1, 1, 1, 1, 5)] // Empate exacto
    [InlineData(0, 0, 2, 2, 3)] // Empate no exacto
    [InlineData(1, 0, 0, 1, 0)] // Fallo
    [InlineData(1, 1, 2, 1, 0)] // Pronosticó empate y no lo fue
    [InlineData(2, 1, 1, 1, 0)] // Pronosticó ganador y fue empate
    public async Task SetResult_Prediction_GetsPointsByScoringRules(
        int predictedHome, int predictedAway, int actualHome, int actualAway, int expectedPoints)
    {
        SeedPrediction(LeagueId, AnaId, MatchId, predictedHome, predictedAway);

        var result = await SetResultAsync(MatchId, actualHome, actualAway);

        Assert.True(result.Succeeded);
        Assert.Equal(expectedPoints, StoredPoints(LeagueId, AnaId, MatchId));
    }

    [Fact]
    public async Task SetResult_AfterKickoff_MarksMatchFinishedWithGoalsAndReturnsIt()
    {
        var result = await SetResultAsync(MatchId, 3, 2);

        Assert.True(result.Succeeded);
        var stored = StoredMatch(MatchId);
        Assert.Equal((MatchStatus.Finished, 3, 2), (stored.Status, stored.HomeGoals, stored.AwayGoals));
        Assert.Equal(
            new MatchDto(MatchId, new TeamDto(1, "Atlántida", "ATL"), new TeamDto(2, "Borealia", "BOR"), Kickoff, "Group", "Finished", 3, 2),
            result.Value);
    }

    [Fact]
    public async Task SetResult_MatchWithoutPredictions_MarksMatchFinished()
    {
        var result = await SetResultAsync(MatchId, 0, 0);

        Assert.True(result.Succeeded);
        Assert.Equal((MatchStatus.Finished, 0, 0), (StoredMatch(MatchId).Status, StoredMatch(MatchId).HomeGoals, StoredMatch(MatchId).AwayGoals));
    }

    [Fact]
    public async Task SetResult_DoesNotTouchOtherMatchesOrTheirPredictions()
    {
        SeedPrediction(LeagueId, AnaId, OtherMatchId, 2, 1);

        await SetResultAsync(MatchId, 2, 1);

        Assert.Null(StoredPoints(LeagueId, AnaId, OtherMatchId));
        var other = StoredMatch(OtherMatchId);
        Assert.Equal((MatchStatus.Scheduled, (int?)null, (int?)null), (other.Status, other.HomeGoals, other.AwayGoals));
    }

    // Solo se cargan los goles del final del tiempo reglamentario más la prórroga: en eliminatorias
    // el empate es un resultado válido (los penales no cuentan).
    [Fact]
    public async Task SetResult_KnockoutDraw_IsAcceptedAndScoresDrawPredictions()
    {
        SeedPrediction(LeagueId, AnaId, KnockoutMatchId, 1, 1);
        SeedPrediction(LeagueId, BetoId, KnockoutMatchId, 0, 0);
        SeedPrediction(LeagueId, CarlaId, KnockoutMatchId, 2, 1);

        var result = await SetResultAsync(KnockoutMatchId, 1, 1);

        Assert.True(result.Succeeded);
        Assert.Equal((MatchStatus.Finished, 1, 1), (StoredMatch(KnockoutMatchId).Status, StoredMatch(KnockoutMatchId).HomeGoals, StoredMatch(KnockoutMatchId).AwayGoals));
        Assert.Equal(5, StoredPoints(LeagueId, AnaId, KnockoutMatchId));
        Assert.Equal(3, StoredPoints(LeagueId, BetoId, KnockoutMatchId));
        Assert.Equal(0, StoredPoints(LeagueId, CarlaId, KnockoutMatchId));
    }

    // --- Corregir resultado: recalcula (idempotente) ---

    [Fact]
    public async Task SetResult_CorrectedResult_RecalculatesAllPoints()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        SeedPrediction(LeagueId, BetoId, MatchId, 0, 0);
        SeedPrediction(OtherLeagueId, CarlaId, MatchId, 1, 1);
        await SetResultAsync(MatchId, 2, 1);

        var result = await SetResultAsync(MatchId, 1, 1);

        Assert.True(result.Succeeded);
        Assert.Equal(0, StoredPoints(LeagueId, AnaId, MatchId));        // antes 5
        Assert.Equal(3, StoredPoints(LeagueId, BetoId, MatchId));       // antes 0
        Assert.Equal(5, StoredPoints(OtherLeagueId, CarlaId, MatchId)); // antes 3
        var stored = StoredMatch(MatchId);
        Assert.Equal((MatchStatus.Finished, 1, 1), (stored.Status, stored.HomeGoals, stored.AwayGoals));
    }

    [Fact]
    public async Task SetResult_SameResultTwice_KeepsSamePoints()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        SeedPrediction(LeagueId, BetoId, MatchId, 1, 0);
        await SetResultAsync(MatchId, 2, 1);

        var result = await SetResultAsync(MatchId, 2, 1);

        Assert.True(result.Succeeded);
        Assert.Equal(5, StoredPoints(LeagueId, AnaId, MatchId));
        Assert.Equal(3, StoredPoints(LeagueId, BetoId, MatchId));
        Assert.Equal((2, 1), (StoredMatch(MatchId).HomeGoals, StoredMatch(MatchId).AwayGoals));
    }

    // Los puntos guardados antes (por ejemplo, de una carga errónea) no se suman: se reemplazan.
    [Fact]
    public async Task SetResult_PredictionWithPreviousPoints_ReplacesThem()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 0, 3, points: 5);

        await SetResultAsync(MatchId, 2, 0);

        Assert.Equal(0, StoredPoints(LeagueId, AnaId, MatchId));
    }

    // --- Partido no comenzado ---

    [Fact]
    public async Task SetResult_OneSecondBeforeKickoff_ReturnsConflictAndSavesNothing()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await SetResultAsync(MatchId, 2, 1);

        Assert.Equal(MatchResultError.Conflict, result.Error);
        Assert.Equal("El partido todavía no comenzó; no se puede cargar su resultado.", result.Message);
        Assert.Null(StoredPoints(LeagueId, AnaId, MatchId));
        var stored = StoredMatch(MatchId);
        Assert.Equal((MatchStatus.Scheduled, (int?)null, (int?)null), (stored.Status, stored.HomeGoals, stored.AwayGoals));
        Assert.Equal(0, _tournaments.SaveCalls);
    }

    [Fact]
    public async Task SetResult_AtExactKickoff_IsAccepted()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        _time.SetUtcNow(AtKickoff);

        var result = await SetResultAsync(MatchId, 2, 1);

        Assert.True(result.Succeeded);
        Assert.Equal(MatchStatus.Finished, StoredMatch(MatchId).Status);
        Assert.Equal(5, StoredPoints(LeagueId, AnaId, MatchId));
    }

    // La comparación es por instante (UTC): la misma hora expresada con otro huso no cambia el resultado.
    [Fact]
    public async Task SetResult_ClockWithNonUtcOffset_ComparesInstantInUtc()
    {
        var argentina = TimeSpan.FromHours(-3);
        _time.SetUtcNow(OneSecondBeforeKickoff.ToOffset(argentina));
        var before = await SetResultAsync(MatchId, 2, 1);

        _time.SetUtcNow(AtKickoff.ToOffset(argentina));
        var atKickoff = await SetResultAsync(MatchId, 2, 1);

        Assert.Equal(MatchResultError.Conflict, before.Error);
        Assert.True(atKickoff.Succeeded);
    }

    // --- Validación de goles ---

    [Theory]
    [InlineData(-1, 0, "homeGoals")]
    [InlineData(0, -1, "awayGoals")]
    [InlineData(int.MinValue, 0, "homeGoals")]
    [InlineData(0, int.MinValue, "awayGoals")]
    public async Task SetResult_NegativeGoals_ReturnsValidationErrorAndSavesNothing(int homeGoals, int awayGoals, string field)
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 0, 0);

        var result = await SetResultAsync(MatchId, homeGoals, awayGoals);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([MatchResultMessages.GoalsNegative], result.ValidationErrors[field]);
        Assert.Equal(MatchStatus.Scheduled, StoredMatch(MatchId).Status);
        Assert.Null(StoredPoints(LeagueId, AnaId, MatchId));
        Assert.Equal(0, _tournaments.SaveCalls);
    }

    [Theory]
    [InlineData(null, 1, "homeGoals")]
    [InlineData(1, null, "awayGoals")]
    public async Task SetResult_MissingGoals_ReturnsValidationErrorAndSavesNothing(int? homeGoals, int? awayGoals, string field)
    {
        var result = await SetResultAsync(MatchId, homeGoals, awayGoals);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([MatchResultMessages.GoalsRequired], result.ValidationErrors[field]);
        Assert.Equal(MatchStatus.Scheduled, StoredMatch(MatchId).Status);
        Assert.Equal(0, _tournaments.SaveCalls);
    }

    [Fact]
    public async Task SetResult_BothGoalsInvalid_ReportsBothFields()
    {
        var result = await SetResultAsync(MatchId, null, -1);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([MatchResultMessages.GoalsRequired], result.ValidationErrors["homeGoals"]);
        Assert.Equal([MatchResultMessages.GoalsNegative], result.ValidationErrors["awayGoals"]);
    }

    [Fact]
    public async Task SetResult_ZeroGoals_IsAccepted()
    {
        var result = await SetResultAsync(MatchId, 0, 0);

        Assert.True(result.Succeeded);
    }

    // --- Partido inexistente ---

    [Fact]
    public async Task SetResult_UnknownMatch_ReturnsNotFoundAndSavesNothing()
    {
        var result = await SetResultAsync(9999, 1, 0);

        Assert.Equal(MatchResultError.NotFound, result.Error);
        Assert.Equal(MatchResultMessages.MatchNotFound, result.Message);
        Assert.Equal(0, _tournaments.SaveCalls);
    }

    // --- Mensajes en español ---

    public static TheoryData<string> AllMessages =>
    [
        MatchResultMessages.ValidationFailed,
        MatchResultMessages.GoalsRequired,
        MatchResultMessages.GoalsNegative,
        MatchResultMessages.MatchNotFound,
        MatchResultMessages.MatchNotStarted
    ];

    // Control mínimo de idioma: cada mensaje contiene una palabra en español del dominio.
    [Theory]
    [MemberData(nameof(AllMessages))]
    public void Messages_AreInSpanish(string message)
    {
        string[] spanishWords = ["partido", "resultado", "goles"];

        Assert.Contains(spanishWords, w => message.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    // Repositorio de torneos en memoria: devuelve copias de los partidos y guarda el resultado
    // (partido y puntos de los pronósticos) solo al llamar a SaveMatchResultAsync.
    private sealed class FakeTournamentRepository(FakePredictionRepository predictionRepository) : ITournamentRepository
    {
        public List<Match> Matches { get; } = [];
        public int SaveCalls { get; private set; }

        public Task<Match?> GetMatchByIdAsync(int matchId, CancellationToken cancellationToken) =>
            Task.FromResult(Matches.Where(m => m.Id == matchId).Select(Copy).SingleOrDefault());

        public Task SaveMatchResultAsync(Match match, IReadOnlyCollection<Prediction> predictions, CancellationToken cancellationToken)
        {
            SaveCalls++;
            var stored = Matches.Single(m => m.Id == match.Id);
            stored.Status = match.Status;
            stored.HomeGoals = match.HomeGoals;
            stored.AwayGoals = match.AwayGoals;
            predictionRepository.Apply(predictions);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Match>> GetMatchesAsync(int tournamentId, MatchStatus? status, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Team>> GetTeamsByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(Tournament tournament, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Tournament>> ListAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> ExistsAsync(int tournamentId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Tournament?> GetByIdAsync(int tournamentId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        private static Match Copy(Match m) => new()
        {
            Id = m.Id,
            TournamentId = m.TournamentId,
            HomeTeamId = m.HomeTeamId,
            HomeTeam = m.HomeTeam,
            AwayTeamId = m.AwayTeamId,
            AwayTeam = m.AwayTeam,
            KickoffUtc = m.KickoffUtc,
            Stage = m.Stage,
            HomeGoals = m.HomeGoals,
            AwayGoals = m.AwayGoals,
            Status = m.Status
        };
    }

    // Repositorio de pronósticos en memoria: devuelve copias; los puntos quedan guardados solo
    // cuando el repositorio de torneos guarda el resultado.
    private sealed class FakePredictionRepository : IPredictionRepository
    {
        public List<Prediction> Predictions { get; } = [];

        public Task<IReadOnlyList<Prediction>> ListAllByMatchAsync(int matchId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Prediction>>(Predictions.Where(p => p.MatchId == matchId).Select(Copy).ToList());

        public void Apply(IReadOnlyCollection<Prediction> predictions)
        {
            foreach (var prediction in predictions)
                Predictions.Single(p => p.Id == prediction.Id).Points = prediction.Points;
        }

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

        public Task<IReadOnlyList<Prediction>> ListByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        private static Prediction Copy(Prediction p) => new()
        {
            Id = p.Id,
            LeagueId = p.LeagueId,
            UserId = p.UserId,
            MatchId = p.MatchId,
            HomeGoals = p.HomeGoals,
            AwayGoals = p.AwayGoals,
            Points = p.Points,
            CreatedAtUtc = p.CreatedAtUtc,
            UpdatedAtUtc = p.UpdatedAtUtc
        };
    }
}
