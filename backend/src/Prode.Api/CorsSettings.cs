namespace Prode.Api;

// Configuración de CORS para el frontend.
public static class CorsSettings
{
    // Lista de orígenes permitidos (por ejemplo "Cors:AllowedOrigins:0").
    public const string AllowedOriginsKey = "Cors:AllowedOrigins";

    // Origen de `ng serve`, permitido por defecto solo en desarrollo.
    public const string DevelopmentFrontendOrigin = "http://localhost:4200";
}
