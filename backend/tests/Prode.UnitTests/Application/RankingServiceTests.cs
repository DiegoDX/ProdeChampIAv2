using Prode.Application.Leagues;
using Prode.Application.Predictions;
using Prode.Application.Rankings;
using Prode.Domain.Entities;

namespace Prode.UnitTests.Application;

// Prueba el caso de uso del ranking de una liga con repositorios en memoria.
// El orden y los desempates en detalle se prueban en RankingCalculatorTests.
public sealed class RankingServiceTests
{
    private const int AnaId = 1;
    private const int BetoId = 2;
    private const int CarlaId = 3;
    private const int DarioId = 4;
    private const int OutsiderId = 5;
    private const int LeagueId = 100;
    private const int OtherLeagueId = 101;
    private const int TournamentId = 10;

    private static readonly DateTime CreatedAt = new(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly FakeLeagueRepository _leagues = new();
    private readonly FakePredictionRepository _predictions = new();
    private readonly RankingService _service;

    public RankingServiceTests()
    {
        SeedLeague(LeagueId, (AnaId, "Ana"), (BetoId, "Beto"), (CarlaId, "Carla"), (DarioId, "Darío"));
        SeedLeague(OtherLeagueId, (AnaId, "Ana"), (OutsiderId, "Eva"));
        _service = new RankingService(_leagues, _predictions);
    }

    private void SeedLeague(int id, params (int UserId, string DisplayName)[] members)
    {
        _leagues.Leagues.Add(new League
        {
            Id = id,
            Name = $"Liga {id}",
            InviteCode = $"CODE{id}",
            OwnerUserId = members[0].UserId,
            CreatedAtUtc = CreatedAt,
            Tournaments = [new LeagueTournament { LeagueId = id, TournamentId = TournamentId }],
            Members = members
                .Select(m => new LeagueMember
                {
                    LeagueId = id,
                    UserId = m.UserId,
                    User = new User { Id = m.UserId, DisplayName = m.DisplayName, Email = $"u{m.UserId}@prode.test" },
                    JoinedAtUtc = CreatedAt
                })
                .ToList()
        });
    }

    private void SeedPredictions(int leagueId, int userId, params int?[] points)
    {
        foreach (var p in points)
        {
            _predictions.Predictions.Add(new Prediction
            {
                Id = _predictions.Predictions.Count + 1,
                LeagueId = leagueId,
                UserId = userId,
                MatchId = 1000 + _predictions.Predictions.Count,
                Points = p,
                CreatedAtUtc = CreatedAt,
                UpdatedAtUtc = CreatedAt
            });
        }
    }

    private void SeedSpecial(int leagueId, int userId, int? points)
    {
        _predictions.Specials.Add(new SpecialPrediction
        {
            Id = _predictions.Specials.Count + 1,
            LeagueId = leagueId,
            UserId = userId,
            TournamentId = TournamentId,
            ChampionTeamId = 1,
            TopScorerName = "Goleador",
            Points = points
        });
    }

    [Fact]
    public async Task Get_Member_ReturnsAllMembersOrderedWithTotalsAndPositions()
    {
        SeedPredictions(LeagueId, AnaId, 5, 3);          // 8: 1 exacto, 1 ganador
        SeedPredictions(LeagueId, BetoId, 5, 5);         // 10: 2 exactos
        SeedPredictions(LeagueId, CarlaId, 3, 5, null);  // 8: 1 exacto, 1 ganador (empata con Ana)
        // Darío no pronosticó nada.

        var result = await _service.GetAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Equal(
            [
                new RankingEntryDto(1, BetoId, "Beto", 10, 2, 0),
                new RankingEntryDto(2, AnaId, "Ana", 8, 1, 1),
                new RankingEntryDto(2, CarlaId, "Carla", 8, 1, 1),
                new RankingEntryDto(4, DarioId, "Darío", 0, 0, 0)
            ],
            result.Value!.OrderBy(e => e.Position).ThenBy(e => e.UserId));
        Assert.Equal([1, 2, 2, 4], result.Value!.Select(e => e.Position));
    }

    [Fact]
    public async Task Get_MemberWithoutPredictions_AppearsWithZero()
    {
        SeedPredictions(LeagueId, AnaId, 3);

        var result = await _service.GetAsync(BetoId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Equal(4, result.Value!.Count);
        Assert.Equal(new RankingEntryDto(2, DarioId, "Darío", 0, 0, 0), result.Value!.Single(e => e.UserId == DarioId));
    }

    [Fact]
    public async Task Get_NoPredictionsInLeague_AllMembersShareFirstPositionWithZero()
    {
        var result = await _service.GetAsync(AnaId, LeagueId);

        Assert.True(result.Succeeded);
        Assert.Equal([AnaId, BetoId, CarlaId, DarioId], result.Value!.Select(e => e.UserId).Order());
        Assert.All(result.Value!, e => Assert.Equal((1, 0, 0, 0), (e.Position, e.TotalPoints, e.ExactHits, e.OutcomeHits)));
    }

    [Fact]
    public async Task Get_WithSpecialPredictionPoints_AddsThemToTotal()
    {
        SeedPredictions(LeagueId, AnaId, 5);
        SeedPredictions(LeagueId, BetoId, 5, 5);
        SeedSpecial(LeagueId, AnaId, 10);       // Ana: 15, supera a Beto
        SeedSpecial(LeagueId, BetoId, null);    // todavía sin calcular

        var result = await _service.GetAsync(AnaId, LeagueId);

        var ranking = result.Value!.OrderBy(e => e.Position).ToList();
        Assert.Equal(new RankingEntryDto(1, AnaId, "Ana", 15, 1, 0), ranking[0]);
        Assert.Equal(new RankingEntryDto(2, BetoId, "Beto", 10, 2, 0), ranking[1]);
    }

    // Los pronósticos de la misma persona en otra liga no suman en esta.
    [Fact]
    public async Task Get_PredictionsFromOtherLeague_AreNotCounted()
    {
        SeedPredictions(LeagueId, AnaId, 3);
        SeedPredictions(OtherLeagueId, AnaId, 5, 5);
        SeedSpecial(OtherLeagueId, AnaId, 20);

        var result = await _service.GetAsync(AnaId, LeagueId);

        var ana = result.Value!.Single(e => e.UserId == AnaId);
        Assert.Equal((3, 0, 1), (ana.TotalPoints, ana.ExactHits, ana.OutcomeHits));
    }

    [Fact]
    public async Task Get_OtherLeague_ListsOnlyItsMembers()
    {
        var result = await _service.GetAsync(OutsiderId, OtherLeagueId);

        Assert.True(result.Succeeded);
        Assert.Equal([AnaId, OutsiderId], result.Value!.Select(e => e.UserId).Order());
    }

    // Un no miembro recibe lo mismo que si la liga no existiera, para no revelar que existe.
    [Fact]
    public async Task Get_NonMember_ReturnsLeagueNotFound()
    {
        SeedPredictions(LeagueId, AnaId, 5);

        var result = await _service.GetAsync(OutsiderId, LeagueId);

        Assert.Equal(LeagueError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task Get_UnknownLeague_ReturnsLeagueNotFound()
    {
        var result = await _service.GetAsync(AnaId, 999);

        Assert.Equal(LeagueError.NotFound, result.Error);
        Assert.Equal(LeagueMessages.LeagueNotFound, result.Message);
    }

    // Repositorio de ligas en memoria: solo la lectura por id que usa el ranking.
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

    // Repositorio de pronósticos en memoria: solo las lecturas por liga que usa el ranking.
    private sealed class FakePredictionRepository : IPredictionRepository
    {
        public List<Prediction> Predictions { get; } = [];
        public List<SpecialPrediction> Specials { get; } = [];

        public Task<IReadOnlyList<Prediction>> ListByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Prediction>>(Predictions.Where(p => p.LeagueId == leagueId).ToList());

        public Task<SpecialPrediction?> GetSpecialAsync(int leagueId, int userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task UpdateSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByTournamentAsync(int tournamentId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SpecialPrediction>> ListSpecialByLeagueAsync(int leagueId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SpecialPrediction>>(Specials.Where(s => s.LeagueId == leagueId).ToList());

        public Task<IReadOnlyList<Prediction>> ListAllByMatchAsync(int matchId, CancellationToken cancellationToken) =>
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
    }
}
