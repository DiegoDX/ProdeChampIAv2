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
using Prode.Application.Predictions;
using Prode.Application.Tournaments;
using Prode.Infrastructure.Persistence;

namespace Prode.IntegrationTests;

// Prueba los endpoints de pronósticos de partidos de punta a punta (HTTP, autenticación y base de datos).
// La Api corre con un reloj falso para controlar el instante exacto del inicio de cada partido.
// Cada test usa su propia factory, así la base en memoria empieza vacía.
public sealed class PredictionEndpointsTests : IDisposable
{
    private const string Password = "secreto123";

    private static readonly DateTimeOffset Kickoff = new(2026, 6, 15, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LaterKickoff = new(2026, 6, 15, 22, 0, 0, TimeSpan.Zero);

    // Los tokens duran 60 minutos: se emiten media hora antes del inicio para que sigan vigentes
    // en el inicio y un rato después.
    private static readonly DateTimeOffset Start = Kickoff.AddMinutes(-30);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly ProdeApiFactory _factory;
    private readonly HttpClient _client;

    public PredictionEndpointsTests()
    {
        _factory = new ProdeApiFactory(_time);
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // Datos comunes: Ana (dueña) y Beto son miembros de la liga; Carla no.
    private sealed record Scenario(
        AuthResponse Ana,
        AuthResponse Beto,
        AuthResponse Carla,
        LeagueDto League,
        MatchDto Match,
        MatchDto LaterMatch,
        MatchDto OtherTournamentMatch);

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

    private async Task<IReadOnlyList<MatchDto>> ImportTournamentAsync(string adminToken, string name, params (string Home, string Away, DateTimeOffset Kickoff)[] matches)
    {
        var body = new
        {
            name,
            teams = new[]
            {
                new { name = "Atlántida", code = "ATL" },
                new { name = "Borealia", code = "BOR" },
                new { name = "Costa Esmeralda", code = "CES" },
                new { name = "Dunas del Sur", code = "DUN" }
            },
            matches = matches.Select(m => new
            {
                homeCode = m.Home,
                awayCode = m.Away,
                kickoffUtc = m.Kickoff.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                stage = "Group"
            }).ToArray()
        };
        var response = await SendAsync(HttpMethod.Post, "/admin/tournaments/import", adminToken, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var tournamentId = (await response.Content.ReadFromJsonAsync<ImportTournamentResponse>())!.Id;

        var matchesResponse = await SendAsync(HttpMethod.Get, $"/tournaments/{tournamentId}/matches", adminToken);
        Assert.Equal(HttpStatusCode.OK, matchesResponse.StatusCode);
        return (await matchesResponse.Content.ReadFromJsonAsync<List<MatchDto>>())!;
    }

    private async Task<Scenario> ArrangeAsync()
    {
        var admin = await RegisterAsync(ProdeApiFactory.AdminEmail, "Admin");
        var matches = await ImportTournamentAsync(admin.Token, "Copa Ficticia 2026", ("ATL", "BOR", Kickoff), ("CES", "DUN", LaterKickoff));
        var otherMatches = await ImportTournamentAsync(admin.Token, "Otra Copa 2026", ("ATL", "CES", Kickoff));
        var tournamentId = await GetTournamentIdAsync(matches[0].Id);

        var ana = await RegisterAsync("ana@prode.test", "Ana");
        var beto = await RegisterAsync("beto@prode.test", "Beto");
        var carla = await RegisterAsync("carla@prode.test", "Carla");

        var created = await SendAsync(HttpMethod.Post, "/leagues", ana.Token, new { name = "Los Pibes", tournamentId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var league = (await created.Content.ReadFromJsonAsync<LeagueDto>())!;
        var joined = await SendAsync(HttpMethod.Post, "/leagues/join", beto.Token, new { inviteCode = league.InviteCode });
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);

        return new Scenario(
            ana, beto, carla, league,
            matches.Single(m => m.KickoffUtc == Kickoff.UtcDateTime),
            matches.Single(m => m.KickoffUtc == LaterKickoff.UtcDateTime),
            Assert.Single(otherMatches));
    }

    private async Task<int> GetTournamentIdAsync(int matchId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        return (await db.Matches.SingleAsync(m => m.Id == matchId)).TournamentId;
    }

    private Task<HttpResponseMessage> PutPredictionAsync(string? token, int leagueId, int matchId, object body) =>
        SendAsync(HttpMethod.Put, $"/leagues/{leagueId}/matches/{matchId}/prediction", token, body);

    private async Task<PredictionDto> PutPredictionOkAsync(string token, int leagueId, int matchId, int homeGoals, int awayGoals)
    {
        var response = await PutPredictionAsync(token, leagueId, matchId, new { homeGoals, awayGoals });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PredictionDto>())!;
    }

    private async Task<List<(int UserId, int HomeGoals, int AwayGoals)>> StoredPredictionsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        var predictions = await db.Predictions.AsNoTracking().ToListAsync();
        return predictions.Select(p => (p.UserId, p.HomeGoals, p.AwayGoals)).ToList();
    }

    // --- PUT /leagues/{leagueId}/matches/{matchId}/prediction: cierre al comenzar el partido ---

    [Fact]
    public async Task Put_OneSecondBeforeKickoff_Returns200AndSavesPrediction()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddSeconds(-1));

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, s.Match.Id, new { homeGoals = 2, awayGoals = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var prediction = (await response.Content.ReadFromJsonAsync<PredictionDto>())!;
        Assert.Equal((s.League.Id, s.Match.Id, 2, 1), (prediction.LeagueId, prediction.MatchId, prediction.HomeGoals, prediction.AwayGoals));
        Assert.Equal([(s.Ana.User.Id, 2, 1)], await StoredPredictionsAsync());
    }

    [Fact]
    public async Task Put_AtExactKickoff_Returns409WithSpanishMessageAndSavesNothing()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff);

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, s.Match.Id, new { homeGoals = 2, awayGoals = 1 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("El partido ya comenzó; no se pueden cargar ni modificar pronósticos", problem!.Title);
        Assert.Empty(await StoredPredictionsAsync());
    }

