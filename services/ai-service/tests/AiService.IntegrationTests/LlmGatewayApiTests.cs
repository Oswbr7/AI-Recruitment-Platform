using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AiService.Application.Abstractions.Search;
using AiService.Domain.Entities;
using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Infrastructure.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace AiService.IntegrationTests;

/// <summary>
/// Gateway LLM consolidado (docs/ai-roadmap.md): los servicios consumidores
/// enrutan sus completions por POST /api/llm/complete. Con FakeLlmClient:
/// devuelve el contenido, propaga errores y exige auth.
/// </summary>
public class LlmGatewayApiTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public void Dispose()
    {
    }

    private sealed class FakeLlmClient : ILlmClient
    {
        public string? LastSystemPrompt { get; private set; }

        public string? LastUserPrompt { get; private set; }

        public AiTask LastTask { get; private set; } = AiTask.General;

        public Task<string> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            AiTask task = AiTask.General,
            CancellationToken cancellationToken = default)
        {
            LastSystemPrompt = systemPrompt;
            LastUserPrompt = userPrompt;
            LastTask = task;
            return Task.FromResult("contenido-generado-por-el-gateway");
        }
    }

    private sealed class GatewayApiFactory : WebApplicationFactory<Program>
    {
        public FakeLlmClient Llm { get; } = new();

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
            builder.UseSetting("Ai:Model", "fake-model");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ILlmClient>();
                services.AddSingleton<ILlmClient>(Llm);

                // El store vectorial no aplica a estos tests; se evita que el
                // contexto pgvector se materialice (mismo patrón que Search).
                services.RemoveAll<ISearchRepository>();
                services.AddSingleton<ISearchRepository>(new NoOpSearchRepository());
            });
        }
    }

    private sealed class NoOpSearchRepository : ISearchRepository
    {
        public Task<DocumentEmbedding?> GetBySourceAsync(
            string sourceType, Guid sourceId, CancellationToken cancellationToken) =>
            Task.FromResult<DocumentEmbedding?>(null);

        public Task AddAsync(DocumentEmbedding document, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task UpdateAsync(DocumentEmbedding document, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<SearchHit>> SearchAsync(
            float[] queryEmbedding, string sourceType, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SearchHit>>([]);
    }

    [Fact]
    public async Task Complete_ReturnsLlmContent()
    {
        using var factory = new GatewayApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var response = await client.PostAsJsonAsync("/api/llm/complete", new
        {
            systemPrompt = "Eres un asistente.",
            userPrompt = "Resume esto en una frase.",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("contenido-generado-por-el-gateway",
            doc.RootElement.GetProperty("data").GetString());

        // Los prompts llegaron intactos al cliente LLM del gateway.
        Assert.Equal("Eres un asistente.", factory.Llm.LastSystemPrompt);
        Assert.Equal("Resume esto en una frase.", factory.Llm.LastUserPrompt);
    }

    [Fact]
    public async Task Complete_WithoutToken_Returns401()
    {
        using var factory = new GatewayApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/llm/complete", new
        {
            systemPrompt = "s",
            userPrompt = "u",
        }, Json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Complete_EmptyPrompts_Returns400()
    {
        using var factory = new GatewayApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var response = await client.PostAsJsonAsync("/api/llm/complete", new
        {
            systemPrompt = "",
            userPrompt = "",
        }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Complete_WithKnownTask_ParsesAndRoutesTask()
    {
        using var factory = new GatewayApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var response = await client.PostAsJsonAsync("/api/llm/complete", new
        {
            systemPrompt = "s",
            userPrompt = "u",
            task = "jobInsights",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(AiTask.JobInsights, factory.Llm.LastTask);
    }

    [Fact]
    public async Task Complete_UnknownOrMissingTask_FallsBackToGeneral()
    {
        using var factory = new GatewayApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var unknown = await client.PostAsJsonAsync("/api/llm/complete", new
        {
            systemPrompt = "s",
            userPrompt = "u",
            task = "tarea-inventada",
        }, Json);
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(AiTask.General, factory.Llm.LastTask);

        var missing = await client.PostAsJsonAsync("/api/llm/complete", new
        {
            systemPrompt = "s",
            userPrompt = "u",
        }, Json);
        Assert.Equal(HttpStatusCode.OK, missing.StatusCode);
        Assert.Equal(AiTask.General, factory.Llm.LastTask);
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
