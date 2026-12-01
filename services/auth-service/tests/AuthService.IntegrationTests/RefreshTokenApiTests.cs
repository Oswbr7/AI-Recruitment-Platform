using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace AuthService.IntegrationTests;

/// <summary>
/// Refresh tokens (C2 auth) end-to-end: login emite refresh, la rotación
/// entrega tokens nuevos, el token usado no se puede reusar (401), y el
/// logout revoca (401 al refrescar después).
/// </summary>
public class RefreshTokenApiTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static async Task<(string AccessToken, string RefreshToken)> RegisterAndLogin(
        HttpClient client, string email)
    {
        await client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = "Password123!",
            firstName = "Demo",
            lastName = "Usuario",
        }, Json);

        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = "Password123!",
        }, Json);
        login.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return (
            doc.RootElement.GetProperty("accessToken").GetString()!,
            doc.RootElement.GetProperty("refreshToken").GetString()!);
    }

    [Fact]
    public async Task Login_ReturnsRefreshToken()
    {
        using var factory = new AuthApiFactory();
        using var client = factory.CreateClient();

        var (accessToken, refreshToken) = await RegisterAndLogin(client, "refresh@example.com");

        Assert.False(string.IsNullOrWhiteSpace(accessToken));
        Assert.False(string.IsNullOrWhiteSpace(refreshToken));
    }

    [Fact]
    public async Task Refresh_RotatesTokens_AndOldTokenCannotBeReused()
    {
        using var factory = new AuthApiFactory();
        using var client = factory.CreateClient();

        var (_, refreshToken) = await RegisterAndLogin(client, "rotacion@example.com");

        // 1. Refresh: nuevos tokens.
        var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new
        {
            refreshToken,
        }, Json);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

        string newAccessToken;
        string newRefreshToken;
        using (var doc = JsonDocument.Parse(await refresh.Content.ReadAsStringAsync()))
        {
            newAccessToken = doc.RootElement.GetProperty("accessToken").GetString()!;
            newRefreshToken = doc.RootElement.GetProperty("refreshToken").GetString()!;
        }

        Assert.NotEqual(refreshToken, newRefreshToken);

        // 2. El NUEVO access token funciona.
        using var authorized = factory.CreateClient();
        authorized.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", newAccessToken);
        var users = await authorized.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.OK, users.StatusCode);

        // 3. El refresh token VIEJO ya no sirve (rotado/revocado).
        var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new
        {
            refreshToken,
        }, Json);

        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);

        // 4. El nuevo refresh sí rota de nuevo (cadena válida).
        var second = await client.PostAsJsonAsync("/api/auth/refresh", new
        {
            refreshToken = newRefreshToken,
        }, Json);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesRefreshToken()
    {
        using var factory = new AuthApiFactory();
        using var client = factory.CreateClient();

        var (accessToken, refreshToken) = await RegisterAndLogin(client, "logout@example.com");

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        var logout = await client.PostAsJsonAsync("/api/auth/logout", new
        {
            refreshToken,
        }, Json);

        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);

        client.DefaultRequestHeaders.Authorization = null;

        var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new
        {
            refreshToken,
        }, Json);

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Refresh_UnknownToken_Returns401()
    {
        using var factory = new AuthApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/refresh", new
        {
            refreshToken = "token-que-no-existe",
        }, Json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
