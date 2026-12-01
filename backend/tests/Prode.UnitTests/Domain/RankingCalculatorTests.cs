using Prode.Domain.Ranking;

namespace Prode.UnitTests.Domain;

// Prueba el orden, los desempates y las posiciones del ranking de una liga (lógica pura).
public class RankingCalculatorTests
{
    private static RankingMember WithSpecial(int userId, int?[] matchPoints, params int?[] specialPoints) =>
        new(userId, $"Usuario {userId}", matchPoints, specialPoints);

    private static RankingMember Member(int userId, params int?[] matchPoints) =>
        new(userId, $"Usuario {userId}", matchPoints, []);

    // Dentro de una posición compartida el issue no define el orden: se compara ordenando por usuario.
    private static List<(int Position, int UserId)> Positions(IEnumerable<RankingEntry> ranking) =>
        ranking
            .Select(e => (e.Position, e.UserId))
            .OrderBy(e => e.Position)
            .ThenBy(e => e.UserId)
            .ToList();

    // --- Orden por puntos ---

    [Fact]
    public void Calculate_DifferentTotals_OrdersByTotalPointsDescending()
    {
        var ranking = RankingCalculator.Calculate(
        [
            Member(1, 3),         // 3
            Member(2, 5, 5),      // 10
            Member(3, 5, 3, 0),   // 8
        ]);

        Assert.Equal([2, 3, 1], ranking.Select(e => e.UserId));
        Assert.Equal([1, 2, 3], ranking.Select(e => e.Position));
        Assert.Equal([10, 8, 3], ranking.Select(e => e.TotalPoints));
    }

    [Fact]
    public void Calculate_Member_CountsExactAndOutcomeHits()
    {
        var entry = Assert.Single(RankingCalculator.Calculate([Member(7, 5, 3, 0, 5, 3, 3, null)]));

        Assert.Equal(new RankingEntry(1, 7, "Usuario 7", 19, 2, 3), entry);
    }

    // Un pronóstico sin puntos todavía (partido sin resultado) suma 0 y no cuenta como acierto.
    [Fact]
    public void Calculate_PendingPredictions_CountAsZero()
    {
        var entry = Assert.Single(RankingCalculator.Calculate([Member(1, null, null)]));

        Assert.Equal((0, 0, 0), (entry.TotalPoints, entry.ExactHits, entry.OutcomeHits));
    }

    // --- Pronóstico especial (campeón y goleador) ---

    [Fact]
    public void Calculate_WithSpecialPoints_TotalIncludesThemButNotAsHits()
    {
        var entry = Assert.Single(RankingCalculator.Calculate([WithSpecial(1, [5, 3], 20)]));

        Assert.Equal(28, entry.TotalPoints);
        Assert.Equal((1, 1), (entry.ExactHits, entry.OutcomeHits));
    }

    [Fact]
    public void Calculate_SpecialPointsNotCalculatedYet_CountAsZero()
    {
        var entry = Assert.Single(RankingCalculator.Calculate([WithSpecial(1, [5], [null])]));

        Assert.Equal(5, entry.TotalPoints);
    }

    // Los puntos especiales cuentan para el orden: superan a quien tiene más aciertos de partidos.
    [Fact]
    public void Calculate_SpecialPoints_AffectOrder()
    {
        var ranking = RankingCalculator.Calculate(
        [
            WithSpecial(1, [5, 3]),       // 8
            WithSpecial(2, [3], 10),      // 13
        ]);

        Assert.Equal([(1, 2), (2, 1)], ranking.Select(e => (e.Position, e.UserId)));
        Assert.Equal([13, 8], ranking.Select(e => e.TotalPoints));
    }

    // --- Desempates ---

    // Mismos puntos: gana quien tiene más resultados exactos, aunque tenga menos aciertos de ganador.
    [Fact]
    public void Calculate_TiedPoints_MoreExactHitsRanksFirst()
    {
        var ranking = RankingCalculator.Calculate(
        [
            Member(1, 3, 3, 3, 3, 3),   // 15 puntos, 0 exactos, 5 ganador
            Member(2, 5, 5, 5),         // 15 puntos, 3 exactos, 0 ganador
        ]);

        Assert.Equal([(1, 2), (2, 1)], ranking.Select(e => (e.Position, e.UserId)));
    }

