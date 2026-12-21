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

// Prueba de punta a punta el resultado final del torneo (solo administrador): los goleadores escritos,
// la carga y corrección del campeón y los goleadores aceptados, y los puntos en el ranking (issue #12).
// La Api corre con un reloj falso para controlar el instante exacto del inicio del primer partido.
// Cada test usa su propia factory, así la base en memoria empieza vacía.
public sealed class FinalResultEndpointsTests : IDisposable
{
    private const string Password = "secreto123";

    private static readonly DateTimeOffset Kickoff = new(2026, 6, 15, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LaterKickoff = new(2026, 6, 15, 22, 0, 0, TimeSpan.Zero);

    // Los tokens duran 60 minutos: se emiten media hora antes del primer partido para que sigan vigentes
    // hasta un rato después del cierre.
    private static readonly DateTimeOffset Start = Kickoff.AddMinutes(-30);
    private static readonly DateTimeOffset AfterClose = Kickoff.AddMinutes(5);

    private static readonly string[] MessiOnly = ["Messi"];
    private static readonly string[] MessiAndLionel = ["Messi", "Lionel Messi"];

    private readonly FakeTimeProvider _time = new(Start);
    private readonly ProdeApiFactory _factory;
    private readonly HttpClient _client;

    public FinalResultEndpointsTests()
    {
        _factory = new ProdeApiFactory(_time);
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // Datos comunes. Liga "Los Pibes": Ana, Beto y Carla. Liga "La Oficina": Ana y Beto. Ambas juegan la Copa Ficticia.
    // Pronósticos especiales (se guardan directo en la base para no depender del endpoint de pronósticos):
    //   Los Pibes:  Ana ATL "Messi" · Beto BOR "messi" · Carla CES "Lionel Messi"
    //   La Oficina: Ana CES "MESSI" · Beto ATL "Haaland"
    // La Otra Copa tiene su propia liga y un pronóstico especial que el resultado final de la Copa Ficticia no debe tocar.
    private sealed record Scenario(
        AuthResponse Admin,
        AuthResponse Ana,
        AuthResponse Beto,
        AuthResponse Carla,
        int TournamentId,
        int OtherTournamentId,
        LeagueDto League,
        LeagueDto OtherLeague,
        int FirstMatchId,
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
        return (await response.Content.ReadFromJsonAsync<ImportTournamentResponse>())!.Id;
    }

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

    private async Task<int> TeamIdAsync(string code)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        return (await db.Teams.AsNoTracking().SingleAsync(t => t.Code == code)).Id;
    }

    private async Task SeedSpecialAsync(int leagueId, int userId, int tournamentId, int championTeamId, string topScorerName)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        db.SpecialPredictions.Add(new SpecialPrediction
        {
            LeagueId = leagueId,
            UserId = userId,
            TournamentId = tournamentId,
            ChampionTeamId = championTeamId,
            TopScorerName = topScorerName
        });
        await db.SaveChangesAsync();
    }

    private async Task<Scenario> ArrangeAsync(bool seedSpecials = true)
    {
        var admin = await RegisterAsync(ProdeApiFactory.AdminEmail, "Admin");
        var tournamentId = await ImportTournamentAsync(
            admin.Token, "Copa Ficticia 2026", ["ATL", "BOR", "CES", "DUN"],
            ("CES", "DUN", LaterKickoff), ("ATL", "BOR", Kickoff));
        var otherTournamentId = await ImportTournamentAsync(admin.Token, "Otra Copa 2026", ["FAR", "GAL"], ("FAR", "GAL", Kickoff));
        var matches = (await (await SendAsync(HttpMethod.Get, $"/tournaments/{tournamentId}/matches", admin.Token))
            .Content.ReadFromJsonAsync<List<MatchDto>>())!;

        var ana = await RegisterAsync("ana@prode.test", "Ana");
        var beto = await RegisterAsync("beto@prode.test", "Beto");
        var carla = await RegisterAsync("carla@prode.test", "Carla");

        var league = await CreateLeagueAsync(ana.Token, "Los Pibes", tournamentId, beto, carla);
        var otherLeague = await CreateLeagueAsync(ana.Token, "La Oficina", tournamentId, beto);

        var s = new Scenario(
            admin, ana, beto, carla, tournamentId, otherTournamentId, league, otherLeague,
            matches.Single(m => m.KickoffUtc == Kickoff.UtcDateTime).Id,
            await TeamIdAsync("ATL"), await TeamIdAsync("BOR"), await TeamIdAsync("CES"), await TeamIdAsync("FAR"));

        if (seedSpecials)
        {
            await SeedSpecialAsync(league.Id, ana.User.Id, tournamentId, s.AtlId, "Messi");
            await SeedSpecialAsync(league.Id, beto.User.Id, tournamentId, s.BorId, "messi");
            await SeedSpecialAsync(league.Id, carla.User.Id, tournamentId, s.CesId, "Lionel Messi");
            await SeedSpecialAsync(otherLeague.Id, ana.User.Id, tournamentId, s.CesId, "MESSI");
            await SeedSpecialAsync(otherLeague.Id, beto.User.Id, tournamentId, s.AtlId, "Haaland");

            var foreignLeague = await CreateLeagueAsync(carla.Token, "Otra Liga", otherTournamentId);
            await SeedSpecialAsync(foreignLeague.Id, carla.User.Id, otherTournamentId, s.ForeignTeamId, "Messi");
        }

        return s;
    }

