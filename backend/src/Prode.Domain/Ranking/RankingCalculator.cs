namespace Prode.Domain.Ranking;

// Calcula el orden y las posiciones del ranking de una liga. Lógica pura: sin base de datos ni HTTP.
public static class RankingCalculator
{
    // Pendiente de implementar (issue #9).
    public static IReadOnlyList<RankingEntry> Calculate(IEnumerable<RankingMember> members) =>
        throw new NotImplementedException();
}
