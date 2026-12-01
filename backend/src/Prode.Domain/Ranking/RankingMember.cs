namespace Prode.Domain.Ranking;

// Datos de un miembro de la liga que entran al cálculo del ranking.
// MatchPoints: puntos de cada pronóstico de partido (null si el partido todavía no tiene resultado).
// SpecialPoints: puntos de cada pronóstico de campeón y goleador (null si todavía no se calcularon).
public sealed record RankingMember(
    int UserId,
    string DisplayName,
    IReadOnlyList<int?> MatchPoints,
    IReadOnlyList<int?> SpecialPoints);
