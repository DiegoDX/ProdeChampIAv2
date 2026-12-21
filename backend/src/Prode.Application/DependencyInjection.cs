using Microsoft.Extensions.DependencyInjection;
using Prode.Application.Auth;
using Prode.Application.Leagues;
using Prode.Application.Predictions;
using Prode.Application.Rankings;
using Prode.Application.Results;
using Prode.Application.SpecialPredictions;
using Prode.Application.Tournaments;

namespace Prode.Application;

public static class DependencyInjection
{
    // Registra los casos de uso de la capa de aplicación.
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<TournamentService>();
        services.AddScoped<LeagueService>();
        services.AddScoped<PredictionService>();
        services.AddScoped<SpecialPredictionService>();
        services.AddScoped<MatchResultService>();
        services.AddScoped<FinalResultService>();
        services.AddScoped<RankingService>();
        return services;
    }
}