    private Task<HttpResponseMessage> GetFinalAsync(string? token, int tournamentId) =>
        SendAsync(HttpMethod.Get, $"/admin/tournaments/{tournamentId}/final-result", token);

    private Task<HttpResponseMessage> PutFinalAsync(string? token, int tournamentId, object body) =>
        SendAsync(HttpMethod.Put, $"/admin/tournaments/{tournamentId}/final-result", token, body);

    private async Task<FinalResultDto> PutFinalOkAsync(string token, int tournamentId, int championTeamId, params string[] topScorerNames)
    {
        var response = await PutFinalAsync(token, tournamentId, new { championTeamId, topScorerNames });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FinalResultDto>())!;
    }

    private async Task<FinalResultDto> GetFinalOkAsync(string token, int tournamentId)
    {
        var response = await GetFinalAsync(token, tournamentId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FinalResultDto>())!;
    }

    // Puntos guardados de cada pronóstico especial, por liga y usuario.
    private async Task<Dictionary<(int LeagueId, int UserId), int?>> StoredPointsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        var specials = await db.SpecialPredictions.AsNoTracking().ToListAsync();
        return specials.ToDictionary(p => (p.LeagueId, p.UserId), p => p.Points);
    }

    private async Task<Tournament> StoredTournamentAsync(int tournamentId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProdeDbContext>();
        return await db.Tournaments.AsNoTracking().SingleAsync(t => t.Id == tournamentId);
    }

    private async Task<List<RankingEntryDto>> GetRankingOkAsync(string token, int leagueId)
    {
        var response = await SendAsync(HttpMethod.Get, $"/leagues/{leagueId}/ranking", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<RankingEntryDto>>())!;
    }

    // --- GET /admin/tournaments/{id}/final-result: nombres escritos, solo después del cierre ---

    [Fact]
    public async Task Get_OneSecondBeforeFirstKickoff_Returns409WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff.AddSeconds(-1));

        var response = await GetFinalAsync(s.Admin.Token, s.TournamentId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(FinalResultMessages.PredictionsStillOpen, problem!.Title);
    }

    // El administrador también juega: antes del cierre no puede ver lo que escribieron los demás.
    [Fact]
    public async Task Get_AtExactFirstKickoff_Returns200WithDistinctNamesIgnoringCaseAndCounts()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(Kickoff);

        var result = await GetFinalOkAsync(s.Admin.Token, s.TournamentId);

        Assert.Null(result.ChampionTeamId);
        Assert.Empty(result.TopScorerNames);
        Assert.Equal(
            [
                new WrittenTopScorerDto("Messi", 3),
                new WrittenTopScorerDto("Haaland", 1),
                new WrittenTopScorerDto("Lionel Messi", 1)
            ],
            result.WrittenTopScorers);
    }

    [Fact]
    public async Task Get_AfterFinalResultIsSet_ReturnsChampionAndAcceptedNames()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);
        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi", "Lionel Messi");

        var result = await GetFinalOkAsync(s.Admin.Token, s.TournamentId);

        Assert.Equal(s.AtlId, result.ChampionTeamId);
        Assert.Equal(["Lionel Messi", "Messi"], result.TopScorerNames.Order());
        Assert.Equal(3, result.WrittenTopScorers.Count);
    }

    [Fact]
    public async Task Get_NoPredictionsWritten_ReturnsEmptyWrittenNames()
    {
        var s = await ArrangeAsync(seedSpecials: false);
        _time.SetUtcNow(AfterClose);

        var result = await GetFinalOkAsync(s.Admin.Token, s.TournamentId);

        Assert.Empty(result.WrittenTopScorers);
    }

    [Fact]
    public async Task Get_UnknownTournament_Returns404WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await GetFinalAsync(s.Admin.Token, 9999);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(FinalResultMessages.TournamentNotFound, problem!.Title);
    }

    [Fact]
    public async Task Get_NonAdmin_Returns403()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await GetFinalAsync(s.Ana.Token, s.TournamentId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutToken_Returns401()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await GetFinalAsync(token: null, s.TournamentId);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- PUT /admin/tournaments/{id}/final-result: cargar resultado final ---

    [Fact]
    public async Task Put_SeveralAcceptedNames_Returns200MarksFinishedAndScoresAllSpecialPredictions()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await PutFinalAsync(s.Admin.Token, s.TournamentId, new { championTeamId = s.AtlId, topScorerNames = MessiAndLionel });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<FinalResultDto>())!;
        Assert.Equal(s.AtlId, dto.ChampionTeamId);
        Assert.Equal(["Lionel Messi", "Messi"], dto.TopScorerNames.Order());

        var tournament = await StoredTournamentAsync(s.TournamentId);
        Assert.Equal((TournamentStatus.Finished, (int?)s.AtlId), (tournament.Status, tournament.ChampionTeamId));

        var points = await StoredPointsAsync();
        Assert.Equal(20, points[(s.League.Id, s.Ana.User.Id)]);        // campeón + "Messi"
        Assert.Equal(10, points[(s.League.Id, s.Beto.User.Id)]);       // "messi" (otra grafía)
        Assert.Equal(10, points[(s.League.Id, s.Carla.User.Id)]);      // "Lionel Messi" (otra variante aceptada)
        Assert.Equal(10, points[(s.OtherLeague.Id, s.Ana.User.Id)]);   // "MESSI"
        Assert.Equal(10, points[(s.OtherLeague.Id, s.Beto.User.Id)]);  // solo el campeón
    }

    [Fact]
    public async Task Put_DoesNotTouchOtherTournament()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi");

        Assert.Equal(TournamentStatus.Upcoming, (await StoredTournamentAsync(s.OtherTournamentId)).Status);
        var otherPoints = (await StoredPointsAsync()).Where(p => p.Key.UserId == s.Carla.User.Id && p.Key.LeagueId != s.League.Id);
        Assert.All(otherPoints, p => Assert.Null(p.Value));
    }

    [Fact]
    public async Task Put_EmptyAcceptedList_Returns200AndScoresOnlyChampion()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var dto = await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId);

        Assert.Empty(dto.TopScorerNames);
        var points = await StoredPointsAsync();
        Assert.Equal(10, points[(s.League.Id, s.Ana.User.Id)]);
        Assert.Equal(0, points[(s.League.Id, s.Beto.User.Id)]);
        Assert.Equal(0, points[(s.League.Id, s.Carla.User.Id)]);
        Assert.Equal(0, points[(s.OtherLeague.Id, s.Ana.User.Id)]);
        Assert.Equal(10, points[(s.OtherLeague.Id, s.Beto.User.Id)]);
        Assert.Equal(TournamentStatus.Finished, (await StoredTournamentAsync(s.TournamentId)).Status);
    }

    [Fact]
    public async Task Put_AcceptedNameWithDifferentCaseAndSpaces_StillScores()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "  MESSI ");

        var points = await StoredPointsAsync();
        Assert.Equal(20, points[(s.League.Id, s.Ana.User.Id)]);
        Assert.Equal(10, points[(s.League.Id, s.Beto.User.Id)]);
        Assert.Equal(10, points[(s.OtherLeague.Id, s.Ana.User.Id)]);
        Assert.Equal(0, points[(s.League.Id, s.Carla.User.Id)]);
    }

    // Se corrige el resultado final: unos puntos bajan, otros suben, y los nombres aceptados se reemplazan.
    [Fact]
    public async Task Put_Correction_LowersAndRaisesPointsAndReplacesAcceptedNames()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);
        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi", "Lionel Messi");

        var dto = await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.BorId, "Haaland");

        Assert.Equal(s.BorId, dto.ChampionTeamId);
        Assert.Equal(["Haaland"], dto.TopScorerNames);
        var points = await StoredPointsAsync();
        Assert.Equal(0, points[(s.League.Id, s.Ana.User.Id)]);         // bajó de 20 a 0
        Assert.Equal(10, points[(s.League.Id, s.Beto.User.Id)]);       // sigue en 10, ahora por el campeón
        Assert.Equal(0, points[(s.League.Id, s.Carla.User.Id)]);       // bajó de 10 a 0
        Assert.Equal(0, points[(s.OtherLeague.Id, s.Ana.User.Id)]);    // bajó de 10 a 0
        Assert.Equal(10, points[(s.OtherLeague.Id, s.Beto.User.Id)]);  // sigue en 10, ahora por el goleador
        var stored = await GetFinalOkAsync(s.Admin.Token, s.TournamentId);
        Assert.Equal(s.BorId, stored.ChampionTeamId);
        Assert.Equal(["Haaland"], stored.TopScorerNames);
    }

    [Fact]
    public async Task Put_CorrectionThatRaisesPoints_RecalculatesUpwards()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);
        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.CesId); // nadie acierta goleador
        Assert.Equal(0, (await StoredPointsAsync())[(s.League.Id, s.Ana.User.Id)]);

        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi");

        Assert.Equal(20, (await StoredPointsAsync())[(s.League.Id, s.Ana.User.Id)]); // subió de 0 a 20
    }

    [Fact]
    public async Task Put_SameRequestTwice_IsIdempotent()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);
        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi", "Lionel Messi");
        var firstPoints = await StoredPointsAsync();

        var dto = await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi", "Lionel Messi");

        Assert.Equal(firstPoints, await StoredPointsAsync());
        Assert.Equal(2, dto.TopScorerNames.Count);
        Assert.Equal(2, (await GetFinalOkAsync(s.Admin.Token, s.TournamentId)).TopScorerNames.Count);
    }

    // --- Validación ---

    [Fact]
    public async Task Put_ChampionFromOtherTournament_Returns400WithSpanishMessageAndSavesNothing()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await PutFinalAsync(s.Admin.Token, s.TournamentId, new { championTeamId = s.ForeignTeamId, topScorerNames = MessiOnly });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([FinalResultMessages.ChampionNotInTournament], problem.Errors["championTeamId"]);
        Assert.NotEqual(TournamentStatus.Finished, (await StoredTournamentAsync(s.TournamentId)).Status);
        Assert.All(await StoredPointsAsync(), p => Assert.Null(p.Value));
    }

    [Fact]
    public async Task Put_MissingChampion_Returns400WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await PutFinalAsync(s.Admin.Token, s.TournamentId, new { topScorerNames = MessiOnly });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([FinalResultMessages.ChampionRequired], problem.Errors["championTeamId"]);
    }

    [Fact]
    public async Task Put_MissingNamesList_Returns400WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await PutFinalAsync(s.Admin.Token, s.TournamentId, new { championTeamId = s.AtlId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([FinalResultMessages.TopScorerNamesRequired], problem.Errors["topScorerNames"]);
    }

    [Fact]
    public async Task Put_UnknownTournament_Returns404WithSpanishMessage()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await PutFinalAsync(s.Admin.Token, 9999, new { championTeamId = s.AtlId, topScorerNames = MessiOnly });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(FinalResultMessages.TournamentNotFound, problem!.Title);
    }

    // --- Autorización ---

    [Fact]
    public async Task Put_NonAdmin_Returns403AndSavesNothing()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await PutFinalAsync(s.Ana.Token, s.TournamentId, new { championTeamId = s.AtlId, topScorerNames = MessiOnly });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.NotEqual(TournamentStatus.Finished, (await StoredTournamentAsync(s.TournamentId)).Status);
        Assert.All(await StoredPointsAsync(), p => Assert.Null(p.Value));
    }

    [Fact]
    public async Task Put_WithoutToken_Returns401()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);

        var response = await PutFinalAsync(token: null, s.TournamentId, new { championTeamId = s.AtlId, topScorerNames = MessiOnly });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- Ranking ---

    // Ana suma 5 por un resultado exacto; al cargar el resultado final se le suman 20 (campeón y goleador).
    // Beto y Carla suman 10 cada uno y comparten la posición 2.
    [Fact]
    public async Task Put_AddsSpecialPointsToRanking()
    {
        var s = await ArrangeAsync();
        var predicted = await SendAsync(HttpMethod.Put, $"/leagues/{s.League.Id}/matches/{s.FirstMatchId}/prediction", s.Ana.Token, new { homeGoals = 2, awayGoals = 1 });
        Assert.Equal(HttpStatusCode.OK, predicted.StatusCode);
        _time.SetUtcNow(AfterClose);
        var matchResult = await SendAsync(HttpMethod.Put, $"/admin/matches/{s.FirstMatchId}/result", s.Admin.Token, new { homeGoals = 2, awayGoals = 1 });
        Assert.Equal(HttpStatusCode.OK, matchResult.StatusCode);
        var before = await GetRankingOkAsync(s.Ana.Token, s.League.Id);
        Assert.Equal(5, before.Single(e => e.UserId == s.Ana.User.Id).TotalPoints);
        Assert.All(before.Where(e => e.UserId != s.Ana.User.Id), e => Assert.Equal(0, e.TotalPoints));

        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi", "Lionel Messi");

        var ranking = await GetRankingOkAsync(s.Beto.Token, s.League.Id);
        Assert.Equal(
            [
                new RankingEntryDto(1, s.Ana.User.Id, "Ana", 25, 1, 0),
                new RankingEntryDto(2, s.Beto.User.Id, "Beto", 10, 0, 0),
                new RankingEntryDto(2, s.Carla.User.Id, "Carla", 10, 0, 0)
            ],
            ranking.OrderBy(e => e.Position).ThenBy(e => e.UserId));
    }

    // Corregir el resultado final cambia el ranking: los puntos bajan y suben.
    [Fact]
    public async Task Put_Correction_UpdatesRanking()
    {
        var s = await ArrangeAsync();
        _time.SetUtcNow(AfterClose);
        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi");
        Assert.Equal(20, (await GetRankingOkAsync(s.Ana.Token, s.League.Id)).Single(e => e.UserId == s.Ana.User.Id).TotalPoints);

        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.BorId, "Lionel Messi");

        var ranking = await GetRankingOkAsync(s.Ana.Token, s.League.Id);
        Assert.Equal(0, ranking.Single(e => e.UserId == s.Ana.User.Id).TotalPoints);   // bajó de 20 a 0
        Assert.Equal(10, ranking.Single(e => e.UserId == s.Beto.User.Id).TotalPoints); // campeón BOR
        Assert.Equal(10, ranking.Single(e => e.UserId == s.Carla.User.Id).TotalPoints); // "Lionel Messi"
    }

    // De punta a punta: los miembros eligen con el endpoint de pronóstico, el administrador ve lo que
    // escribieron, carga el resultado final y el ranking lo refleja.
    [Fact]
    public async Task EndToEnd_MembersPickThenAdminLoadsFinalResult_RankingReflectsPoints()
    {
        var s = await ArrangeAsync(seedSpecials: false);
        (string Token, int Team, string Name)[] picks = [(s.Ana.Token, s.AtlId, "Messi"), (s.Beto.Token, s.BorId, " messi "), (s.Carla.Token, s.AtlId, "Haaland")];
        foreach (var (token, team, name) in picks)
        {
            var put = await SendAsync(HttpMethod.Put, $"/leagues/{s.League.Id}/special-prediction", token, new { championTeamId = team, topScorerName = name });
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }
        _time.SetUtcNow(AfterClose);

        var written = await GetFinalOkAsync(s.Admin.Token, s.TournamentId);
        Assert.Equal([new WrittenTopScorerDto("Messi", 2), new WrittenTopScorerDto("Haaland", 1)], written.WrittenTopScorers);
        await PutFinalOkAsync(s.Admin.Token, s.TournamentId, s.AtlId, "Messi");

        var ranking = await GetRankingOkAsync(s.Ana.Token, s.League.Id);
        Assert.Equal(20, ranking.Single(e => e.UserId == s.Ana.User.Id).TotalPoints);
        Assert.Equal(10, ranking.Single(e => e.UserId == s.Beto.User.Id).TotalPoints);
        Assert.Equal(10, ranking.Single(e => e.UserId == s.Carla.User.Id).TotalPoints);
    }
}