    [Fact]
    public async Task Put_AfterKickoff_Returns409AndSavesNothing()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddMinutes(10));

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, s.Match.Id, new { homeGoals = 2, awayGoals = 1 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(PredictionMessages.MatchStarted, problem!.Title);
        Assert.Empty(await StoredPredictionsAsync());
    }

    [Fact]
    public async Task Put_EditAtExactKickoff_Returns409AndKeepsOriginalPrediction()
    {
        var s = await ArrangeAsync();
        await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.Match.Id, 1, 0);
        _time.SetUtcNow(Kickoff);

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, s.Match.Id, new { homeGoals = 3, awayGoals = 3 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal([(s.Ana.User.Id, 1, 0)], await StoredPredictionsAsync());
    }

    // --- Editar ---

    [Fact]
    public async Task Put_ExistingPrediction_UpdatesItWithoutDuplicating()
    {
        var s = await ArrangeAsync();
        var created = await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.Match.Id, 1, 0);
        _time.SetUtcNow(Kickoff.AddSeconds(-1));

        var updated = await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.Match.Id, 3, 2);

        Assert.Equal(created.Id, updated.Id);
        Assert.Equal((3, 2), (updated.HomeGoals, updated.AwayGoals));
        Assert.Equal([(s.Ana.User.Id, 3, 2)], await StoredPredictionsAsync());
    }

    // --- Validación de goles ---

    [Theory]
    [InlineData(-1, 0, "homeGoals")]
    [InlineData(0, -1, "awayGoals")]
    [InlineData(21, 0, "homeGoals")]
    [InlineData(0, 21, "awayGoals")]
    public async Task Put_GoalsOutOfRange_Returns400WithSpanishMessageAndSavesNothing(int homeGoals, int awayGoals, string field)
    {
        var s = await ArrangeAsync();

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, s.Match.Id, new { homeGoals, awayGoals });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([PredictionMessages.GoalsRange], problem.Errors[field]);
        Assert.Empty(await StoredPredictionsAsync());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(20, 20)]
    public async Task Put_GoalsAtRangeLimits_Returns200(int homeGoals, int awayGoals)
    {
        var s = await ArrangeAsync();

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, s.Match.Id, new { homeGoals, awayGoals });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([(s.Ana.User.Id, homeGoals, awayGoals)], await StoredPredictionsAsync());
    }

    [Fact]
    public async Task Put_MissingGoals_Returns400WithSpanishMessage()
    {
        var s = await ArrangeAsync();

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, s.Match.Id, new { homeGoals = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([PredictionMessages.GoalsRequired], problem.Errors["awayGoals"]);
        Assert.Empty(await StoredPredictionsAsync());
    }

    // --- Partido y liga ---

    [Fact]
    public async Task Put_MatchFromAnotherTournament_Returns404WithSpanishMessageAndSavesNothing()
    {
        var s = await ArrangeAsync();

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, s.OtherTournamentMatch.Id, new { homeGoals = 1, awayGoals = 0 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(PredictionMessages.MatchNotFound, problem!.Title);
        Assert.Empty(await StoredPredictionsAsync());
    }

    [Fact]
    public async Task Put_UnknownMatch_Returns404WithSpanishMessage()
    {
        var s = await ArrangeAsync();

        var response = await PutPredictionAsync(s.Ana.Token, s.League.Id, 9999, new { homeGoals = 1, awayGoals = 0 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(PredictionMessages.MatchNotFound, problem!.Title);
    }

    // Un no miembro recibe lo mismo que si la liga no existiera, para no revelar que existe.
    // El reloj queda después del inicio del primer partido (así el 404 no se confunde con el 403 de
    // pronósticos ocultos) y el PUT apunta al partido que todavía no empezó (para no confundirlo con el 409).
    [Theory]
    [InlineData("put")]
    [InlineData("mine")]
    [InlineData("match")]
    public async Task Endpoints_NonMember_Return404WithLeagueNotFound(string endpoint)
    {
        var s = await ArrangeAsync();
        await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.Match.Id, 1, 0);
        _time.SetUtcNow(Kickoff.AddMinutes(10));

        var response = endpoint switch
        {
            "put" => await PutPredictionAsync(s.Carla.Token, s.League.Id, s.LaterMatch.Id, new { homeGoals = 1, awayGoals = 0 }),
            "mine" => await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/predictions/me", s.Carla.Token),
            _ => await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/matches/{s.Match.Id}/predictions", s.Carla.Token)
        };

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.LeagueNotFound, problem!.Title);
        Assert.Equal([(s.Ana.User.Id, 1, 0)], await StoredPredictionsAsync());
    }

    // --- GET /leagues/{leagueId}/predictions/me ---

    [Fact]
    public async Task GetMine_ReturnsOnlyMyPredictionsInLeagueWithMatchData()
    {
        var s = await ArrangeAsync();
        var otherLeagueResponse = await SendAsync(HttpMethod.Post, "/leagues", s.Ana.Token, new { name = "Otra Liga", tournamentId = await GetTournamentIdAsync(s.Match.Id) });
        var otherLeague = (await otherLeagueResponse.Content.ReadFromJsonAsync<LeagueDto>())!;
        await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);
        await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.LaterMatch.Id, 0, 0);
        await PutPredictionOkAsync(s.Beto.Token, s.League.Id, s.Match.Id, 3, 3);
        await PutPredictionOkAsync(s.Ana.Token, otherLeague.Id, s.Match.Id, 4, 4);

        var response = await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/predictions/me", s.Ana.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var predictions = (await response.Content.ReadFromJsonAsync<List<MyPredictionDto>>())!
            .OrderBy(p => p.Match.KickoffUtc)
            .ToList();
        Assert.Equal(2, predictions.Count);
        Assert.Equal(s.Match, predictions[0].Match);
        Assert.Equal((2, 1), (predictions[0].HomeGoals, predictions[0].AwayGoals));
        Assert.Equal(s.LaterMatch, predictions[1].Match);
        Assert.Equal((0, 0), (predictions[1].HomeGoals, predictions[1].AwayGoals));
    }

    [Fact]
    public async Task GetMine_NoPredictions_Returns200WithEmptyList()
    {
        var s = await ArrangeAsync();
        await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);

        var response = await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/predictions/me", s.Beto.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<List<MyPredictionDto>>())!);
    }

    // --- GET /leagues/{leagueId}/matches/{matchId}/predictions: solo desde el inicio ---

    [Fact]
    public async Task GetMatchPredictions_OneSecondBeforeKickoff_Returns403WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);
        await PutPredictionOkAsync(s.Beto.Token, s.League.Id, s.Match.Id, 0, 0);
        _time.SetUtcNow(Kickoff.AddSeconds(-1));

        var response = await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/matches/{s.Match.Id}/predictions", s.Ana.Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(PredictionMessages.PredictionsHidden, problem!.Title);
    }

    [Fact]
    public async Task GetMatchPredictions_AtExactKickoff_Returns200WithAllMembersPredictions()
    {
        var s = await ArrangeAsync();
        await PutPredictionOkAsync(s.Ana.Token, s.League.Id, s.Match.Id, 2, 1);
        await PutPredictionOkAsync(s.Beto.Token, s.League.Id, s.Match.Id, 0, 0);
        await PutPredictionOkAsync(s.Beto.Token, s.League.Id, s.LaterMatch.Id, 5, 5);
        _time.SetUtcNow(Kickoff);

        var response = await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/matches/{s.Match.Id}/predictions", s.Beto.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var predictions = (await response.Content.ReadFromJsonAsync<List<MatchPredictionDto>>())!;
        Assert.Equal(
            [new MatchPredictionDto(s.Ana.User.Id, "Ana", 2, 1, null), new MatchPredictionDto(s.Beto.User.Id, "Beto", 0, 0, null)],
            predictions.OrderBy(p => p.UserId));
    }

    [Fact]
    public async Task GetMatchPredictions_AfterKickoff_Returns200()
    {
        var s = await ArrangeAsync();
        await PutPredictionOkAsync(s.Beto.Token, s.League.Id, s.Match.Id, 0, 0);
        _time.SetUtcNow(Kickoff.AddMinutes(10));

        var response = await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/matches/{s.Match.Id}/predictions", s.Ana.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var prediction = Assert.Single((await response.Content.ReadFromJsonAsync<List<MatchPredictionDto>>())!);
        Assert.Equal((s.Beto.User.Id, "Beto", 0, 0), (prediction.UserId, prediction.DisplayName, prediction.HomeGoals, prediction.AwayGoals));
    }

    [Fact]
    public async Task GetMatchPredictions_MatchFromAnotherTournament_Returns404()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddMinutes(10));

        var response = await SendAsync(HttpMethod.Get, $"/leagues/{s.League.Id}/matches/{s.OtherTournamentMatch.Id}/predictions", s.Ana.Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(PredictionMessages.MatchNotFound, problem!.Title);
    }

    // --- Autenticación ---

    [Theory]
    [InlineData("PUT", "/leagues/1/matches/1/prediction")]
    [InlineData("GET", "/leagues/1/predictions/me")]
    [InlineData("GET", "/leagues/1/matches/1/predictions")]
    public async Task Endpoints_WithoutToken_Return401(string method, string url)
    {
        var body = method == "PUT" ? new { homeGoals = 1, awayGoals = 0 } : null;

        var response = await SendAsync(new HttpMethod(method), url, token: null, body);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
