using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prode.Domain.Entities;

namespace Prode.Infrastructure.Persistence.Configurations;

public class TournamentTopScorerConfiguration : IEntityTypeConfiguration<TournamentTopScorer>
{
    public void Configure(EntityTypeBuilder<TournamentTopScorer> builder)
    {
        builder.ToTable("TournamentTopScorers");

        // Clave propia y no (TournamentId, Name): SQL Server compara textos con otras reglas que .NET
        // (para él "Großkreutz" y "Grosskreutz" son iguales) y rechazaría dos variantes válidas.
        // Los repetidos los quita el caso de uso.
        builder.HasKey(ts => ts.Id);

        builder.Property(ts => ts.Name).HasMaxLength(100).IsRequired();

        builder.HasOne(ts => ts.Tournament)
            .WithMany(t => t.TopScorers)
            .HasForeignKey(ts => ts.TournamentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
