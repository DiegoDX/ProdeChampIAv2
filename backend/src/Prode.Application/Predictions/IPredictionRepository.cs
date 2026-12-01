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
}
