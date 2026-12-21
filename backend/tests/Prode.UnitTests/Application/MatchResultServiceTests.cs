using Microsoft.Extensions.Time.Testing;
using Prode.Application.Predictions;
using Prode.Application.Results;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;
using Prode.Domain.Scoring;

namespace Prode.UnitTests.Application;

// Prueba la carga y corrección de resultados reales (issue #9) con repositorios en memoria y un reloj falso.
// Los repositorios devuelven copias (como una consulta sin seguimiento): un cambio solo queda guardado
// si el caso de uso llama a SaveMatchResultAsync.
//
// Manejo del reloj: FakeTimeProvider no permite retroceder ("Cannot go back in time"). Por eso el reloj
// arranca en ClockStart, anterior a todos los instantes que usan los tests, y cada test lo mueve solo
// hacia adelante con MoveClockTo o Advance. xUnit crea una instancia de la clase por test, así que cada
// test empieza con un reloj nuevo.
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
    private const int UnknownMatchId = 9999;

    private static readonly DateTime Kickoff = new(2026, 6, 15, 19, 0, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset AtKickoff = new(Kickoff);
    private static readonly DateTimeOffset OneSecondBeforeKickoff = AtKickoff.AddSeconds(-1);
    private static readonly DateTimeOffset AfterMatch = AtKickoff.AddHours(2);

    // Anterior a todos los instantes de los tests: desde aquí el reloj solo avanza.
    private static readonly DateTimeOffset ClockStart = AtKickoff.AddDays(-1);

    private readonly FakePredictionRepository _predictions = new();
    private readonly FakeTournamentRepository _tournaments;
    private readonly FakeTimeProvider _time = new(ClockStart);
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

    // Mueve el reloj hacia adelante. Todos los instantes usados son posteriores a ClockStart.
    private void MoveClockTo(DateTimeOffset instant) => _time.SetUtcNow(instant);

    private void SeedPrediction(int leagueId, int userId, int matchId, int homeGoals, int awayGoals, int? points = null) =>
        _predictions.Predictions.Add(new Prediction
        {
            Id = _predictions.Predictions.Count + 1,
            LeagueId = leagueId,
            UserId = userId,
            MatchId = matchId,
            HomeGoals = homeGoals,
            AwayGoals = awayGoals,
            Points = points,
            CreatedAtUtc = Kickoff.AddDays(-2),
            UpdatedAtUtc = Kickoff.AddDays(-2)
        });

    private Task<MatchResultOutcome<MatchDto>> SetResultAsync(int matchId, int? homeGoals, int? awayGoals) =>
        _service.SetResultAsync(matchId, new SetMatchResultRequest(homeGoals, awayGoals));

    private (MatchStatus Status, int? HomeGoals, int? AwayGoals) StoredMatch(int matchId)
    {
        var match = _tournaments.Matches.Single(m => m.Id == matchId);
        return (match.Status, match.HomeGoals, match.AwayGoals);
    }

    private int? StoredPoints(int leagueId, int userId, int matchId) =>
        _predictions.Predictions.Single(p => p.LeagueId == leagueId && p.UserId == userId && p.MatchId == matchId).Points;

    // --- Cargar resultado: puntos de todos los pronósticos del partido ---

    [Fact]
    public async Task SetResult_AfterKickoff_ScoresAllPredictionsOfMatchInAllLeagues()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);        // exacto
        SeedPrediction(LeagueId, BetoId, MatchId, 1, 0);       // solo ganador
        SeedPrediction(LeagueId, CarlaId, MatchId, 0, 0);      // fallo
        SeedPrediction(OtherLeagueId, AnaId, MatchId, 1, 2);   // fallo
        SeedPrediction(OtherLeagueId, BetoId, MatchId, 3, 1);  // solo ganador
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(MatchId, 2, 1);

        Assert.True(result.Succeeded);
        Assert.Equal(ScoringRules.ExactScore, StoredPoints(LeagueId, AnaId, MatchId));
        Assert.Equal(ScoringRules.CorrectOutcome, StoredPoints(LeagueId, BetoId, MatchId));
        Assert.Equal(0, StoredPoints(LeagueId, CarlaId, MatchId));
        Assert.Equal(0, StoredPoints(OtherLeagueId, AnaId, MatchId));
        Assert.Equal(ScoringRules.CorrectOutcome, StoredPoints(OtherLeagueId, BetoId, MatchId));
        Assert.Equal(1, _tournaments.SaveCalls);
    }

    [Theory]
    [InlineData(2, 1, 2, 1, ScoringRules.ExactScore)]     // Resultado exacto
    [InlineData(3, 0, 2, 1, ScoringRules.CorrectOutcome)] // Solo ganador local
    [InlineData(0, 2, 1, 3, ScoringRules.CorrectOutcome)] // Solo ganador visitante
    [InlineData(1, 1, 1, 1, ScoringRules.ExactScore)]     // Empate exacto
    [InlineData(0, 0, 2, 2, ScoringRules.CorrectOutcome)] // Empate no exacto
    [InlineData(1, 0, 0, 1, 0)]                           // Fallo
    [InlineData(1, 1, 2, 1, 0)]                           // Pronosticó empate y no lo fue
    [InlineData(2, 1, 1, 1, 0)]                           // Pronosticó ganador y fue empate
    public async Task SetResult_Prediction_GetsPointsByScoringRules(
        int predictedHome, int predictedAway, int actualHome, int actualAway, int expectedPoints)
    {
        SeedPrediction(LeagueId, AnaId, MatchId, predictedHome, predictedAway);
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(MatchId, actualHome, actualAway);

        Assert.True(result.Succeeded);
        Assert.Equal(expectedPoints, StoredPoints(LeagueId, AnaId, MatchId));
    }

    [Fact]
    public async Task SetResult_AfterKickoff_MarksMatchFinishedWithGoalsAndReturnsIt()
    {
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(MatchId, 3, 2);

        Assert.True(result.Succeeded);
        Assert.Equal((MatchStatus.Finished, 3, 2), StoredMatch(MatchId));
        Assert.Equal(
            new MatchDto(MatchId, new TeamDto(1, "Atlántida", "ATL"), new TeamDto(2, "Borealia", "BOR"), Kickoff, "Group", "Finished", 3, 2),
            result.Value);
    }

    [Fact]
    public async Task SetResult_MatchWithoutPredictions_MarksMatchFinished()
    {
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(MatchId, 0, 0);

        Assert.True(result.Succeeded);
        Assert.Equal((MatchStatus.Finished, 0, 0), StoredMatch(MatchId));
    }

    [Fact]
    public async Task SetResult_DoesNotTouchOtherMatchesOrTheirPredictions()
    {
        SeedPrediction(LeagueId, AnaId, OtherMatchId, 2, 1);
        MoveClockTo(AfterMatch);

        await SetResultAsync(MatchId, 2, 1);

        Assert.Null(StoredPoints(LeagueId, AnaId, OtherMatchId));
        Assert.Equal((MatchStatus.Scheduled, (int?)null, (int?)null), StoredMatch(OtherMatchId));
    }

    // Solo se cargan los goles del final del tiempo reglamentario más la prórroga: en eliminatorias
    // el empate es un resultado válido (los penales no cuentan).
    [Fact]
    public async Task SetResult_KnockoutDraw_IsAcceptedAndScoresDrawPredictions()
    {
        SeedPrediction(LeagueId, AnaId, KnockoutMatchId, 1, 1);
        SeedPrediction(LeagueId, BetoId, KnockoutMatchId, 0, 0);
        SeedPrediction(LeagueId, CarlaId, KnockoutMatchId, 2, 1);
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(KnockoutMatchId, 1, 1);

        Assert.True(result.Succeeded);
        Assert.Equal((MatchStatus.Finished, 1, 1), StoredMatch(KnockoutMatchId));
        Assert.Equal(ScoringRules.ExactScore, StoredPoints(LeagueId, AnaId, KnockoutMatchId));
        Assert.Equal(ScoringRules.CorrectOutcome, StoredPoints(LeagueId, BetoId, KnockoutMatchId));
        Assert.Equal(0, StoredPoints(LeagueId, CarlaId, KnockoutMatchId));
    }

    // --- Corregir resultado: recalcula (idempotente) ---

    [Fact]
    public async Task SetResult_CorrectedResult_RecalculatesAllPoints()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        SeedPrediction(LeagueId, BetoId, MatchId, 0, 0);
        SeedPrediction(OtherLeagueId, CarlaId, MatchId, 1, 1);
        MoveClockTo(AfterMatch);
        await SetResultAsync(MatchId, 2, 1);
        _time.Advance(TimeSpan.FromMinutes(30)); // la corrección llega después de la primera carga

        var result = await SetResultAsync(MatchId, 1, 1);

        Assert.True(result.Succeeded);
        Assert.Equal(0, StoredPoints(LeagueId, AnaId, MatchId));                                   // antes 5
        Assert.Equal(ScoringRules.CorrectOutcome, StoredPoints(LeagueId, BetoId, MatchId));        // antes 0
        Assert.Equal(ScoringRules.ExactScore, StoredPoints(OtherLeagueId, CarlaId, MatchId));      // antes 3
        Assert.Equal((MatchStatus.Finished, 1, 1), StoredMatch(MatchId));
    }

    [Fact]
    public async Task SetResult_SameResultTwice_KeepsSamePoints()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        SeedPrediction(LeagueId, BetoId, MatchId, 1, 0);
        MoveClockTo(AfterMatch);
        await SetResultAsync(MatchId, 2, 1);
        _time.Advance(TimeSpan.FromMinutes(30));

        var result = await SetResultAsync(MatchId, 2, 1);

        Assert.True(result.Succeeded);
        Assert.Equal(ScoringRules.ExactScore, StoredPoints(LeagueId, AnaId, MatchId));
        Assert.Equal(ScoringRules.CorrectOutcome, StoredPoints(LeagueId, BetoId, MatchId));
        Assert.Equal((MatchStatus.Finished, 2, 1), StoredMatch(MatchId));
    }

    // Los puntos guardados antes (por ejemplo, de una carga errónea) no se suman: se reemplazan.
    [Fact]
    public async Task SetResult_PredictionWithPreviousPoints_ReplacesThem()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 0, 3, points: ScoringRules.ExactScore);
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(MatchId, 2, 0);

        Assert.True(result.Succeeded);
        Assert.Equal(0, StoredPoints(LeagueId, AnaId, MatchId));
    }

    // --- Partido no comenzado ---

    [Fact]
    public async Task SetResult_OneSecondBeforeKickoff_ReturnsConflictAndSavesNothing()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        MoveClockTo(OneSecondBeforeKickoff);

        var result = await SetResultAsync(MatchId, 2, 1);

        Assert.Equal(MatchResultError.Conflict, result.Error);
        Assert.Equal("El partido todavía no comenzó; no se puede cargar su resultado.", result.Message);
        Assert.Null(result.Value);
        Assert.Null(StoredPoints(LeagueId, AnaId, MatchId));
        Assert.Equal((MatchStatus.Scheduled, (int?)null, (int?)null), StoredMatch(MatchId));
        Assert.Equal(0, _tournaments.SaveCalls);
    }

    [Fact]
    public async Task SetResult_AtExactKickoff_IsAccepted()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        MoveClockTo(AtKickoff);

        var result = await SetResultAsync(MatchId, 2, 1);

        Assert.True(result.Succeeded);
        Assert.Equal(MatchStatus.Finished, StoredMatch(MatchId).Status);
        Assert.Equal(ScoringRules.ExactScore, StoredPoints(LeagueId, AnaId, MatchId));
    }

    // La comparación es por instante (UTC): el reloj devuelve la hora con offset de Argentina (-03:00)
    // y el resultado debe ser el mismo que con la hora en UTC.
    [Fact]
    public async Task SetResult_ClockWithNonUtcOffset_ComparesInstantInUtc()
    {
        var argentina = TimeSpan.FromHours(-3);

        MoveClockTo(OneSecondBeforeKickoff.ToOffset(argentina));
        var before = await SetResultAsync(MatchId, 2, 1);

        MoveClockTo(AtKickoff.ToOffset(argentina));
        var atKickoff = await SetResultAsync(MatchId, 2, 1);

        Assert.Equal(MatchResultError.Conflict, before.Error);
        Assert.Equal(MatchResultMessages.MatchNotStarted, before.Message);
        Assert.True(atKickoff.Succeeded);
        Assert.Equal((MatchStatus.Finished, 2, 1), StoredMatch(MatchId));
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
        MoveClockTo(AfterMatch);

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
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(MatchId, homeGoals, awayGoals);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([MatchResultMessages.GoalsRequired], result.ValidationErrors[field]);
        Assert.Equal(MatchStatus.Scheduled, StoredMatch(MatchId).Status);
        Assert.Equal(0, _tournaments.SaveCalls);
    }

    [Fact]
    public async Task SetResult_BothGoalsInvalid_ReportsBothFields()
    {
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(MatchId, null, -1);

        Assert.Equal(MatchResultError.Validation, result.Error);
        Assert.Equal([MatchResultMessages.GoalsRequired], result.ValidationErrors["homeGoals"]);
        Assert.Equal([MatchResultMessages.GoalsNegative], result.ValidationErrors["awayGoals"]);
        Assert.Equal(0, _tournaments.SaveCalls);
    }

    [Fact]
    public async Task SetResult_ZeroGoals_IsAccepted()
    {
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(MatchId, 0, 0);

        Assert.True(result.Succeeded);
        Assert.Equal((MatchStatus.Finished, 0, 0), StoredMatch(MatchId));
    }

    // --- Partido inexistente ---

    [Fact]
    public async Task SetResult_UnknownMatch_ReturnsNotFoundAndSavesNothing()
    {
        MoveClockTo(AfterMatch);

        var result = await SetResultAsync(UnknownMatchId, 1, 0);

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

        public Task<SpecialPrediction?> GetSpecialAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task UpdateSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByTournamentAsync(int tournamentId, CancellationToken cancellationToken) =>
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
