using Microsoft.Extensions.Time.Testing;
using Prode.Application.Leagues;
using Prode.Application.Predictions;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;

namespace Prode.UnitTests.Application;

// Prueba los casos de uso de pronósticos de partidos con repositorios en memoria y un reloj falso.
public sealed class PredictionServiceTests
{
    private const int AnaId = 1;
    private const int BetoId = 2;
    private const int OutsiderId = 3;
    private const int LeagueId = 100;
    private const int OtherLeagueId = 101;
    private const int TournamentId = 10;
    private const int OtherTournamentId = 11;
    private const int MatchId = 1000;
    private const int LaterMatchId = 1001;
    private const int OtherTournamentMatchId = 2000;

    private static readonly DateTime Kickoff = new(2026, 6, 15, 19, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime LaterKickoff = new(2026, 6, 15, 22, 0, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset OneSecondBeforeKickoff = new DateTimeOffset(Kickoff).AddSeconds(-1);
    private static readonly DateTimeOffset AtKickoff = new(Kickoff);

    private readonly FakeLeagueRepository _leagues = new();
    private readonly FakeTournamentRepository _tournaments = new();
    private readonly FakePredictionRepository _predictions;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(Kickoff).AddDays(-1));
    private readonly PredictionService _service;

    public PredictionServiceTests()
    {
        var atl = new Team { Id = 1, Name = "Atlántida", Code = "ATL" };
        var bor = new Team { Id = 2, Name = "Borealia", Code = "BOR" };
        var ces = new Team { Id = 3, Name = "Costa Esmeralda", Code = "CES" };
        var dun = new Team { Id = 4, Name = "Dunas del Sur", Code = "DUN" };

        _tournaments.Matches.Add(NewMatch(MatchId, TournamentId, atl, bor, Kickoff));
        _tournaments.Matches.Add(NewMatch(LaterMatchId, TournamentId, ces, dun, LaterKickoff));
        _tournaments.Matches.Add(NewMatch(OtherTournamentMatchId, OtherTournamentId, atl, ces, Kickoff));

        _predictions = new FakePredictionRepository(_tournaments, _leagues);

        SeedLeague(LeagueId, TournamentId, AnaId, BetoId);
        SeedLeague(OtherLeagueId, TournamentId, AnaId, BetoId);

        _service = new PredictionService(_leagues, _tournaments, _predictions, _time);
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

    // Liga guardada directamente en el repositorio, con los usuarios cargados como lo haría la base.
    private void SeedLeague(int id, int tournamentId, params int[] memberIds)
    {
        _leagues.Leagues.Add(new League
        {
            Id = id,
            Name = $"Liga {id}",
            InviteCode = $"CODE{id}",
            OwnerUserId = memberIds[0],
            CreatedAtUtc = Kickoff.AddDays(-30),
            Tournaments = [new LeagueTournament { LeagueId = id, TournamentId = tournamentId }],
            Members = memberIds
                .Select(userId => new LeagueMember
                {
                    LeagueId = id,
                    UserId = userId,
                    User = new User { Id = userId, DisplayName = $"Usuario {userId}", Email = $"u{userId}@prode.test" },
                    JoinedAtUtc = Kickoff.AddDays(-30)
                })
                .ToList()
        });
    }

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
            CreatedAtUtc = Kickoff.AddDays(-2),
            UpdatedAtUtc = Kickoff.AddDays(-2)
        };
        _predictions.Predictions.Add(prediction);
        return prediction;
    }

    private Task<PredictionResult<PredictionDto>> UpsertAsync(int userId, int matchId, int? homeGoals, int? awayGoals, int leagueId = LeagueId) =>
        _service.UpsertAsync(userId, leagueId, matchId, new UpsertPredictionRequest(homeGoals, awayGoals));

    // --- Cargar pronóstico: cierre al comenzar el partido ---

