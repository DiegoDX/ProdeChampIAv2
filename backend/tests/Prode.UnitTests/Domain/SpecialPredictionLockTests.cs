using Prode.Domain.Entities;
using Prode.Domain.Scoring;

namespace Prode.UnitTests.Domain;

public class SpecialPredictionLockTests
{
    private static readonly DateTime FirstKickoff = new(2026, 6, 15, 19, 0, 0, DateTimeKind.Utc);

    // El partido más temprano no es el primero de la lista.
    private static readonly Match[] Matches =
    [
        new() { KickoffUtc = FirstKickoff.AddHours(3) },
        new() { KickoffUtc = FirstKickoff },
        new() { KickoffUtc = FirstKickoff.AddDays(1) }
    ];

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)] // desde el instante exacto del inicio
    [InlineData(1, true)]
    public void IsClosed_AroundEarliestKickoff_ClosesAtExactInstant(int seconds, bool expected)
    {
        Assert.Equal(expected, SpecialPredictionLock.IsClosed(Matches, FirstKickoff.AddSeconds(seconds)));
    }

    [Fact]
    public void IsClosed_TournamentWithoutMatches_IsOpen()
    {
        Assert.False(SpecialPredictionLock.IsClosed([], FirstKickoff));
    }
}
