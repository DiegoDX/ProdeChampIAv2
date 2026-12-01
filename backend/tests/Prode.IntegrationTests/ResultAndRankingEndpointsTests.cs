using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Prode.Application.Auth;
using Prode.Application.Leagues;
using Prode.Application.Rankings;
using Prode.Application.Results;
using Prode.Application.Tournaments;
using Prode.Domain.Entities;
using Prode.Domain.Enums;
using Prode.Infrastructure.Persistence;

namespace Prode.IntegrationTests;

// Prueba de punta a punta la carga de resultados reales (solo administrador) y el ranking de la liga.
// La Api corre con un reloj falso para controlar el instante exacto del inicio de cada partido.
// Cada test usa su propia factory, así la base en memoria empieza vacía.
public sealed class ResultAndRankingEndpointsTests : IDisposable
{
    private const string Password = "secreto123";

    private static readonly DateTimeOffset Kickoff = new(2026, 6, 15, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SecondKickoff = Kickoff.AddMinutes(10);

    // Los tokens duran 60 minutos: se emiten media hora antes del primer partido para que sigan
    // vigentes cuando ya comenzaron los dos partidos.
    private static readonly DateTimeOffset Start = Kickoff.AddMinutes(-30);
    private static readonly DateTimeOffset BothStarted = SecondKickoff.AddMinutes(5);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly ProdeApiFactory _factory;
    private readonly HttpClient _client;

    public ResultAndRankingEndpointsTests()
    {
        _factory = new ProdeApiFactory(_time);
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // Datos comunes: Ana (dueña), Beto, Carla y Darío son miembros de la liga; Eva no.
    // Ana y Beto también están en otra liga del mismo torneo.
    private sealed record Scenario(
        AuthResponse Admin,
        AuthResponse Ana,
        AuthResponse Beto,
        AuthResponse Carla,
        AuthResponse Dario,
        AuthResponse Eva,
        int TournamentId,
        LeagueDto League,
        LeagueDto OtherLeague,
        MatchDto Match,
        MatchDto SecondMatch);

    private async Task<AuthResponse> RegisterAsync(string email, string displayName)
    {
        var response = await _client.PostAsJsonAsync("/auth/register", new { email, displayName, password = Password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private async Task<int> ImportTournamentAsync(string adminToken)
    {
        var body = new
        {
            name = "Copa Ficticia 2026",
            teams = new[]
            {
                new { name = "Atlántida", code = "ATL" },
                new { name = "Borealia", code = "BOR" },
                new { name = "Costa Esmeralda", code = "CES" },
                new { name = "Dunas del Sur", code = "DUN" }
            },
            matches = new[]
            {
                new { homeCode = "ATL", awayCode = "BOR", kickoffUtc = Iso(Kickoff), stage = "Group" },
                new { homeCode = "CES", awayCode = "DUN", kickoffUtc = Iso(SecondKickoff), stage = "Group" }
            }
        };
        var response = await SendAsync(HttpMethod.Post, "/admin/tournaments/import", adminToken, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ImportTournamentResponse>())!.Id;
    }

    private static string Iso(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private async Task<LeagueDto> CreateLeagueAsync(string ownerToken, string name, int tournamentId, params AuthResponse[] joiners)
    {
        var created = await SendAsync(HttpMethod.Post, "/leagues", ownerToken, new { name, tournamentId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var league = (await created.Content.ReadFromJsonAsync<LeagueDto>())!;
        foreach (var joiner in joiners)
        {
            var joined = await SendAsync(HttpMethod.Post, "/leagues/join", joiner.Token, new { inviteCode = league.InviteCode });
            Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        }
        return league;
    }

    private async Task<Scenario> ArrangeAsync()
    {
        var admin = await RegisterAsync(ProdeApiFactory.AdminEmail, "Admin");
        var tournamentId = await ImportTournamentAsync(admin.Token);
        var matchesResponse = await SendAsync(HttpMethod.Get, $"/tournaments/{tournamentId}/matches", admin.Token);
        var matches = (await matchesResponse.Content.ReadFromJsonAsync<List<MatchDto>>())!;

        var ana = await RegisterAsync("ana@prode.test", "Ana");
        var beto = await RegisterAsync("beto@prode.test", "Beto");
        var carla = await RegisterAsync("carla@prode.test", "Carla");
        var dario = await RegisterAsync("dario@prode.test", "Darío");
        var eva = await RegisterAsync("eva@prode.test", "Eva");

        var league = await CreateLeagueAsync(ana.Token, "Los Pibes", tournamentId, beto, carla, dario);
        var otherLeague = await CreateLeagueAsync(ana.Token, "La Oficina", tournamentId, beto);

        return new Scenario(
            admin, ana, beto, carla, dario, eva, tournamentId, league, otherLeague,
            matches.Single(m => m.KickoffUtc == Kickoff.UtcDateTime),
            matches.Single(m => m.KickoffUtc == SecondKickoff.UtcDateTime));
    }

    private async Task PredictAsync(string token, int leagueId, int matchId, int homeGoals, int awayGoals)
    {
        var response = await SendAsync(HttpMethod.Put, $"/leagues/{leagueId}/matches/{matchId}/prediction", token, new { homeGoals, awayGoals });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private Task<HttpResponseMessage> PutResultAsync(string? token, int matchId, object body) =>
        SendAsync(HttpMethod.Put, $"/admin/matches/{matchId}/result", token, body);

    private async Task PutResultOkAsync(string token, int matchId, int homeGoals, int awayGoals)
    {
        var response = await PutResultAsync(token, matchId, new { homeGoals, awayGoals });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<List<RankingEntryDto>> GetRankingOkAsync(string token, int leagueId)
    {
        var response = await SendAsync(HttpMethod.Get, $"/leagues/{leagueId}/ranking", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<RankingEntryDto>>())!;
    }

    private async Task<Match> StoredMatchAsync(int matchId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        return await db.Matches.AsNoTracking().SingleAsync(m => m.Id == matchId);
    }

    // Puntos guardados de cada pronóstico del partido, por liga y usuario.
    private async Task<Dictionary<(int LeagueId, int UserId), int?>> StoredPointsAsync(int matchId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        var predictions = await db.Predictions.AsNoTracking().Where(p => p.MatchId == matchId).ToListAsync();
        return predictions.ToDictionary(p => (p.LeagueId, p.UserId), p => p.Points);
    }

    // --- PUT /admin/matches/{matchId}/result: cargar resultado ---

    [Fact]
    public async Task PutResult_AfterKickoff_Returns200MarksMatchFinishedAndScoresPredictionsInAllLeagues()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);        // exacto
        await PredictAsync(s.Beto.Token, s.League.Id, s.Match.Id, 1, 0);       // ganador
        await PredictAsync(s.Carla.Token, s.League.Id, s.Match.Id, 0, 2);      // fallo
        await PredictAsync(s.Ana.Token, s.OtherLeague.Id, s.Match.Id, 1, 1);   // fallo
        await PredictAsync(s.Beto.Token, s.OtherLeague.Id, s.Match.Id, 2, 1);  // exacto
        await PredictAsync(s.Ana.Token, s.League.Id, s.SecondMatch.Id, 2, 1);  // otro partido
        _time.SetUtcNow(Kickoff.AddMinutes(5));

        var response = await PutResultAsync(s.Admin.Token, s.Match.Id, new { homeGoals = 2, awayGoals = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var match = (await response.Content.ReadFromJsonAsync<MatchDto>())!;
        Assert.Equal((s.Match.Id, "Finished", (int?)2, (int?)1), (match.Id, match.Status, match.HomeGoals, match.AwayGoals));

        var stored = await StoredMatchAsync(s.Match.Id);
        Assert.Equal((MatchStatus.Finished, (int?)2, (int?)1), (stored.Status, stored.HomeGoals, stored.AwayGoals));

        var points = await StoredPointsAsync(s.Match.Id);
        Assert.Equal(5, points[(s.League.Id, s.Ana.User.Id)]);
        Assert.Equal(3, points[(s.League.Id, s.Beto.User.Id)]);
        Assert.Equal(0, points[(s.League.Id, s.Carla.User.Id)]);
        Assert.Equal(0, points[(s.OtherLeague.Id, s.Ana.User.Id)]);
        Assert.Equal(5, points[(s.OtherLeague.Id, s.Beto.User.Id)]);

        // El otro partido no se toca.
        Assert.Null((await StoredPointsAsync(s.SecondMatch.Id))[(s.League.Id, s.Ana.User.Id)]);
        Assert.Equal(MatchStatus.Scheduled, (await StoredMatchAsync(s.SecondMatch.Id)).Status);
    }

    [Fact]
    public async Task PutResult_Correction_RecalculatesPoints()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);
        await PredictAsync(s.Beto.Token, s.League.Id, s.Match.Id, 0, 0);
        await PredictAsync(s.Beto.Token, s.OtherLeague.Id, s.Match.Id, 1, 1);
        _time.SetUtcNow(Kickoff.AddMinutes(5));
        await PutResultOkAsync(s.Admin.Token, s.Match.Id, 2, 1);

        await PutResultOkAsync(s.Admin.Token, s.Match.Id, 1, 1);

        var stored = await StoredMatchAsync(s.Match.Id);
        Assert.Equal((MatchStatus.Finished, (int?)1, (int?)1), (stored.Status, stored.HomeGoals, stored.AwayGoals));
        var points = await StoredPointsAsync(s.Match.Id);
        Assert.Equal(0, points[(s.League.Id, s.Ana.User.Id)]);
        Assert.Equal(3, points[(s.League.Id, s.Beto.User.Id)]);
        Assert.Equal(5, points[(s.OtherLeague.Id, s.Beto.User.Id)]);
    }

    [Fact]
    public async Task PutResult_AtExactKickoff_Returns200()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);
        _time.SetUtcNow(Kickoff);

        var response = await PutResultAsync(s.Admin.Token, s.Match.Id, new { homeGoals = 2, awayGoals = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(5, (await StoredPointsAsync(s.Match.Id))[(s.League.Id, s.Ana.User.Id)]);
    }

    [Fact]
    public async Task PutResult_OneSecondBeforeKickoff_Returns409WithSpanishMessageAndSavesNothing()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);
        _time.SetUtcNow(Kickoff.AddSeconds(-1));

        var response = await PutResultAsync(s.Admin.Token, s.Match.Id, new { homeGoals = 2, awayGoals = 1 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("El partido todavía no comenzó; no se puede cargar su resultado.", problem!.Title);
        var stored = await StoredMatchAsync(s.Match.Id);
        Assert.Equal((MatchStatus.Scheduled, (int?)null, (int?)null), (stored.Status, stored.HomeGoals, stored.AwayGoals));
        Assert.Null((await StoredPointsAsync(s.Match.Id))[(s.League.Id, s.Ana.User.Id)]);
    }

    [Theory]
    [InlineData(-1, 0, "homeGoals")]
    [InlineData(0, -1, "awayGoals")]
    public async Task PutResult_NegativeGoals_Returns400WithSpanishMessageAndSavesNothing(int homeGoals, int awayGoals, string field)
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddMinutes(5));

        var response = await PutResultAsync(s.Admin.Token, s.Match.Id, new { homeGoals, awayGoals });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([MatchResultMessages.GoalsNegative], problem.Errors[field]);
        Assert.Equal(MatchStatus.Scheduled, (await StoredMatchAsync(s.Match.Id)).Status);
    }

    [Fact]
    public async Task PutResult_MissingGoals_Returns400WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddMinutes(5));

        var response = await PutResultAsync(s.Admin.Token, s.Match.Id, new { homeGoals = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([MatchResultMessages.GoalsRequired], problem.Errors["awayGoals"]);
        Assert.Equal(MatchStatus.Scheduled, (await StoredMatchAsync(s.Match.Id)).Status);
    }

    [Fact]
    public async Task PutResult_UnknownMatch_Returns404WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddMinutes(5));

        var response = await PutResultAsync(s.Admin.Token, 9999, new { homeGoals = 1, awayGoals = 0 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(MatchResultMessages.MatchNotFound, problem!.Title);
    }

    [Fact]
    public async Task PutResult_NonAdmin_Returns403AndSavesNothing()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);
        _time.SetUtcNow(Kickoff.AddMinutes(5));

        var response = await PutResultAsync(s.Ana.Token, s.Match.Id, new { homeGoals = 2, awayGoals = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(MatchStatus.Scheduled, (await StoredMatchAsync(s.Match.Id)).Status);
        Assert.Null((await StoredPointsAsync(s.Match.Id))[(s.League.Id, s.Ana.User.Id)]);
    }

    // --- GET /leagues/{leagueId}/ranking ---

    // Ana y Beto empatan en todo (comparten el 1.º), Carla queda 3.ª y Darío, sin pronósticos, 4.º con 0.
    [Fact]
    public async Task GetRanking_AfterResults_ReturnsMembersOrderedWithSharedPositionsAndZeroForMemberWithoutPredictions()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);          // 5
        await PredictAsync(s.Ana.Token, s.League.Id, s.SecondMatch.Id, 1, 1);    // 3
        await PredictAsync(s.Beto.Token, s.League.Id, s.Match.Id, 1, 0);         // 3
        await PredictAsync(s.Beto.Token, s.League.Id, s.SecondMatch.Id, 0, 0);   // 5
        await PredictAsync(s.Carla.Token, s.League.Id, s.Match.Id, 3, 0);        // 3
        await PredictAsync(s.Carla.Token, s.League.Id, s.SecondMatch.Id, 2, 2);  // 3
        await PredictAsync(s.Ana.Token, s.OtherLeague.Id, s.Match.Id, 0, 3);     // otra liga: no suma aquí
        _time.SetUtcNow(BothStarted);
        await PutResultOkAsync(s.Admin.Token, s.Match.Id, 2, 1);
        await PutResultOkAsync(s.Admin.Token, s.SecondMatch.Id, 0, 0);

        var ranking = await GetRankingOkAsync(s.Dario.Token, s.League.Id);

        Assert.Equal(
            [
                new RankingEntryDto(1, s.Ana.User.Id, "Ana", 8, 1, 1),
                new RankingEntryDto(1, s.Beto.User.Id, "Beto", 8, 1, 1),
                new RankingEntryDto(3, s.Carla.User.Id, "Carla", 6, 0, 2),
                new RankingEntryDto(4, s.Dario.User.Id, "Darío", 0, 0, 0)
            ],
            ranking.OrderBy(e => e.Position).ThenBy(e => e.UserId));
        Assert.Equal([1, 1, 3, 4], ranking.Select(e => e.Position));
    }

    // Mismos puntos: va primero quien tiene más resultados exactos. Con dos partidos el empate en puntos
    // con distintos exactos solo se da sumando un pronóstico especial, que se guarda directo en la base.
    [Fact]
    public async Task GetRanking_TiedPoints_MoreExactHitsRanksFirst()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);          // 5
        await PredictAsync(s.Ana.Token, s.League.Id, s.SecondMatch.Id, 0, 0);    // 5 → 10, 2 exactos
        await PredictAsync(s.Beto.Token, s.League.Id, s.Match.Id, 3, 0);         // 3
        await PredictAsync(s.Beto.Token, s.League.Id, s.SecondMatch.Id, 1, 1);   // 3 → 6
        await SeedSpecialPredictionAsync(s, s.Carla.User.Id, points: 10);       // 10, 0 exactos
        _time.SetUtcNow(BothStarted);
        await PutResultOkAsync(s.Admin.Token, s.Match.Id, 2, 1);
        await PutResultOkAsync(s.Admin.Token, s.SecondMatch.Id, 0, 0);

        var ranking = await GetRankingOkAsync(s.Ana.Token, s.League.Id);

        Assert.Equal(
            [
                new RankingEntryDto(1, s.Ana.User.Id, "Ana", 10, 2, 0),
                new RankingEntryDto(2, s.Carla.User.Id, "Carla", 10, 0, 0),
                new RankingEntryDto(3, s.Beto.User.Id, "Beto", 6, 0, 2),
                new RankingEntryDto(4, s.Dario.User.Id, "Darío", 0, 0, 0)
            ],
            ranking);
    }

    [Fact]
    public async Task GetRanking_WithSpecialPredictionPoints_AddsThemToTotal()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Beto.Token, s.League.Id, s.Match.Id, 2, 1);   // 5
        await SeedSpecialPredictionAsync(s, s.Carla.User.Id, points: 10);
        _time.SetUtcNow(Kickoff.AddMinutes(5));
        await PutResultOkAsync(s.Admin.Token, s.Match.Id, 2, 1);

        var ranking = await GetRankingOkAsync(s.Ana.Token, s.League.Id);

        Assert.Equal(new RankingEntryDto(1, s.Carla.User.Id, "Carla", 10, 0, 0), ranking[0]);
        Assert.Equal(new RankingEntryDto(2, s.Beto.User.Id, "Beto", 5, 1, 0), ranking[1]);
    }

