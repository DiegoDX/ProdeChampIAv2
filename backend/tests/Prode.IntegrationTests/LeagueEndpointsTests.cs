using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Prode.Application.Auth;
using Prode.Application.Leagues;
using Prode.Application.Tournaments;
using Prode.Domain.Enums;
using Prode.Infrastructure.Persistence;

namespace Prode.IntegrationTests;

// Prueba los endpoints /leagues de punta a punta (HTTP, autenticación y base de datos).
// Cada test usa su propia factory, así la base en memoria empieza vacía.
public sealed class LeagueEndpointsTests : IDisposable
{
    private const string Password = "secreto123";
    private const string AllowedCodeCharacters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private static readonly string SampleFile = Path.Combine(AppContext.BaseDirectory, "samples", "sample-tournament.json");

    private readonly ProdeApiFactory _factory = new();
    private readonly HttpClient _client;

    public LeagueEndpointsTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<AuthResponse> RegisterAsync(string email, string displayName = "Usuario")
    {
        var response = await _client.PostAsJsonAsync("/auth/register", new { email, displayName, password = Password });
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

    private async Task<int> ImportTournamentAsync(TournamentStatus status = TournamentStatus.Upcoming)
    {
        var admin = await RegisterAsync(ProdeApiFactory.AdminEmail);
        var response = await SendAsync(HttpMethod.Post, "/admin/tournaments/import", admin.Token,
            JsonDocument.Parse(await File.ReadAllTextAsync(SampleFile)).RootElement);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var tournamentId = (await response.Content.ReadFromJsonAsync<ImportTournamentResponse>())!.Id;

        if (status != TournamentStatus.Upcoming)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
            var tournament = await db.Tournaments.SingleAsync(t => t.Id == tournamentId);
            tournament.Status = status;
            await db.SaveChangesAsync();
        }

        return tournamentId;
    }

    private Task<HttpResponseMessage> CreateLeagueAsync(string? token, string name, int tournamentId) =>
        SendAsync(HttpMethod.Post, "/leagues", token, new { name, tournamentId });

    private Task<HttpResponseMessage> JoinAsync(string? token, string inviteCode) =>
        SendAsync(HttpMethod.Post, "/leagues/join", token, new { inviteCode });

    private async Task<LeagueDto> CreateLeagueOkAsync(string token, int tournamentId, string name = "Los Pibes")
    {
        var response = await CreateLeagueAsync(token, name, tournamentId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LeagueDto>())!;
    }

