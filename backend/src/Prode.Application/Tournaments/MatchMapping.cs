using Prode.Domain.Entities;

namespace Prode.Application.Tournaments;

// Conversión de partidos a su DTO, compartida por los casos de uso de torneos y de pronósticos.
internal static class MatchMapping
{
    public static MatchDto ToDto(Match match) => new(
        match.Id,
        ToDto(match.HomeTeam),
        ToDto(match.AwayTeam),
        match.KickoffUtc,
        match.Stage.ToString(),
        match.Status.ToString(),
        match.HomeGoals,
        match.AwayGoals);

    public static TeamDto ToDto(Team team) => new(team.Id, team.Name, team.Code);
}
