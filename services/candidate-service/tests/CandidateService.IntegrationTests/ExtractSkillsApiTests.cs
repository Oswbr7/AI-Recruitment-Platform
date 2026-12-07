using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Infrastructure.Options;
using CandidateService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace CandidateService.IntegrationTests;

/// <summary>
/// Extracción de skills con IA (Etapa 2) end-to-end con FakeLlmClient.
/// Factory con Ai:Enabled=true y el ILlmClient reemplazado por un fake
/// determinístico (la corrida normal nunca depende de un LLM vivo).
/// </summary>
public class ExtractSkillsApiTests : IDisposable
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
        public Task<string> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            AiTask task = AiTask.General,
            CancellationToken cancellationToken = default)
        {
            // Sirve ambos contratos: extract-skills lee "skills"; parse-cv
            // lee headline/summary/yearsOfExperience/skills.
            return Task.FromResult("""
                {
                  "headline": "Backend Developer .NET",
                  "summary": "Desarrollador backend con 6 años de experiencia en .NET y PostgreSQL.",
                  "yearsOfExperience": 6,
                  "skills": ["React", "TypeScript", "Testing"]
                }
                """);
        }
    }

    private sealed class AiCandidateApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"candidate-ai-it-{Guid.NewGuid()}";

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
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                RemoveOptionsConfiguration(services);
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase(_databaseName));

                services.RemoveAll<ILlmClient>();
                services.AddSingleton<ILlmClient>(new FakeLlmClient());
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
    public async Task Extract_Then_GetCandidate_ShowsPersistedSkills()
    {
        using var factory = new AiCandidateApiFactory();
        using var client = factory.CreateClient();

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("IntegrationTestSecretKey_Min32Chars!"));
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            "RecruitmentPlatform",
            "RecruitmentPlatform",
            new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", "Recruiter") },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token));

        var create = await client.PostAsJsonAsync("/api/candidates", new
        {
            firstName = "Skills",
            lastName = "Demo",
            email = "skills@example.com",
            headline = "Frontend developer",
        }, Json);
        create.EnsureSuccessStatusCode();
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var id = created.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var extract = await client.PostAsync($"/api/candidates/{id}/extract-skills", null);
        Assert.Equal(HttpStatusCode.OK, extract.StatusCode);

        using var extracted = JsonDocument.Parse(await extract.Content.ReadAsStringAsync());
        var skills = extracted.RootElement
            .GetProperty("data").GetProperty("skills").EnumerateArray()
            .Select(x => x.GetString()).ToList();
        Assert.Equal(new List<string?> { "React", "TypeScript", "Testing" }, skills);

        var get = await client.GetAsync($"/api/candidates/{id}");
        using var fetched = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal(3, fetched.RootElement.GetProperty("data").GetProperty("skills").GetArrayLength());
    }
}