    [Fact]
    public async Task Upsert_OneSecondBeforeKickoff_CreatesPrediction()
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, MatchId, 2, 1);

        Assert.True(result.Succeeded);
        var stored = Assert.Single(_predictions.Predictions);
        Assert.Equal((LeagueId, AnaId, MatchId, 2, 1), (stored.LeagueId, stored.UserId, stored.MatchId, stored.HomeGoals, stored.AwayGoals));
        Assert.Null(stored.Points);
        Assert.Equal(OneSecondBeforeKickoff.UtcDateTime, stored.CreatedAtUtc);
        Assert.Equal(OneSecondBeforeKickoff.UtcDateTime, stored.UpdatedAtUtc);
        Assert.Equal(new PredictionDto(stored.Id, LeagueId, MatchId, 2, 1), result.Value);
    }

    [Fact]
    public async Task Upsert_AtExactKickoff_ReturnsConflictAndSavesNothing()
    {
        _time.SetUtcNow(AtKickoff);

        var result = await UpsertAsync(AnaId, MatchId, 2, 1);

        Assert.Equal(PredictionError.Conflict, result.Error);
        Assert.Equal("El partido ya comenzó; no se pueden cargar ni modificar pronósticos", result.Message);
        Assert.Empty(_predictions.Predictions);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(60 * 60 * 3)]
    public async Task Upsert_AfterKickoff_ReturnsConflictAndSavesNothing(int secondsAfterKickoff)
    {
        _time.SetUtcNow(AtKickoff.AddSeconds(secondsAfterKickoff));

        var result = await UpsertAsync(AnaId, MatchId, 2, 1);

        Assert.Equal(PredictionError.Conflict, result.Error);
        Assert.Equal(PredictionMessages.MatchStarted, result.Message);
        Assert.Empty(_predictions.Predictions);
    }

    [Fact]
    public async Task Upsert_EditAtExactKickoff_ReturnsConflictAndKeepsOriginalPrediction()
    {
        var original = SeedPrediction(LeagueId, AnaId, MatchId, 1, 0);
        _time.SetUtcNow(AtKickoff);

        var result = await UpsertAsync(AnaId, MatchId, 3, 3);

        Assert.Equal(PredictionError.Conflict, result.Error);
        Assert.Equal(PredictionMessages.MatchStarted, result.Message);
        var stored = Assert.Single(_predictions.Predictions);
        Assert.Equal((1, 0), (stored.HomeGoals, stored.AwayGoals));
        Assert.Equal(original.UpdatedAtUtc, stored.UpdatedAtUtc);
    }

    // El cierre es por partido: que uno haya comenzado no impide pronosticar otro que todavía no empezó.
    [Fact]
    public async Task Upsert_AnotherMatchAlreadyStarted_AcceptsMatchNotStartedYet()
    {
        _time.SetUtcNow(AtKickoff.AddMinutes(30));

        var result = await UpsertAsync(AnaId, LaterMatchId, 0, 0);

        Assert.True(result.Succeeded);
        Assert.Equal(LaterMatchId, Assert.Single(_predictions.Predictions).MatchId);
    }

    // La comparación es por instante (UTC): la misma hora expresada con otro huso no cambia el resultado.
    [Fact]
    public async Task Upsert_ClockWithNonUtcOffset_ComparesInstantInUtc()
    {
        var argentina = TimeSpan.FromHours(-3);
        _time.SetUtcNow(OneSecondBeforeKickoff.ToOffset(argentina));
        var before = await UpsertAsync(AnaId, MatchId, 1, 1);

        _time.SetUtcNow(AtKickoff.ToOffset(argentina));
        var atKickoff = await UpsertAsync(AnaId, MatchId, 2, 2);

        Assert.True(before.Succeeded);
        Assert.Equal(PredictionError.Conflict, atKickoff.Error);
        Assert.Equal((1, 1), (_predictions.Predictions.Single().HomeGoals, _predictions.Predictions.Single().AwayGoals));
    }

    // --- Editar pronóstico ---

    [Fact]
    public async Task Upsert_ExistingPrediction_UpdatesItWithoutDuplicating()
    {
        var original = SeedPrediction(LeagueId, AnaId, MatchId, 1, 0);
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, MatchId, 3, 2);

        Assert.True(result.Succeeded);
        var stored = Assert.Single(_predictions.Predictions);
        Assert.Equal(original.Id, stored.Id);
        Assert.Equal((3, 2), (stored.HomeGoals, stored.AwayGoals));
        Assert.Equal(Kickoff.AddDays(-2), stored.CreatedAtUtc);
        Assert.Equal(OneSecondBeforeKickoff.UtcDateTime, stored.UpdatedAtUtc);
        Assert.Equal(new PredictionDto(original.Id, LeagueId, MatchId, 3, 2), result.Value);
    }

    [Fact]
    public async Task Upsert_TwiceBeforeKickoff_KeepsSinglePredictionWithLastValues()
    {
        _time.SetUtcNow(AtKickoff.AddHours(-2));
        await UpsertAsync(AnaId, MatchId, 1, 0);
        _time.SetUtcNow(OneSecondBeforeKickoff);

        await UpsertAsync(AnaId, MatchId, 0, 4);

        var stored = Assert.Single(_predictions.Predictions);
        Assert.Equal((0, 4), (stored.HomeGoals, stored.AwayGoals));
    }

    // Editar el propio pronóstico no toca el de otro miembro ni el de la misma persona en otra liga.
    [Fact]
    public async Task Upsert_ExistingPrediction_DoesNotChangeOtherMembersOrLeagues()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 1, 0);
        SeedPrediction(LeagueId, BetoId, MatchId, 2, 2);
        SeedPrediction(OtherLeagueId, AnaId, MatchId, 0, 1);
        _time.SetUtcNow(OneSecondBeforeKickoff);

        await UpsertAsync(AnaId, MatchId, 5, 5);

        Assert.Equal(3, _predictions.Predictions.Count);
        Assert.Equal((2, 2), Goals(_predictions.Predictions.Single(p => p.LeagueId == LeagueId && p.UserId == BetoId)));
        Assert.Equal((0, 1), Goals(_predictions.Predictions.Single(p => p.LeagueId == OtherLeagueId && p.UserId == AnaId)));
        Assert.Equal((5, 5), Goals(_predictions.Predictions.Single(p => p.LeagueId == LeagueId && p.UserId == AnaId)));
    }

    // --- Validación de goles ---

    [Theory]
    [InlineData(-1, 0, "homeGoals")]
    [InlineData(0, -1, "awayGoals")]
    [InlineData(21, 0, "homeGoals")]
    [InlineData(0, 21, "awayGoals")]
    [InlineData(int.MinValue, 0, "homeGoals")]
    [InlineData(0, int.MaxValue, "awayGoals")]
    public async Task Upsert_GoalsOutOfRange_ReturnsValidationErrorAndSavesNothing(int homeGoals, int awayGoals, string field)
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, MatchId, homeGoals, awayGoals);

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal([PredictionMessages.GoalsRange], result.ValidationErrors[field]);
        Assert.Empty(_predictions.Predictions);
    }

    [Fact]
    public async Task Upsert_BothGoalsOutOfRange_ReportsBothFields()
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, MatchId, -1, 21);

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal([PredictionMessages.GoalsRange], result.ValidationErrors["homeGoals"]);
        Assert.Equal([PredictionMessages.GoalsRange], result.ValidationErrors["awayGoals"]);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(20, 20)]
    [InlineData(0, 20)]
    [InlineData(20, 0)]
    public async Task Upsert_GoalsAtRangeLimits_IsAccepted(int homeGoals, int awayGoals)
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, MatchId, homeGoals, awayGoals);

        Assert.True(result.Succeeded);
        Assert.Equal((homeGoals, awayGoals), Goals(Assert.Single(_predictions.Predictions)));
    }

    [Theory]
    [InlineData(null, 1, "homeGoals")]
    [InlineData(1, null, "awayGoals")]
    public async Task Upsert_MissingGoals_ReturnsValidationErrorAndSavesNothing(int? homeGoals, int? awayGoals, string field)
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, MatchId, homeGoals, awayGoals);

        Assert.Equal(PredictionError.Validation, result.Error);
        Assert.Equal([PredictionMessages.GoalsRequired], result.ValidationErrors[field]);
        Assert.Empty(_predictions.Predictions);
    }

    // --- Partido y liga ---

    [Fact]
    public async Task Upsert_MatchFromAnotherTournament_ReturnsNotFoundAndSavesNothing()
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, OtherTournamentMatchId, 1, 0);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(PredictionMessages.MatchNotFound, result.Message);
        Assert.Empty(_predictions.Predictions);
    }

    [Fact]
    public async Task Upsert_UnknownMatch_ReturnsNotFoundAndSavesNothing()
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, 9999, 1, 0);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(PredictionMessages.MatchNotFound, result.Message);
        Assert.Empty(_predictions.Predictions);
    }

    // Un no miembro recibe lo mismo que si la liga no existiera, para no revelar que existe.
    [Fact]
    public async Task Upsert_NonMember_ReturnsLeagueNotFoundAndSavesNothing()
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(OutsiderId, MatchId, 1, 0);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
        Assert.Empty(_predictions.Predictions);
    }

    [Fact]
    public async Task Upsert_UnknownLeague_ReturnsLeagueNotFound()
    {
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await UpsertAsync(AnaId, MatchId, 1, 0, leagueId: 999);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
        Assert.Empty(_predictions.Predictions);
    }

    // --- Mis pronósticos ---

    [Fact]
    public async Task ListMine_ReturnsOnlyMyPredictionsInThatLeagueWithMatchData()
    {
        var mine = SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        var mineLater = SeedPrediction(LeagueId, AnaId, LaterMatchId, 0, 0);
        SeedPrediction(LeagueId, BetoId, MatchId, 3, 3);
        SeedPrediction(OtherLeagueId, AnaId, MatchId, 4, 4);

        var result = await _service.ListMineAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        var predictions = result.Value!.OrderBy(p => p.Match.KickoffUtc).ToList();
        Assert.Equal([mine.Id, mineLater.Id], predictions.Select(p => p.Id));
        Assert.Equal(
            new MyPredictionDto(
                mine.Id,
                new MatchDto(MatchId, new TeamDto(1, "Atlántida", "ATL"), new TeamDto(2, "Borealia", "BOR"), Kickoff, "Group", "Scheduled", null, null),
                2, 1, null),
            predictions[0]);
        Assert.Equal((0, 0), (predictions[1].HomeGoals, predictions[1].AwayGoals));
        Assert.Equal(("CES", "DUN"), (predictions[1].Match.HomeTeam.Code, predictions[1].Match.AwayTeam.Code));
    }

    [Fact]
    public async Task ListMine_NoPredictions_ReturnsEmptyList()
    {
        SeedPrediction(LeagueId, BetoId, MatchId, 3, 3);

        var result = await _service.ListMineAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task ListMine_NonMember_ReturnsLeagueNotFound()
    {
        var result = await _service.ListMineAsync(OutsiderId, LeagueId);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
    }

    // --- Pronósticos de todos para un partido ---

    [Fact]
    public async Task ListByMatch_OneSecondBeforeKickoff_ReturnsForbidden()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        SeedPrediction(LeagueId, BetoId, MatchId, 0, 0);
        _time.SetUtcNow(OneSecondBeforeKickoff);

        var result = await _service.ListByMatchAsync(AnaId, LeagueId, MatchId);

        Assert.Equal(PredictionError.Forbidden, result.Error);
        Assert.Equal(PredictionMessages.PredictionsHidden, result.Message);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task ListByMatch_AtExactKickoff_ReturnsAllMembersPredictionsForThatMatchAndLeague()
    {
        SeedPrediction(LeagueId, AnaId, MatchId, 2, 1);
        SeedPrediction(LeagueId, BetoId, MatchId, 0, 0);
        SeedPrediction(LeagueId, AnaId, LaterMatchId, 5, 5);
        SeedPrediction(OtherLeagueId, BetoId, MatchId, 4, 4);
        _time.SetUtcNow(AtKickoff);

        var result = await _service.ListByMatchAsync(AnaId, LeagueId, MatchId);

        Assert.True(result.Succeeded);
        Assert.Equal(
            [new MatchPredictionDto(AnaId, "Usuario 1", 2, 1, null), new MatchPredictionDto(BetoId, "Usuario 2", 0, 0, null)],
            result.Value!.OrderBy(p => p.UserId));
    }

    [Fact]
    public async Task ListByMatch_AfterKickoff_ReturnsPredictions()
    {
        SeedPrediction(LeagueId, BetoId, MatchId, 0, 0);
        _time.SetUtcNow(AtKickoff.AddHours(2));

        var result = await _service.ListByMatchAsync(AnaId, LeagueId, MatchId);

        Assert.True(result.Succeeded);
        Assert.Equal([new MatchPredictionDto(BetoId, "Usuario 2", 0, 0, null)], result.Value!);
    }

    [Fact]
    public async Task ListByMatch_NonMemberAfterKickoff_ReturnsLeagueNotFound()
    {
        SeedPrediction(LeagueId, BetoId, MatchId, 0, 0);
        _time.SetUtcNow(AtKickoff.AddHours(2));

        var result = await _service.ListByMatchAsync(OutsiderId, LeagueId, MatchId);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
        Assert.Null(result.Value);
    }

    [Theory]
    [InlineData(OtherTournamentMatchId)]
    [InlineData(9999)]
    public async Task ListByMatch_MatchNotInLeagueTournament_ReturnsNotFound(int matchId)
    {
        _time.SetUtcNow(AtKickoff.AddHours(2));

        var result = await _service.ListByMatchAsync(AnaId, LeagueId, matchId);

        Assert.Equal(PredictionError.NotFound, result.Error);
        Assert.Equal(PredictionMessages.MatchNotFound, result.Message);
    }

    // --- Mensajes en español ---

    public static TheoryData<string> AllMessages =>
    [
        PredictionMessages.ValidationFailed,
        PredictionMessages.GoalsRequired,
        PredictionMessages.GoalsRange,
        PredictionMessages.MatchNotFound,
        PredictionMessages.MatchStarted,
        PredictionMessages.PredictionsHidden
    ];

    // Control mínimo de idioma: cada mensaje contiene una palabra en español del dominio.
    [Theory]
    [MemberData(nameof(AllMessages))]
    public void Messages_AreInSpanish(string message)
    {
        string[] spanishWords = ["partido", "pronóstico", "goles", "liga", "torneo"];

        Assert.Contains(spanishWords, w => message.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    private static (int HomeGoals, int AwayGoals) Goals(Prediction prediction) => (prediction.HomeGoals, prediction.AwayGoals);

    // Repositorio de ligas en memoria: solo las lecturas que usan los pronósticos.
    private sealed class FakeLeagueRepository : ILeagueRepository
    {
        public List<League> Leagues { get; } = [];

        public Task<League?> GetByIdAsync(int leagueId, CancellationToken cancellationToken) =>
            Task.FromResult(Leagues.SingleOrDefault(l => l.Id == leagueId));

        public Task<IReadOnlyList<League>> ListByMemberAsync(int userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<League>>(Leagues.Where(l => l.Members.Any(m => m.UserId == userId)).OrderBy(l => l.Id).ToList());

        public Task<bool> InviteCodeExistsAsync(string inviteCode, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<League?> GetByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(League league, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddMemberAsync(LeagueMember member, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    // Repositorio de torneos en memoria: solo la búsqueda de partidos que usan los pronósticos.
    private sealed class FakeTournamentRepository : ITournamentRepository
    {
        public List<Match> Matches { get; } = [];

        public Task<Match?> GetMatchByIdAsync(int matchId, CancellationToken cancellationToken) =>
            Task.FromResult(Matches.SingleOrDefault(m => m.Id == matchId));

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

        public Task<IReadOnlyList<Match>> GetMatchesAsync(int tournamentId, MatchStatus? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Match>>(Matches
                .Where(m => m.TournamentId == tournamentId && (status is null || m.Status == status))
                .OrderBy(m => m.KickoffUtc)
                .ToList());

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
    }

    // Repositorio de pronósticos en memoria: asigna ids al guardar y, al listar, completa el partido
    // y el usuario de cada pronóstico como lo haría un Include en la base.
    private sealed class FakePredictionRepository(FakeTournamentRepository tournaments, FakeLeagueRepository leagues) : IPredictionRepository
    {
        public List<Prediction> Predictions { get; } = [];

        public Task<Prediction?> GetAsync(int leagueId, int userId, int matchId, CancellationToken cancellationToken) =>
            Task.FromResult(Predictions.SingleOrDefault(p => p.LeagueId == leagueId && p.UserId == userId && p.MatchId == matchId));

        public Task AddAsync(Prediction prediction, CancellationToken cancellationToken)
        {
            prediction.Id = Predictions.Count == 0 ? 1 : Predictions.Max(p => p.Id) + 1;
            Predictions.Add(prediction);
            return Task.CompletedTask;
        }

        // El pronóstico devuelto por GetAsync es la misma instancia guardada: los cambios ya quedan aplicados.
        public Task UpdateAsync(Prediction prediction, CancellationToken cancellationToken)
        {
            Assert.Contains(prediction, Predictions);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Prediction>> ListByUserAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Prediction>>(Predictions
                .Where(p => p.LeagueId == leagueId && p.UserId == userId)
                .Select(Load)
                .ToList());

        public Task<IReadOnlyList<Prediction>> ListByMatchAsync(int leagueId, int matchId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Prediction>>(Predictions
                .Where(p => p.LeagueId == leagueId && p.MatchId == matchId)
                .Select(Load)
                .ToList());

        public Task<IReadOnlyList<Prediction>> ListAllByMatchAsync(int matchId, CancellationToken cancellationToken) =>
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

        private Prediction Load(Prediction prediction)
        {
            prediction.Match = tournaments.Matches.Single(m => m.Id == prediction.MatchId);
            prediction.User = leagues.Leagues
                .SelectMany(l => l.Members)
                .First(m => m.UserId == prediction.UserId)
                .User;
            return prediction;
        }
    }
}