    [Fact]
    public async Task GetRanking_BeforeAnyResult_AllMembersShareFirstPositionWithZero()
    {
        var s = await ArrangeAsync();
        await PredictAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);

        var ranking = await GetRankingOkAsync(s.Ana.Token, s.League.Id);

        Assert.Equal(
            [s.Ana.User.Id, s.Beto.User.Id, s.Carla.User.Id, s.Dario.User.Id],
            ranking.Select(e => e.UserId).Order());
        Assert.All(ranking, e => Assert.Equal((1, 0, 0, 0), (e.Position, e.TotalPoints, e.ExactHits, e.OutcomeHits)));
    }

    // Un no miembro recibe lo mismo que si la liga no existiera, para no revelar que existe.
    [Fact]
    public async Task GetRanking_NonMember_Returns404WithSpanishMessage()
    {
        var s = await ArrangeAsync();

        var response = await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/ranking", s.Eva.Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.LeagueNotFound, problem!.Title);
    }

    [Fact]
    public async Task GetRanking_UnknownLeague_Returns404()
    {
        var s = await ArrangeAsync();

        var response = await SendAsync(HttpMethod.Get, "/leagues/9999/ranking", s.Ana.Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.LeagueNotFound, problem!.Title);
    }

    // --- Autenticación ---

    [Theory]
    [InlineData("PUT", "/admin/matches/1/result")]
    [InlineData("GET", "/leagues/1/ranking")]
    public async Task Endpoints_WithoutToken_Return401(string method, string url)
    {
        var body = method == "PUT" ? new { homeGoals = 1, awayGoals = 0 } : null;

        var response = await SendAsync(new HttpMethod(method), url, token: null, body);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // Todavía no hay endpoint para el pronóstico de campeón y goleador: se guarda directo en la base,
    // con los puntos ya calculados (null = todavía sin calcular).
    private async Task SeedSpecialPredictionAsync(Scenario s, int userId, int? points)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        db.SpecialPredictions.Add(new SpecialPrediction
        {
            LeagueId = s.League.Id,
            UserId = userId,
            TournamentId = s.TournamentId,
            ChampionTeamId = s.Match.HomeTeam.Id,
            TopScorerName = "Goleador Ficticio",
            Points = points
        });
        await db.SaveChangesAsync();
    }
}
