using Prode.Application.Results;
using Prode.Application.Tournaments;

namespace Prode.Api.Endpoints;

// Endpoints de carga de resultados reales (solo administrador): partidos y resultado final del torneo.
// Solo traducen los resultados de MatchResultService y FinalResultService a respuestas HTTP.
public static class MatchResultEndpoints
{
    public static IEndpointRouteBuilder MapMatchResultEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut("/admin/matches/{matchId:int}/result", async (
                int matchId, SetMatchResultRequest request, MatchResultService service, CancellationToken ct) =>
            {
                var result = await service.SetResultAsync(matchId, request, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithTags("Admin")
            .WithName("SetMatchResult")
            .Produces<MatchDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        app.MapGet("/admin/tournaments/{tournamentId:int}/final-result", async (
                int tournamentId, FinalResultService service, CancellationToken ct) =>
            {
                var result = await service.GetAsync(tournamentId, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithTags("Admin")
            .WithName("GetFinalResult")
            .Produces<FinalResultDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        app.MapPut("/admin/tournaments/{tournamentId:int}/final-result", async (
                int tournamentId, SetFinalResultRequest request, FinalResultService service, CancellationToken ct) =>
            {
                var result = await service.SetAsync(tournamentId, request, ct);
                return result.Succeeded ? Results.Ok(result.Value) : ToErrorResult(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithTags("Admin")
            .WithName("SetFinalResult")
            .Produces<FinalResultDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        return app;
    }

    private static IResult ToErrorResult<T>(MatchResultOutcome<T> result) => result.Error switch
    {
        MatchResultError.Validation => Results.ValidationProblem(
            result.ValidationErrors.ToDictionary(e => e.Key, e => e.Value),
            title: result.Message),
        MatchResultError.NotFound => Results.Problem(
            title: result.Message, statusCode: StatusCodes.Status404NotFound),
        MatchResultError.Conflict => Results.Problem(
            title: result.Message, statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"Error de resultado no contemplado: {result.Error}.")
    };
}
