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
using Prode.Application.SpecialPredictions;
using Prode.Domain.Entities;
using Prode.Infrastructure.Persistence;

namespace Prode.IntegrationTests;

// Prueba de punta a punta el pronóstico de campeón y goleador (issue #12): HTTP, autenticación y base de datos.
// La Api corre con un reloj falso para controlar el instante exacto del inicio del primer partido del torneo.
// Cada test usa su propia factory, así la base en memoria empieza vacía.
public sealed class SpecialPredictionEndpointsTests : IDisposable
{
    private const string Password = "secreto123";

    private static readonly DateTimeOffset Kickoff = new(2026, 6, 15, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LaterKickoff = new(2026, 6, 15, 22, 0, 0, TimeSpan.Zero);

    // Los tokens duran 60 minutos: se emiten media hora antes del primer partido para que sigan vigentes
    // en el inicio y un rato después.
    private static readonly DateTimeOffset Start = Kickoff.AddMinutes(-30);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly ProdeApiFactory _factory;
    private readonly HttpClient _client;

    public SpecialPredictionEndpointsTests()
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
    // La liga juega la Copa Ficticia; su primer partido (ATL-BOR) se carga DESPUÉS del segundo (CES-DUN),
    // así que el primero de la lista no es el primer partido. La Otra Copa tiene un partido todavía más temprano.
    private sealed record Scenario(
        AuthResponse Admin,
        AuthResponse Ana,
        AuthResponse Beto,
        AuthResponse Carla,
        LeagueDto League,
        int AtlId,
        int BorId,
        int CesId,
        int ForeignTeamId);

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

    private static string Iso(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private async Task<int> ImportTournamentAsync(string adminToken, string name, string[] teamCodes, params (string Home, string Away, DateTimeOffset Kickoff)[] matches)
    {
        var body = new
        {
            name,
            teams = teamCodes.Select(code => new { name = $"Equipo {code}", code }).ToArray(),
            matches = matches.Select(m => new { homeCode = m.Home, awayCode = m.Away, kickoffUtc = Iso(m.Kickoff), stage = "Group" }).ToArray()
        };
        var response = await SendAsync(HttpMethod.Post, "/admin/tournaments/import", adminToken, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Prode.Application.Tournaments.ImportTournamentResponse>())!.Id;
    }

    private async Task<int> TeamIdAsync(string code)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        return (await db.Teams.AsNoTracking().SingleAsync(t => t.Code == code)).Id;
    }

    private async Task<Scenario> ArrangeAsync()
    {
        var admin = await RegisterAsync(ProdeApiFactory.AdminEmail, "Admin");
        var tournamentId = await ImportTournamentAsync(
            admin.Token, "Copa Ficticia 2026", ["ATL", "BOR", "CES", "DUN"],
            ("CES", "DUN", LaterKickoff), ("ATL", "BOR", Kickoff));
        await ImportTournamentAsync(admin.Token, "Otra Copa 2026", ["FAR", "GAL"], ("FAR", "GAL", Kickoff.AddMinutes(-10)));

        var ana = await RegisterAsync("ana@prode.test", "Ana");
        var beto = await RegisterAsync("beto@prode.test", "Beto");
        var carla = await RegisterAsync("carla@prode.test", "Carla");

        var created = await SendAsync(HttpMethod.Post, "/leagues", ana.Token, new { name = "Los Pibes", tournamentId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var league = (await created.Content.ReadFromJsonAsync<LeagueDto>())!;
        var joined = await SendAsync(HttpMethod.Post, "/leagues/join", beto.Token, new { inviteCode = league.InviteCode });
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);

        return new Scenario(
            admin, ana, beto, carla, league,
            await TeamIdAsync("ATL"), await TeamIdAsync("BOR"), await TeamIdAsync("CES"), await TeamIdAsync("FAR"));
    }

    private Task<HttpResponseMessage> PutSpecialAsync(string? token, int leagueId, object body) =>
        SendAsync(HttpMethod.Put, $"/leagues/{leagueId}/special-prediction", token, body);

    private async Task<SpecialPredictionDto> PutSpecialOkAsync(string token, int leagueId, int championTeamId, string topScorerName)
    {
        var response = await PutSpecialAsync(token, leagueId, new { championTeamId, topScorerName });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SpecialPredictionDto>())!;
    }

    private Task<HttpResponseMessage> GetMineAsync(string? token, int leagueId) =>
        SendAsync(HttpMethod.Get, $"/leagues/{leagueId}/special-prediction/me", token);

    private Task<HttpResponseMessage> GetAllAsync(string? token, int leagueId) =>
        SendAsync(HttpMethod.Get, $"/leagues/{leagueId}/special-predictions", token);

    private async Task<List<SpecialPrediction>> StoredSpecialsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        return await db.SpecialPredictions.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
    }

