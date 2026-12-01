using Microsoft.AspNetCore.Hosting;

namespace Prode.IntegrationTests;

// Prueba el origen de CORS por defecto: sin "Cors:AllowedOrigins" configurado, solo en Development
// se permite el servidor de `ng serve`; en cualquier otro entorno no se permite ningún origen.
public sealed class CorsEnvironmentTests : IDisposable
{
    private const string FrontendOrigin = "http://localhost:4200";

    private readonly ProdeApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private async Task<string?> PreflightAllowOriginAsync(string environment)
    {
        using var client = _factory
            .WithWebHostBuilder(builder => builder.UseEnvironment(environment))
            .CreateClient();

        var request = new HttpRequestMessage(HttpMethod.Options, "/auth/login");
        request.Headers.Add("Origin", FrontendOrigin);
        request.Headers.Add("Access-Control-Request-Method", "POST");

        var response = await client.SendAsync(request);
        return response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;
    }

    [Fact]
    public async Task Preflight_DevelopmentWithoutConfiguredOrigins_AllowsNgServeOrigin()
    {
        Assert.Equal(FrontendOrigin, await PreflightAllowOriginAsync("Development"));
    }

    // Un valor pensado para desarrollo nunca debe abrir la Api en producción.
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Preflight_OtherEnvironmentWithoutConfiguredOrigins_AllowsNoOrigin(string environment)
    {
        Assert.Null(await PreflightAllowOriginAsync(environment));
    }
}
