namespace Prode.Domain.Entities;

// Nombre de goleador aceptado como correcto al cargar el resultado final del torneo.
// Puede haber varios: variantes del mismo goleador ("Messi", "Lionel Messi") o goleadores empatados.
public class TournamentTopScorer
{
    public int Id { get; set; }

    public int TournamentId { get; set; }
    public Tournament Tournament { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
}
