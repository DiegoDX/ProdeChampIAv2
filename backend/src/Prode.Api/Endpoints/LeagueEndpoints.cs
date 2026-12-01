using System.Globalization;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Prode.Application.Leagues;
using Prode.Application.Rankings;

namespace Prode.Api.Endpoints;

// Endpoints de ligas. Solo traducen los resultados de LeagueService a respuestas HTTP.
public static class LeagueEndpoints
{
    public static IEndpointRouteBuilder MapLeagueEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/leagues")
            .RequireAuthorization()
            .WithTags("Leagues");

        group.MapPost("/", async (CreateLeagueRequest request, ClaimsPrincipal principal, LeagueService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.CreateAsync(userId, request, ct);
                return result.Succeeded
                    ? Results.Created($"/leagues/{result.Value!.Id}", result.Value)
                    : ToErrorResult(result);
            })
            .WithName("CreateLeague")
            .Produces<LeagueDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/join", async (JoinLeagueRequest request, ClaimsPrincipal principal, LeagueService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.JoinAsync(userId, request, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("JoinLeague")
            .Produces<LeagueDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/", async (ClaimsPrincipal principal, LeagueService service, CancellationToken ct) =>
                TryGetUserId(principal, out var userId)
                    ? Results.Ok(await service.ListMineAsync(userId, ct))
                    : Results.Unauthorized())
            .WithName("ListMyLeagues")
            .Produces<IReadOnlyList<LeagueDto>>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:int}", async (int id, ClaimsPrincipal principal, LeagueService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.GetDetailAsync(userId, id, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("GetLeague")
            .Produces<LeagueDetailDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:int}/ranking", async (int id, ClaimsPrincipal principal, RankingService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.GetAsync(userId, id, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("GetLeagueRanking")
            .Produces<IReadOnlyList<RankingEntryDto>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    // El id del usuario viaja en el claim "sub" del token.
    private static bool TryGetUserId(ClaimsPrincipal principal, out int userId) =>
        int.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), NumberStyles.None, CultureInfo.InvariantCulture, out userId);

    private static IResult ToErrorResult<T>(LeagueResult<T> result) => result.Error switch
    {
        LeagueError.Validation => Results.ValidationProblem(
            result.ValidationErrors.ToDictionary(e => e.Key, e => e.Value),
            title: result.Message),
        LeagueError.NotFound => Results.Problem(
            title: result.Message, statusCode: StatusCodes.Status404NotFound),
        LeagueError.Conflict => Results.Problem(
            title: result.Message, statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"Error de liga no contemplado: {result.Error}.")
    };
}
