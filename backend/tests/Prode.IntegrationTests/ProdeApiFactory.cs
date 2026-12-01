using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Prode.Infrastructure.Persistence;

namespace Prode.IntegrationTests;

// Levanta la Api en memoria con SQLite en memoria en lugar de SQL Server, para correr en CI sin base de datos.
// Opcionalmente recibe un reloj falso: toda la Api (casos de uso, emisión y validación de tokens) usa esa hora.
public sealed class ProdeApiFactory(FakeTimeProvider? timeProvider = null) : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@prode.test";
    public const string Issuer = "Prode.Tests";
    public const string Audience = "Prode.Tests";

    // Clave solo para tests; no se usa en ningún entorno real.
    public const string SigningKey = "clave-de-prueba-solo-para-tests-0123456789";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Admin:Email", AdminEmail);

        builder.ConfigureServices(services =>
        {
            // Quita la configuración de SQL Server y registra SQLite sobre una conexión que vive lo que la factory.
            var sqlServerDescriptors = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<ProdeDbContext>)
                            || d.ServiceType == typeof(IDbContextOptionsConfiguration<ProdeDbContext>))
                .ToList();
            foreach (var descriptor in sqlServerDescriptors)
                services.Remove(descriptor);

            _connection.Open();
            services.AddDbContext<ProdeDbContext>(options => options.UseSqlite(_connection));

            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            scope.ServiceProvider.GetRequiredService<ProdeDbContext>().Database.EnsureCreated();

            if (timeProvider is not null)
                UseFakeClock(services, timeProvider);
        });
    }

    // Reemplaza el reloj del sistema. La validación del token también usa el reloj falso; si no,
    // un token emitido en la hora simulada se vería vencido (o todavía no válido) con la hora real.
    private static void UseFakeClock(IServiceCollection services, FakeTimeProvider fake)
    {
        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(fake);
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.TimeProvider = fake;
            // Misma regla que la validación estándar (sin tolerancia de reloj), pero con la hora falsa.
            options.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = fake.GetUtcNow().UtcDateTime;
                return expires is not null && (notBefore is null || notBefore <= now) && now <= expires;
            };
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}
