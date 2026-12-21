using Prode.Domain.Entities;

namespace Prode.Domain.Scoring;

// Cierre de los pronósticos de campeón y goleador. Lógica pura: sin base de datos ni HTTP.
public static class SpecialPredictionLock
{
    // Se cierran desde el instante exacto del inicio del primer partido del torneo (comparación en UTC).
    // El primero es el de inicio más temprano, sin importar el orden de la lista.
    // Un torneo sin partidos todavía no comenzó: sigue abierto.
    public static bool IsClosed(IEnumerable<Match> tournamentMatches, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(tournamentMatches);

        return tournamentMatches.Any(m => utcNow >= m.KickoffUtc);
    }
}
