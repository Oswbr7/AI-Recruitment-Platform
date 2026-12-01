using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Infrastructure.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace AiService.IntegrationTests;

/// <summary>
/// LIVE (opt-in OLLAMA_TESTS=1): el gateway /api/llm/complete contra
/// Ollama REAL. Uso: OLLAMA_TESTS=1 dotnet test --filter "FullyQualifiedName~GatewayLive"
/// </summary>
public class LlmGatewayLiveTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public void Dispose()
    {
    }

    private sealed class LiveGatewayFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Integration");

            builder.UseSetting($"Jwt:{nameof(JwtOptions.Key)}", "IntegrationTestSecretKey_Min32Chars!");
            builder.UseSetting($"Jwt:{nameof(JwtOptions.Issuer)}", "RecruitmentPlatform");
            builder.UseSetting($"Jwt:{nameof(JwtOptions.Audience)}", "RecruitmentPlatform");
            builder.UseSetting($"Cors:{nameof(CorsOptions.AllowedOrigins)}:0", "http://localhost:5173");
            builder.UseSetting("ConnectionStrings:DefaultConnection",
                "Host=localhost;Port=5432;Database=unused;Username=unused;Password=unused");
            builder.UseSetting("Ai:Enabled", "true");
            builder.UseSetting("Ai:BaseUrl", "http://localhost:11434");
            builder.UseSetting("Ai:Model", "llama3.2");
            builder.UseSetting("Ai:TimeoutSeconds", "180");

            builder.ConfigureServices(services =>
            {
                // NOTA: NO se reemplaza ILlmClient — el gateway corre contra
                // OllamaLlmClient real.
            });
        }
    }

    [Fact]
    public async Task Complete_WithRealOllama_ReturnsContent()
    {
        if (Environment.GetEnvironmentVariable("OLLAMA_TESTS") != "1")
            return;

        using var factory = new LiveGatewayFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var response = await client.PostAsJsonAsync("/api/llm/complete", new
        {
            systemPrompt = "Eres un asistente conciso. Responde SOLO JSON válido.",
            userPrompt = "Devuelve {\"saludo\": \"hola\"} exactamente.",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var content = doc.RootElement.GetProperty("data").GetString();

        Assert.False(string.IsNullOrWhiteSpace(content));
        Assert.Contains("hola", content, StringComparison.OrdinalIgnoreCase);
    }

    private static string CreateToken()
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("IntegrationTestSecretKey_Min32Chars!"));
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            "RecruitmentPlatform",
            "RecruitmentPlatform",
            new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", "Recruiter") },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }
}
