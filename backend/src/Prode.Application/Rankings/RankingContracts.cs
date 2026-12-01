namespace Prode.Application.Rankings;

// Fila del ranking de una liga.
public sealed record RankingEntryDto(
    int Position,
    int UserId,
    string DisplayName,
    int TotalPoints,
    int ExactHits,
    int OutcomeHits);
