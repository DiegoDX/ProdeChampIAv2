using Prode.Domain.Entities;
using Prode.Domain.Enums;

namespace Prode.Application.Tournaments;

// Acceso a torneos, equipos y partidos persistidos.
public interface ITournamentRepository
{
    // Equipos ya guardados cuyo código está en la lista (los códigos se reciben en mayúsculas).
    Task<IReadOnlyList<Team>> GetTeamsByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);

    // Guarda el torneo con sus equipos y partidos en una sola operación: se guarda todo o nada.
    Task AddAsync(Tournament tournament, CancellationToken cancellationToken);

    Task<IReadOnlyList<Tournament>> ListAsync(CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int tournamentId, CancellationToken cancellationToken);

    // Torneo sin equipos ni partidos, o null si no existe.
    Task<Tournament?> GetByIdAsync(int tournamentId, CancellationToken cancellationToken);

    // Partidos del torneo con sus equipos, ordenados por fecha; opcionalmente filtrados por estado.
    Task<IReadOnlyList<Match>> GetMatchesAsync(int tournamentId, MatchStatus? status, CancellationToken cancellationToken);

    // Partido con sus equipos, o null si no existe.
    Task<Match?> GetMatchByIdAsync(int matchId, CancellationToken cancellationToken);

    // Guarda el resultado del partido y los puntos de sus pronósticos en una sola operación: se guarda todo o nada.
    Task SaveMatchResultAsync(Match match, IReadOnlyCollection<Prediction> predictions, CancellationToken cancellationToken);

    // Indica si el equipo participa en el torneo.
    Task<bool> HasTeamAsync(int tournamentId, int teamId, CancellationToken cancellationToken);

    // Nombres de goleador aceptados al cargar el resultado final (vacío si todavía no se cargó).
    Task<IReadOnlyList<string>> ListTopScorerNamesAsync(int tournamentId, CancellationToken cancellationToken);

    // Guarda el estado y campeón del torneo, reemplaza los nombres de goleador aceptados y guarda los puntos
    // de los pronósticos especiales en una sola operación: se guarda todo o nada.
    Task SaveFinalResultAsync(
        Tournament tournament,
        IReadOnlyCollection<string> topScorerNames,
        IReadOnlyCollection<SpecialPrediction> specialPredictions,
        CancellationToken cancellationToken);
}
