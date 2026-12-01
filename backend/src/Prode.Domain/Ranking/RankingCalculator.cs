using Prode.Domain.Scoring;

namespace Prode.Domain.Ranking;

// Calcula el orden y las posiciones del ranking de una liga. Lógica pura: sin base de datos ni HTTP.
public static class RankingCalculator
{
    // Orden: más puntos; si empatan, más resultados exactos; luego más aciertos de ganador.
    // Si persiste el empate, comparten posición y la siguiente se salta (1, 1, 3).
    // Dentro de una posición compartida se ordena por nombre solo para que la salida sea estable.
    public static IReadOnlyList<RankingEntry> Calculate(IEnumerable<RankingMember> members)
    {
        ArgumentNullException.ThrowIfNull(members);

        var sorted = members
            .Select(Summarize)
            .OrderByDescending(s => s.TotalPoints)
            .ThenByDescending(s => s.ExactHits)
            .ThenByDescending(s => s.OutcomeHits)
            .ThenBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.UserId)
            .ToList();

        var ranking = new List<RankingEntry>(sorted.Count);
        for (var i = 0; i < sorted.Count; i++)
        {
            var current = sorted[i];
            var position = i > 0 && IsTied(sorted[i - 1], current) ? ranking[i - 1].Position : i + 1;
            ranking.Add(current with { Position = position });
        }

        return ranking;
    }

    // Los pronósticos sin puntos todavía (null) suman 0. Los puntos especiales suman al total
    // pero no cuentan como aciertos de partido.
    private static RankingEntry Summarize(RankingMember member)
    {
        var matchPoints = member.MatchPoints.Select(p => p ?? 0).ToList();
        var total = matchPoints.Sum() + member.SpecialPoints.Sum(p => p ?? 0);
        var exactHits = matchPoints.Count(p => p == ScoringRules.ExactScore);
        var outcomeHits = matchPoints.Count(p => p == ScoringRules.CorrectOutcome);

        return new RankingEntry(0, member.UserId, member.DisplayName, total, exactHits, outcomeHits);
    }

    private static bool IsTied(RankingEntry a, RankingEntry b) =>
        a.TotalPoints == b.TotalPoints && a.ExactHits == b.ExactHits && a.OutcomeHits == b.OutcomeHits;
}