    // --- PUT /leagues/{leagueId}/special-prediction: cierre al comenzar el primer partido ---

    [Fact]
    public async Task Put_OneSecondBeforeFirstKickoff_Returns200AndSavesPrediction()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddSeconds(-1)); // el partido más temprano de la Otra Copa ya empezó y no afecta

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.AtlId, topScorerName = "Messi" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<SpecialPredictionDto>())!;
        Assert.Equal((s.League.Id, s.AtlId, "Messi", (int?)null), (dto.LeagueId, dto.ChampionTeamId, dto.TopScorerName, dto.Points));
        var stored = Assert.Single(await StoredSpecialsAsync());
        Assert.Equal((s.League.Id, s.Ana.User.Id, s.AtlId, "Messi"), (stored.LeagueId, stored.UserId, stored.ChampionTeamId, stored.TopScorerName));
        Assert.Null(stored.Points);
    }

    [Fact]
    public async Task Put_AtExactFirstKickoff_Returns409WithSpanishMessageAndSavesNothing()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff);

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.AtlId, topScorerName = "Messi" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(SpecialPredictionMessages.Closed, problem!.Title);
        Assert.Empty(await StoredSpecialsAsync());
    }

    // El segundo partido todavía no empezó, pero el campeón y el goleador ya cerraron con el primero.
    [Fact]
    public async Task Put_AfterFirstKickoffWhileLaterMatchIsStillOpen_Returns409AndSavesNothing()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddMinutes(10));

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.AtlId, topScorerName = "Messi" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(SpecialPredictionMessages.Closed, problem!.Title);
        Assert.Empty(await StoredSpecialsAsync());
    }

    [Fact]
    public async Task Put_EditBeforeClose_ReplacesChampionAndScorerInASingleRow()
    {
        var s = await ArrangeAsync();
        var first = await PutSpecialOkAsync(s.Ana.Token, s.League.Id, s.AtlId, "Messi");
        _time.SetUtcNow(Kickoff.AddSeconds(-1));

        var second = await PutSpecialOkAsync(s.Ana.Token, s.League.Id, s.BorId, "Haaland");

        Assert.Equal(first.Id, second.Id);
        var stored = Assert.Single(await StoredSpecialsAsync());
        Assert.Equal((s.BorId, "Haaland"), (stored.ChampionTeamId, stored.TopScorerName));
    }

    [Fact]
    public async Task Put_EditAtExactFirstKickoff_Returns409AndKeepsOriginalPrediction()
    {
        var s = await ArrangeAsync();
        await PutSpecialOkAsync(s.Ana.Token, s.League.Id, s.AtlId, "Messi");
        _time.SetUtcNow(Kickoff);

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.BorId, topScorerName = "Haaland" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var stored = Assert.Single(await StoredSpecialsAsync());
        Assert.Equal((s.AtlId, "Messi"), (stored.ChampionTeamId, stored.TopScorerName));
    }

    // --- Validación ---

    [Fact]
    public async Task Put_ChampionFromOtherTournament_Returns400WithSpanishMessageAndSavesNothing()
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.ForeignTeamId, topScorerName = "Messi" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([SpecialPredictionMessages.ChampionNotInTournament], problem.Errors["championTeamId"]);
        Assert.Empty(await StoredSpecialsAsync());
    }

    [Fact]
    public async Task Put_MissingChampion_Returns400WithSpanishMessage()
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { topScorerName = "Messi" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([SpecialPredictionMessages.ChampionRequired], problem.Errors["championTeamId"]);
        Assert.Empty(await StoredSpecialsAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Put_EmptyOrBlankTopScorer_Returns400WithSpanishMessage(string topScorerName)
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.AtlId, topScorerName });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([SpecialPredictionMessages.TopScorerRequired], problem.Errors["topScorerName"]);
        Assert.Empty(await StoredSpecialsAsync());
    }

    [Fact]
    public async Task Put_MissingTopScorer_Returns400WithSpanishMessage()
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.AtlId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([SpecialPredictionMessages.TopScorerRequired], problem.Errors["topScorerName"]);
    }

    [Fact]
    public async Task Put_TopScorerOf100Characters_Returns200()
    {
        var s = await ArrangeAsync();
        var name = new string('a', 100);

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.AtlId, topScorerName = name });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(name, Assert.Single(await StoredSpecialsAsync()).TopScorerName);
    }

    [Fact]
    public async Task Put_TopScorerOf101Characters_Returns400WithSpanishMessageAndSavesNothing()
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.AtlId, topScorerName = new string('a', 101) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([SpecialPredictionMessages.TopScorerTooLong], problem.Errors["topScorerName"]);
        Assert.Empty(await StoredSpecialsAsync());
    }

    [Fact]
    public async Task Put_TopScorerWithSurroundingSpaces_StoresItTrimmed()
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(s.Ana.Token, s.League.Id, new { championTeamId = s.AtlId, topScorerName = "   Lionel Messi  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Lionel Messi", (await response.Content.ReadFromJsonAsync<SpecialPredictionDto>())!.TopScorerName);
        Assert.Equal("Lionel Messi", Assert.Single(await StoredSpecialsAsync()).TopScorerName);
    }

    // --- Pertenencia a la liga y autenticación ---

    [Fact]
    public async Task Put_NonMember_Returns404WithSpanishMessageAndSavesNothing()
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(s.Carla.Token, s.League.Id, new { championTeamId = s.AtlId, topScorerName = "Messi" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.LeagueNotFound, problem!.Title);
        Assert.Empty(await StoredSpecialsAsync());
    }

    [Fact]
    public async Task Put_UnknownLeague_Returns404WithSpanishMessage()
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(s.Ana.Token, 9999, new { championTeamId = s.AtlId, topScorerName = "Messi" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.LeagueNotFound, problem!.Title);
    }

    [Fact]
    public async Task Put_WithoutToken_Returns401()
    {
        var s = await ArrangeAsync();

        var response = await PutSpecialAsync(token: null, s.League.Id, new { championTeamId = s.AtlId, topScorerName = "Messi" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(await StoredSpecialsAsync());
    }

    // --- GET /leagues/{leagueId}/special-prediction/me ---

    [Fact]
    public async Task GetMine_AfterSaving_ReturnsOwnPrediction()
    {
        var s = await ArrangeAsync();
        var saved = await PutSpecialOkAsync(s.Ana.Token, s.League.Id, s.AtlId, "Messi");
        await PutSpecialOkAsync(s.Beto.Token, s.League.Id, s.BorId, "Haaland");

        var response = await GetMineAsync(s.Ana.Token, s.League.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(saved, await response.Content.ReadFromJsonAsync<SpecialPredictionDto>());
    }

    // Después del cierre el propio pronóstico se sigue pudiendo ver (la pantalla lo muestra en solo lectura).
    [Fact]
    public async Task GetMine_AfterClose_StillReturnsOwnPrediction()
    {
        var s = await ArrangeAsync();
        var saved = await PutSpecialOkAsync(s.Ana.Token, s.League.Id, s.AtlId, "Messi");
        _time.SetUtcNow(Kickoff.AddMinutes(10));

        var response = await GetMineAsync(s.Ana.Token, s.League.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(saved, await response.Content.ReadFromJsonAsync<SpecialPredictionDto>());
    }

    [Fact]
    public async Task GetMine_NothingChosenYet_Returns404WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        await PutSpecialOkAsync(s.Beto.Token, s.League.Id, s.BorId, "Haaland");

        var response = await GetMineAsync(s.Ana.Token, s.League.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(SpecialPredictionMessages.NotChosenYet, problem!.Title);
    }

    [Fact]
    public async Task GetMine_NonMember_Returns404WithLeagueNotFoundMessage()
    {
        var s = await ArrangeAsync();

        var response = await GetMineAsync(s.Carla.Token, s.League.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.LeagueNotFound, problem!.Title);
    }

    [Fact]
    public async Task GetMine_WithoutToken_Returns401()
    {
        var s = await ArrangeAsync();

        var response = await GetMineAsync(token: null, s.League.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- GET /leagues/{leagueId}/special-predictions: los de los demás, solo después del cierre ---
    // El issue no define esta ruta: sigue la convención de los pronósticos de partidos
    // (GET /leagues/{leagueId}/matches/{matchId}/predictions) con el recurso en plural.

    [Fact]
    public async Task GetAll_OneSecondBeforeFirstKickoff_Returns403WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        await PutSpecialOkAsync(s.Ana.Token, s.League.Id, s.AtlId, "Messi");
        await PutSpecialOkAsync(s.Beto.Token, s.League.Id, s.BorId, "Haaland");
        _time.SetUtcNow(Kickoff.AddSeconds(-1));

        var response = await GetAllAsync(s.Ana.Token, s.League.Id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(SpecialPredictionMessages.Hidden, problem!.Title);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10 * 60)]
    public async Task GetAll_AtOrAfterFirstKickoff_ReturnsAllMembersPredictions(int secondsAfterKickoff)
    {
        var s = await ArrangeAsync();
        var anas = await PutSpecialOkAsync(s.Ana.Token, s.League.Id, s.AtlId, "Messi");
        var betos = await PutSpecialOkAsync(s.Beto.Token, s.League.Id, s.BorId, "Haaland");
        _time.SetUtcNow(Kickoff.AddSeconds(secondsAfterKickoff));

        var response = await GetAllAsync(s.Beto.Token, s.League.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = (await response.Content.ReadFromJsonAsync<List<MemberSpecialPredictionDto>>())!;
        Assert.Equal(
            [(s.Ana.User.Id, "Ana", s.AtlId, "Messi"), (s.Beto.User.Id, "Beto", s.BorId, "Haaland")],
            list.Select(p => (p.UserId, p.DisplayName, p.ChampionTeam.Id, p.TopScorerName)));
        Assert.All(list, p => Assert.Null(p.Points));
        Assert.NotEqual(anas.Id, betos.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetAll_NonMember_Returns404BeforeAndAfterClose(bool afterClose)
    {
        var s = await ArrangeAsync();
        await PutSpecialOkAsync(s.Ana.Token, s.League.Id, s.AtlId, "Messi");
        _time.SetUtcNow(afterClose ? Kickoff : Kickoff.AddSeconds(-1));

        var response = await GetAllAsync(s.Carla.Token, s.League.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.LeagueNotFound, problem!.Title);
    }

    [Fact]
    public async Task GetAll_WithoutToken_Returns401()
    {
        var s = await ArrangeAsync();

        var response = await GetAllAsync(token: null, s.League.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
