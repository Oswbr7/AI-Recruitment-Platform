using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AuthService.IntegrationTests;

/// <summary>
/// Recuperación de contraseña (C3 auth) end-to-end con el dev-mode token
/// (el factory corre en env Integration, que NO es Development — el token
/// no se expone; el flujo completo se prueba forzando Development en un
/// factory dedicado).
/// </summary>
public class PasswordResetApiTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed class DevModeFactory : AuthApiFactory
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            // Dev-mode: el endpoint expone devResetToken con este flag.
            builder.UseSetting("Auth:ExposeResetTokenInResponse", "true");
        }
    }

    [Fact]
    public async Task Forgot_Then_Reset_Then_LoginWithNewPassword_Works()
    {
        using var factory = new DevModeFactory();
        using var client = factory.CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "reset@example.com",
            password = "Password123!",
            firstName = "Demo",
            lastName = "Usuario",
        }, Json);
        register.EnsureSuccessStatusCode();

        // 1. Forgot: con el flag dev-mode activo, devuelve el token.
        var forgot = await client.PostAsJsonAsync("/api/auth/forgot-password", new
        {
            email = "reset@example.com",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);

        string devToken;
        using (var doc = JsonDocument.Parse(await forgot.Content.ReadAsStringAsync()))
        {
            devToken = doc.RootElement
                .GetProperty("data").GetProperty("devResetToken").GetString()!;
        }

        Assert.False(string.IsNullOrWhiteSpace(devToken));

        // 2. Reset con el token.
        var reset = await client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            token = devToken,
            newPassword = "PasswordNueva1!",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        // 3. El token es de UN solo uso.
        var reuse = await client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            token = devToken,
            newPassword = "OtraPassword1!",
        }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, reuse.StatusCode);

        // 4. Login con la contraseña nueva.
        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "reset@example.com",
            password = "PasswordNueva1!",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Forgot_UnknownEmail_ReturnsOk_WithoutToken()
    {
        using var factory = new DevModeFactory();
        using var client = factory.CreateClient();

        var forgot = await client.PostAsJsonAsync("/api/auth/forgot-password", new
        {
            email = "fantasma@example.com",
        }, Json);

        // Anti-enumeración: mismo 200, sin token.
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);

        using var doc = JsonDocument.Parse(await forgot.Content.ReadAsStringAsync());
        Assert.True(
            doc.RootElement.GetProperty("data").GetProperty("devResetToken").ValueKind
                is JsonValueKind.Null);
    }
}
