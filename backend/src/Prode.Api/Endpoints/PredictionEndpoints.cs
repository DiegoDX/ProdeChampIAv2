using System.Globalization;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Prode.Application.Predictions;
using Prode.Application.SpecialPredictions;

namespace Prode.Api.Endpoints;

// Endpoints de pronósticos: partidos, y campeón y goleador. Solo traducen los resultados de PredictionService
// y SpecialPredictionService a respuestas HTTP.
public static class PredictionEndpoints
{
    public static IEndpointRouteBuilder MapPredictionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/leagues/{leagueId:int}")
            .RequireAuthorization()
            .WithTags("Predictions");

        group.MapPut("/matches/{matchId:int}/prediction", async (
                int leagueId, int matchId, UpsertPredictionRequest request, ClaimsPrincipal principal,
                PredictionService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.UpsertAsync(userId, leagueId, matchId, request, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("UpsertPrediction")
            .Produces<PredictionDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/predictions/me", async (int leagueId, ClaimsPrincipal principal, PredictionService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.ListMineAsync(userId, leagueId, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("ListMyPredictions")
            .Produces<IReadOnlyList<MyPredictionDto>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/matches/{matchId:int}/predictions", async (
                int leagueId, int matchId, ClaimsPrincipal principal, PredictionService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.ListByMatchAsync(userId, leagueId, matchId, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("ListMatchPredictions")
            .Produces<IReadOnlyList<MatchPredictionDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPut("/special-prediction", async (
                int leagueId, UpsertSpecialPredictionRequest request, ClaimsPrincipal principal,
                SpecialPredictionService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.UpsertAsync(userId, leagueId, request, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("UpsertSpecialPrediction")
            .Produces<SpecialPredictionDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/special-prediction/me", async (
                int leagueId, ClaimsPrincipal principal, SpecialPredictionService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.GetMineAsync(userId, leagueId, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("GetMySpecialPrediction")
            .Produces<SpecialPredictionDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/special-predictions", async (
                int leagueId, ClaimsPrincipal principal, SpecialPredictionService service, CancellationToken ct) =>
            {
                if (!TryGetUserId(principal, out var userId))
                    return Results.Unauthorized();

                var result = await service.ListByLeagueAsync(userId, leagueId, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .WithName("ListLeagueSpecialPredictions")
            .Produces<IReadOnlyList<MemberSpecialPredictionDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    // El id del usuario viaja en el claim "sub" del token.
    private static bool TryGetUserId(ClaimsPrincipal principal, out int userId) =>
        int.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), NumberStyles.None, CultureInfo.InvariantCulture, out userId);

    private static IResult ToErrorResult<T>(PredictionResult<T> result) => result.Error switch
    {
        PredictionError.Validation => Results.ValidationProblem(
            result.ValidationErrors.ToDictionary(e => e.Key, e => e.Value),
            title: result.Message),
        PredictionError.NotFound => Results.Problem(
            title: result.Message, statusCode: StatusCodes.Status404NotFound),
        PredictionError.Conflict => Results.Problem(
            title: result.Message, statusCode: StatusCodes.Status409Conflict),
        PredictionError.Forbidden => Results.Problem(
            title: result.Message, statusCode: StatusCodes.Status403Forbidden),
        _ => throw new InvalidOperationException($"Error de pronóstico no contemplado: {result.Error}.")
    };
}
