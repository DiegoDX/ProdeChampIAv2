namespace Prode.Domain.Ranking;

// Fila del ranking de una liga, con la posición ya calculada.
public sealed record RankingEntry(
    int Position,
    int UserId,
    string DisplayName,
    int TotalPoints,
    int ExactHits,
    int OutcomeHits);
