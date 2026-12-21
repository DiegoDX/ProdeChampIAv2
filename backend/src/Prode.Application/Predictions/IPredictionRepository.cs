using Prode.Domain.Entities;

namespace Prode.Application.Predictions;

// Acceso a los pronósticos de partidos persistidos.
public interface IPredictionRepository
{
    // Pronóstico del usuario para el partido en la liga, o null si todavía no cargó ninguno.
    Task<Prediction?> GetAsync(int leagueId, int userId, int matchId, CancellationToken cancellationToken);

    Task AddAsync(Prediction prediction, CancellationToken cancellationToken);

    // Guarda los cambios de un pronóstico ya existente.
    Task UpdateAsync(Prediction prediction, CancellationToken cancellationToken);

    // Pronósticos del usuario en la liga, con el partido y sus equipos.
    Task<IReadOnlyList<Prediction>> ListByUserAsync(int leagueId, int userId, CancellationToken cancellationToken);

    // Pronósticos de todos los miembros de la liga para el partido, con el usuario de cada uno.
    Task<IReadOnlyList<Prediction>> ListByMatchAsync(int leagueId, int matchId, CancellationToken cancellationToken);

    // Pronósticos del partido en todas las ligas (para calcular sus puntos al cargar el resultado).
    Task<IReadOnlyList<Prediction>> ListAllByMatchAsync(int matchId, CancellationToken cancellationToken);

    // Pronósticos de partidos de todos los miembros de la liga (para el ranking).
    Task<IReadOnlyList<Prediction>> ListByLeagueAsync(int leagueId, CancellationToken cancellationToken);

    // Pronósticos de campeón y goleador de todos los miembros de la liga, con el usuario y el equipo campeón de cada uno.
    Task<IReadOnlyList<SpecialPrediction>> ListSpecialByLeagueAsync(int leagueId, CancellationToken cancellationToken);

    // Pronóstico de campeón y goleador del usuario en la liga, o null si todavía no cargó ninguno.
    Task<SpecialPrediction?> GetSpecialAsync(int leagueId, int userId, CancellationToken cancellationToken);

    Task AddSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken);

    // Guarda los cambios de un pronóstico especial ya existente.
    Task UpdateSpecialAsync(SpecialPrediction prediction, CancellationToken cancellationToken);

    // Pronósticos de campeón y goleador del torneo en todas las ligas, sin seguimiento
    // (para calcular sus puntos al cargar el resultado final).
    Task<IReadOnlyList<SpecialPrediction>> ListSpecialByTournamentAsync(int tournamentId, CancellationToken cancellationToken);
}
