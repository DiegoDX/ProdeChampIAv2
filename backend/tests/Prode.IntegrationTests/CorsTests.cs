namespace Prode.IntegrationTests;

// Prueba que la Api acepte peticiones del frontend de Angular en desarrollo (CORS).
// La factory corre en el entorno "Testing", así que el origen permitido se pasa por configuración
// (sección "Cors:AllowedOrigins", una lista de orígenes) en lugar de depender del entorno Development.
public sealed class CorsTests : IDisposable
{
    private const string FrontendOrigin = "http://localhost:4200";

    private readonly ProdeApiFactory _factory = new();
    private readonly HttpClient _client;

    public CorsTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", FrontendOrigin))
            .CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private Task<HttpResponseMessage> PreflightAsync(string origin, string path = "/auth/login", string method = "POST")
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return _client.SendAsync(request);
    }

    private static string? AllowOrigin(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;

    [Theory]
    [InlineData("/auth/login", "POST")]
    [InlineData("/auth/register", "POST")]
    [InlineData("/leagues", "GET")]
    public async Task Preflight_FrontendOrigin_ReturnsAllowOriginHeader(string path, string method)
    {
        var response = await PreflightAsync(FrontendOrigin, path, method);

        Assert.True(response.IsSuccessStatusCode, $"Estado inesperado: {(int)response.StatusCode}");
        Assert.Equal(FrontendOrigin, AllowOrigin(response));
    }

    // El interceptor del frontend manda el token en Authorization y el cuerpo como JSON.
    [Fact]
    public async Task Preflight_FrontendOrigin_AllowsAuthorizationAndContentTypeHeaders()
    {
        var response = await PreflightAsync(FrontendOrigin);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Headers", out var values),
            "Falta la cabecera Access-Control-Allow-Headers.");
        var allowed = string.Join(",", values).ToLowerInvariant();
        Assert.Contains("authorization", allowed);
        Assert.Contains("content-type", allowed);
    }

    [Fact]
    public async Task Get_FrontendOrigin_ReturnsAllowOriginHeader()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", FrontendOrigin);

        var response = await _client.SendAsync(request);

        Assert.Equal(FrontendOrigin, AllowOrigin(response));
    }

    // Solo el origen configurado: la Api no debe abrirse a cualquier sitio.
    [Theory]
    [InlineData("http://evil.example")]
    [InlineData("http://localhost:4201")]
    public async Task Preflight_OtherOrigin_DoesNotReturnAllowOriginHeader(string origin)
    {
        var response = await PreflightAsync(origin);

        Assert.Null(AllowOrigin(response));
    }
}