    private async Task<int> CountLeaguesAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ProdeDbContext>().Leagues.CountAsync();
    }

    // --- POST /leagues ---

    [Fact]
    public async Task Create_ValidRequest_Returns201WithInviteCodeAndCreatorAsOwnerAndMember()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test", "Ana");

        var response = await CreateLeagueAsync(ana.Token, "Los Pibes", tournamentId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var league = (await response.Content.ReadFromJsonAsync<LeagueDto>())!;
        Assert.Equal("Los Pibes", league.Name);
        Assert.Equal(tournamentId, league.TournamentId);
        Assert.Equal(ana.User.Id, league.OwnerUserId);
        Assert.Equal(1, league.MembersCount);
        Assert.Equal(8, league.InviteCode.Length);
        Assert.All(league.InviteCode, c => Assert.Contains(c, AllowedCodeCharacters));

        var detail = (await (await SendAsync(HttpMethod.Get, $"/leagues/{league.Id}", ana.Token)).Content.ReadFromJsonAsync<LeagueDetailDto>())!;
        var member = Assert.Single(detail.Members);
        Assert.Equal((ana.User.Id, "Ana"), (member.UserId, member.DisplayName));
    }

    [Fact]
    public async Task Create_TwoLeagues_HaveDifferentInviteCodes()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");

        var first = await CreateLeagueOkAsync(ana.Token, tournamentId, "Liga Uno");
        var second = await CreateLeagueOkAsync(ana.Token, tournamentId, "Liga Dos");

        Assert.NotEqual(first.InviteCode, second.InviteCode);
    }

    [Fact]
    public async Task Create_FinishedTournament_Returns400WithSpanishMessageAndSavesNothing()
    {
        var tournamentId = await ImportTournamentAsync(TournamentStatus.Finished);
        var ana = await RegisterAsync("ana@prode.test");

        var response = await CreateLeagueAsync(ana.Token, "Los Pibes", tournamentId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([LeagueMessages.TournamentFinished], problem.Errors["tournamentId"]);
        Assert.Equal(0, await CountLeaguesAsync());
    }

    [Fact]
    public async Task Create_UnknownTournament_Returns404WithSpanishMessage()
    {
        var ana = await RegisterAsync("ana@prode.test");

        var response = await CreateLeagueAsync(ana.Token, "Los Pibes", 999);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.TournamentNotFound, problem!.Title);
        Assert.Equal(0, await CountLeaguesAsync());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(51)]
    public async Task Create_NameOutsideLengthLimit_Returns400WithSpanishMessage(int length)
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");

        var response = await CreateLeagueAsync(ana.Token, new string('L', length), tournamentId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([LeagueMessages.NameLength], problem.Errors["name"]);
        Assert.Equal(0, await CountLeaguesAsync());
    }

    [Theory]
    [InlineData(3)]
    [InlineData(50)]
    public async Task Create_NameAtLengthLimit_Returns201(int length)
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");

        var response = await CreateLeagueAsync(ana.Token, new string('L', length), tournamentId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // --- POST /leagues/join ---

    [Fact]
    public async Task Join_ValidCode_Returns200AndUserBecomesMember()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test", "Ana");
        var beto = await RegisterAsync("beto@prode.test", "Beto");
        var league = await CreateLeagueOkAsync(ana.Token, tournamentId);

        var response = await JoinAsync(beto.Token, league.InviteCode);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var joined = (await response.Content.ReadFromJsonAsync<LeagueDto>())!;
        Assert.Equal(league.Id, joined.Id);
        Assert.Equal(2, joined.MembersCount);

        var detail = (await (await SendAsync(HttpMethod.Get, $"/leagues/{league.Id}", beto.Token)).Content.ReadFromJsonAsync<LeagueDetailDto>())!;
        Assert.Equal([ana.User.Id, beto.User.Id], detail.Members.Select(m => m.UserId).Order());
    }

    [Fact]
    public async Task Join_LowercaseCode_Returns200()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");
        var beto = await RegisterAsync("beto@prode.test");
        var league = await CreateLeagueOkAsync(ana.Token, tournamentId);

        var response = await JoinAsync(beto.Token, league.InviteCode.ToLowerInvariant());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Join_UnknownCode_Returns404WithSpanishMessage()
    {
        var beto = await RegisterAsync("beto@prode.test");

        var response = await JoinAsync(beto.Token, "ZZZZ9999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.InviteCodeNotFound, problem!.Title);
    }

    [Fact]
    public async Task Join_Twice_Returns409WithSpanishMessage()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");
        var beto = await RegisterAsync("beto@prode.test");
        var league = await CreateLeagueOkAsync(ana.Token, tournamentId);
        Assert.Equal(HttpStatusCode.OK, (await JoinAsync(beto.Token, league.InviteCode)).StatusCode);

        var response = await JoinAsync(beto.Token, league.InviteCode);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.AlreadyMember, problem!.Title);
    }

    [Fact]
    public async Task Join_OwnerJoinsOwnLeague_Returns409()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");
        var league = await CreateLeagueOkAsync(ana.Token, tournamentId);

        var response = await JoinAsync(ana.Token, league.InviteCode);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // --- GET /leagues ---

    [Fact]
    public async Task List_ReturnsOnlyLeaguesWhereUserIsMember()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");
        var beto = await RegisterAsync("beto@prode.test");
        var anaLeague = await CreateLeagueOkAsync(ana.Token, tournamentId, "Liga de Ana");
        var betoLeague = await CreateLeagueOkAsync(beto.Token, tournamentId, "Liga de Beto");
        await CreateLeagueOkAsync(beto.Token, tournamentId, "Otra de Beto");
        Assert.Equal(HttpStatusCode.OK, (await JoinAsync(ana.Token, betoLeague.InviteCode)).StatusCode);

        var response = await SendAsync(HttpMethod.Get, "/leagues", ana.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var leagues = (await response.Content.ReadFromJsonAsync<List<LeagueDto>>())!;
        Assert.Equal([anaLeague.Id, betoLeague.Id], leagues.Select(l => l.Id).Order());
    }

    [Fact]
    public async Task List_UserWithoutLeagues_ReturnsEmptyList()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");
        var beto = await RegisterAsync("beto@prode.test");
        await CreateLeagueOkAsync(ana.Token, tournamentId);

        var leagues = await (await SendAsync(HttpMethod.Get, "/leagues", beto.Token)).Content.ReadFromJsonAsync<List<LeagueDto>>();

        Assert.Empty(leagues!);
    }

    // --- GET /leagues/{id} ---

    // Un no miembro recibe lo mismo que si la liga no existiera, para no revelar que existe.
    [Fact]
    public async Task GetById_NonMember_Returns404SameAsUnknownLeague()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");
        var beto = await RegisterAsync("beto@prode.test");
        var league = await CreateLeagueOkAsync(ana.Token, tournamentId);

        var nonMember = await SendAsync(HttpMethod.Get, $"/leagues/{league.Id}", beto.Token);
        var unknown = await SendAsync(HttpMethod.Get, "/leagues/999", beto.Token);

        Assert.Equal(HttpStatusCode.NotFound, nonMember.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        var nonMemberProblem = await nonMember.Content.ReadFromJsonAsync<ProblemDetails>();
        var unknownProblem = await unknown.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(LeagueMessages.LeagueNotFound, nonMemberProblem!.Title);
        Assert.Equal(unknownProblem!.Title, nonMemberProblem.Title);
    }

    // El detalle no debe filtrar el código de invitación ni otros datos a quien no es miembro.
    [Fact]
    public async Task GetById_NonMember_DoesNotExposeInviteCode()
    {
        var tournamentId = await ImportTournamentAsync();
        var ana = await RegisterAsync("ana@prode.test");
        var beto = await RegisterAsync("beto@prode.test");
        var league = await CreateLeagueOkAsync(ana.Token, tournamentId);

        var body = await (await SendAsync(HttpMethod.Get, $"/leagues/{league.Id}", beto.Token)).Content.ReadAsStringAsync();

        Assert.DoesNotContain(league.InviteCode, body);
    }

    // --- Autenticación ---

    [Theory]
    [InlineData("GET", "/leagues")]
    [InlineData("GET", "/leagues/1")]
    [InlineData("POST", "/leagues")]
    [InlineData("POST", "/leagues/join")]
    public async Task Endpoints_WithoutToken_Return401(string method, string url)
    {
        var body = method == "POST" ? new { name = "Los Pibes", tournamentId = 1, inviteCode = "ABCD2345" } : null;

        var response = await SendAsync(new HttpMethod(method), url, token: null, body);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
