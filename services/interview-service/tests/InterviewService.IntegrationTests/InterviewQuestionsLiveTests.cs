using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Infrastructure.Options;
using InterviewService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace InterviewService.IntegrationTests;

/// <summary>
/// LIVE (opt-in OLLAMA_TESTS=1): genera preguntas reales con Ollama.
/// Uso: OLLAMA_TESTS=1 dotnet test --filter "FullyQualifiedName~QuestionsLive"
/// </summary>
public class InterviewQuestionsLiveTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public void Dispose()
    {
    }

    private sealed class LiveApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"interview-q-live-{Guid.NewGuid()}";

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
    public async Task Generate_WithRealOllama_ReturnsQuestions()
    {
        if (Environment.GetEnvironmentVariable("OLLAMA_TESTS") != "1")
            return;

        using var factory = new LiveApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var interviewId = await CreateInterview(client);

        var generate = await client.PostAsJsonAsync(
            $"/api/interviews/{interviewId}/questions",
            new
            {
                candidateHeadline = "Backend Developer .NET",
                candidateSkills = new[] { ".NET", "PostgreSQL", "Docker" },
                jobTitle = "Backend Developer",
                jobSkills = new[] { ".NET", "Docker" },
            },
            Json);

        Assert.Equal(HttpStatusCode.OK, generate.StatusCode);

        using var doc = JsonDocument.Parse(await generate.Content.ReadAsStringAsync());
        var questions = doc.RootElement.GetProperty("data").GetProperty("questions");

        Assert.NotEmpty(questions.EnumerateArray());
        Assert.True(questions.GetArrayLength() <= 10);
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

    private static async Task<Guid> CreateInterview(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/interviews", new
        {
            candidateId = Guid.NewGuid(),
            jobId = Guid.NewGuid(),
            recruiterId = Guid.NewGuid(),
            title = "Entrevista técnica .NET",
            interviewType = "Technical",
            interviewStage = "Technical",
            scheduledAt = DateTime.UtcNow.AddDays(1),
            durationMinutes = 60,
        }, Json);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();
    }
}