    // Mismos puntos y exactos: gana quien tiene más aciertos de ganador.
    // Con un solo torneo no puede darse; se usan dos pronósticos especiales (liga con dos torneos).
    [Fact]
    public void Calculate_TiedPointsAndExactHits_MoreOutcomeHitsRanksFirst()
    {
        var ranking = RankingCalculator.Calculate(
        [
            WithSpecial(1, [5], 20, 10),                                // 35 puntos, 1 exacto, 0 ganador
            WithSpecial(2, [5, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3]),          // 35 puntos, 1 exacto, 10 ganador
        ]);

        Assert.Equal([(1, 2), (2, 1)], ranking.Select(e => (e.Position, e.UserId)));
        Assert.All(ranking, e => Assert.Equal(35, e.TotalPoints));
    }

    // --- Posiciones compartidas ---

    [Fact]
    public void Calculate_FullTieAtTop_SharesPositionAndSkipsNext()
    {
        var ranking = RankingCalculator.Calculate(
        [
            Member(1, 5, 3),   // 8, 1 exacto, 1 ganador
            Member(2, 3),      // 3
            Member(3, 3, 5),   // 8, 1 exacto, 1 ganador
        ]);

        Assert.Equal([(1, 1), (1, 3), (3, 2)], Positions(ranking));
        Assert.Equal(1, ranking[0].Position);
        Assert.Equal(3, ranking[2].Position);
    }

    [Fact]
    public void Calculate_FullTieInMiddle_SharesPositionAndSkipsNext()
    {
        var ranking = RankingCalculator.Calculate(
        [
            Member(1, 5, 5),   // 10
            Member(2, 3),      // 3, 0 exactos, 1 ganador
            Member(3, 3),      // 3, 0 exactos, 1 ganador
            Member(4, 0),      // 0
        ]);

        Assert.Equal([(1, 1), (2, 2), (2, 3), (4, 4)], Positions(ranking));
        Assert.Equal([1, 2, 2, 4], ranking.Select(e => e.Position));
    }

    // Mismos puntos pero distinto desempate: no comparten posición.
    [Fact]
    public void Calculate_TiedPointsBrokenByExactHits_DoesNotSharePosition()
    {
        var ranking = RankingCalculator.Calculate(
        [
            Member(1, 3, 3, 3, 3, 3),
            Member(2, 5, 5, 5),
        ]);

        Assert.Equal([1, 2], ranking.Select(e => e.Position));
    }

    [Fact]
    public void Calculate_AllTied_AllSharePositionOne()
    {
        var ranking = RankingCalculator.Calculate(
        [
            Member(1, 5, 0),
            Member(2, 0, 5),
            Member(3, 5),
        ]);

        Assert.Equal(3, ranking.Count);
        Assert.All(ranking, e => Assert.Equal(1, e.Position));
    }

    // --- Miembros sin pronósticos y lista vacía ---

    [Fact]
    public void Calculate_MemberWithoutPredictions_AppearsLastWithZero()
    {
        var ranking = RankingCalculator.Calculate(
        [
            new RankingMember(1, "Ana", [], []),
            new RankingMember(2, "Beto", [3], []),
        ]);

        Assert.Equal(
            [new RankingEntry(1, 2, "Beto", 3, 0, 1), new RankingEntry(2, 1, "Ana", 0, 0, 0)],
            ranking);
    }

    [Fact]
    public void Calculate_AllMembersWithoutPredictions_AllAppearWithZeroAtPositionOne()
    {
        var ranking = RankingCalculator.Calculate([Member(1), Member(2)]);

        Assert.Equal([(1, 1), (1, 2)], Positions(ranking));
        Assert.All(ranking, e => Assert.Equal((0, 0, 0), (e.TotalPoints, e.ExactHits, e.OutcomeHits)));
    }

    [Fact]
    public void Calculate_NoMembers_ReturnsEmptyList()
    {
        Assert.Empty(RankingCalculator.Calculate([]));
    }
}
