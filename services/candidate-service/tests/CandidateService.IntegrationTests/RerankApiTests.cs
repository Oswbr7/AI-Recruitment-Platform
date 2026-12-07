using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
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
/// Re-ranking de matching (Etapa 4) end-to-end: el fake LLM lee los ids del
/// propio prompt y devuelve un ranking INVERTIDO con razones — prueba que el
/// backend carga perfiles reales, sanitiza y ordena, sin LLM vivo.
/// </summary>
public partial class RerankApiTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public void Dispose()
    {
    }

    private sealed partial class FakeRerankLlmClient : ILlmClient
    {
        public Task<string> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            AiTask task = AiTask.General,
            CancellationToken cancellationToken = default)
        {
            var ids = IdRegex().Matches(userPrompt)
                .Select(m => m.Groups[1].Value)
                .ToList();

            // Ranking invertido: el último candidato del prompt queda primero.
            var ranking = ids.AsEnumerable().Reverse().Select((id, i) =>
                $$"""{ "candidateId": "{{id}}", "score": {{90 - (i * 10)}}, "reason": "Razón fake {{i + 1}}." }""");

            return Task.FromResult($$"""{ "ranking": [{{string.Join(",", ranking)}}] }""");
        }

        [GeneratedRegex(@"id: ([0-9a-fA-F-]{36})")]
        private static partial Regex IdRegex();
    }

    private sealed class RerankApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"candidate-rerank-it-{Guid.NewGuid()}";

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
            builder.UseSetting("Ai:Model", "fake-rerank-model");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                RemoveOptionsConfiguration(services);
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase(_databaseName));

                services.RemoveAll<ILlmClient>();
                services.AddSingleton<ILlmClient>(new FakeRerankLlmClient());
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
    public async Task Rerank_ReturnsAiOrderWithReasons()
    {
        using var factory = new RerankApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var ana = await CreateCandidate(client, "Ana", "Backend", "ana.rerank@example.com");
        var luis = await CreateCandidate(client, "Luis", "Frontend", "luis.rerank@example.com");

        var response = await client.PostAsJsonAsync("/api/matching/rerank", new
        {
            job = new
            {
                title = "Backend Developer",
                description = "APIs .NET",
                experienceLevel = "MidLevel",
                location = "Guadalajara",
                remoteType = "Hybrid",
                skills = new[] { ".NET", "PostgreSQL" },
            },
            candidateIds = new[] { ana, luis },
        }, Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data");
        var items = data.GetProperty("items");

        Assert.Equal(2, items.GetArrayLength());
        // El fake invierte el orden: Luis (último en el prompt) queda primero.
        Assert.Equal(luis, items[0].GetProperty("candidateId").GetGuid());
        Assert.Equal(1, items[0].GetProperty("aiRank").GetInt32());
        Assert.Equal(ana, items[1].GetProperty("candidateId").GetGuid());
        Assert.Equal("fake-rerank-model", data.GetProperty("model").GetString());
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

    private static async Task<Guid> CreateCandidate(
        HttpClient client, string firstName, string lastName, string email)
    {
        var response = await client.PostAsJsonAsync("/api/candidates", new
        {
            firstName,
            lastName,
            email,
            headline = $"{firstName} headline",
        }, Json);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();
    }
}
