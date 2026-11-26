using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Infrastructure.Options;
using JobService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace JobService.IntegrationTests;

/// <summary>
/// LIVE: corre la generación de insights contra Ollama REAL (localhost:11434).
/// Opt-in: solo se ejecuta el cuerpo cuando OLLAMA_TESTS=1 — CI y las
/// corridas normales nunca dependen de un LLM vivo (docs/ai-roadmap.md).
/// Uso: OLLAMA_TESTS=1 dotnet test --filter "FullyQualifiedName~LiveOllama"
/// </summary>
public class AiInsightsLiveTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public void Dispose()
    {
    }

    private sealed class LiveOllamaApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"job-ai-live-{Guid.NewGuid()}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Integration");

            builder.UseSetting($"Jwt:{nameof(JwtOptions.Key)}", "IntegrationTestSecretKey_Min32Chars!");
            builder.UseSetting($"Jwt:{nameof(JwtOptions.Issuer)}", "RecruitmentPlatform");
            builder.UseSetting($"Jwt:{nameof(JwtOptions.Audience)}", "RecruitmentPlatform");
            builder.UseSetting($"Cors:{nameof(CorsOptions.AllowedOrigins)}:0", "http://localhost:5173");
            builder.UseSetting("ConnectionStrings:DefaultConnection",
                "Host=localhost;Port=5432;Database=unused;Username=unused;Password=unused");

            // IA REAL: mismo default que appsettings.Development.json de job-service.
            builder.UseSetting("Ai:Enabled", "true");
            builder.UseSetting("Ai:BaseUrl", "http://localhost:11434");
            builder.UseSetting("Ai:Model", "llama3.2");
            builder.UseSetting("Ai:TimeoutSeconds", "180");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                RemoveOptionsConfiguration(services);
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase(_databaseName));

                // NOTA: NO se reemplaza ILlmClient — corre OllamaLlmClient real.
            });
        }

        private static void RemoveOptionsConfiguration(IServiceCollection services)
        {
            var descriptors = services
                .Where(d =>
                    d.ServiceType.IsGenericType &&
                    d.ServiceType.GetGenericTypeDefinition().Name == "IDbContextOptionsConfiguration`1" &&
                    d.ServiceType.GenericTypeArguments[0] == typeof(ApplicationDbContext))
                .ToList();

            foreach (var descriptor in descriptors)
                services.Remove(descriptor);
        }
    }

    [Fact]
    public async Task Generate_WithRealOllama_ReturnsStructuredInsights()
    {
        if (Environment.GetEnvironmentVariable("OLLAMA_TESTS") != "1")
        {
            // Opt-in: sin la variable el test pasa vacío. El contrato real
            // lo cubren los tests con FakeLlmClient.
            return;
        }

        using var factory = new LiveOllamaApiFactory();
        using var client = AuthorizedClient(factory);

        var jobId = await CreateJob(client);

        // La llamada al modelo local tarda ~30-90s la primera vez.
        var generate = await client.PostAsync($"/api/jobs/{jobId}/ai-insights", null);

        Assert.Equal(HttpStatusCode.OK, generate.StatusCode);

        using var doc = JsonDocument.Parse(await generate.Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data");

        var summary = data.GetProperty("summary").GetString();
        var skills = data.GetProperty("requiredSkills").EnumerateArray()
            .Select(x => x.GetString())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        var seniority = data.GetProperty("seniorityEstimate").GetString();

        Assert.False(string.IsNullOrWhiteSpace(summary), "El LLM devolvió summary vacío.");
        Assert.NotEmpty(skills);
        Assert.Contains(seniority, new[]
        {
            "EntryLevel", "Junior", "MidLevel", "Senior", "Lead", "Executive",
        });
        Assert.Equal("llama3.2", data.GetProperty("model").GetString());
    }

    [Fact]
    public async Task ExtractSkills_WithRealOllama_ReturnsSkillsArray()
    {
        if (Environment.GetEnvironmentVariable("OLLAMA_TESTS") != "1")
            return;

        using var factory = new LiveOllamaApiFactory();
        using var client = AuthorizedClient(factory);

        var jobId = await CreateJob(client);

        var extract = await client.PostAsync($"/api/jobs/{jobId}/extract-skills", null);

        Assert.Equal(HttpStatusCode.OK, extract.StatusCode);

        using var doc = JsonDocument.Parse(await extract.Content.ReadAsStringAsync());
        var skills = doc.RootElement
            .GetProperty("data").GetProperty("skills").EnumerateArray()
            .Select(x => x.GetString())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();

        Assert.NotEmpty(skills);
        Assert.True(skills.Count <= 20, "La sanitización tope 20 debe cumplirse.");
    }

    private static HttpClient AuthorizedClient(WebApplicationFactory<Program> factory)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("IntegrationTestSecretKey_Min32Chars!"));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            "RecruitmentPlatform",
            "RecruitmentPlatform",
            new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", "Recruiter") },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    private static async Task<Guid> CreateJob(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/jobs", new
        {
            title = "Backend Developer (.NET + PostgreSQL)",
            description =
                "Buscamos un desarrollador backend con experiencia en .NET 10 y PostgreSQL " +
                "para un equipo de plataforma. Diseñará APIs REST, participará en revisiones " +
                "de arquitectura y escribirá pruebas unitarias e de integración. " +
                "Se valora experiencia con Docker, colas de mensajería y observabilidad.",
            department = "Engineering",
            location = "Guadalajara",
            employmentType = "FullTime",
            experienceLevel = "MidLevel",
            remoteType = "Hybrid",
        }, Json);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();
    }
}
