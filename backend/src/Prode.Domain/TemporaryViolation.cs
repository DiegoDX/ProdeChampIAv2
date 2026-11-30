using Microsoft.EntityFrameworkCore;

namespace Prode.Domain;

// Commit temporal: viola dos reglas de arquitectura para comprobar que los tests las detectan.
public static class TemporaryViolation
{
    public static DateTime Now() => DateTime.UtcNow;

    public static Type ContextType() => typeof(DbContext);
}
