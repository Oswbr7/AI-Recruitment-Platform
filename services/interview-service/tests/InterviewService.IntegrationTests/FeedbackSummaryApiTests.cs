using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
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
/// Resumen de feedback por candidato (E5+) end-to-end con FakeLlmClient:
/// feedback real → generar resumen → cache → GET.
/// </summary>
public class FeedbackSummaryApiTests : IDisposable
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
            return Task.FromResult("""
                {
                  "summary": "Candidato sólido con muy buena comunicación y técnica consistente.",
                  "strengths": ["Comunicación", "System design"],
                  "concerns": ["Profundidad en bases de datos"],
                  "overallRecommendation": "Hire"
                }
                """);
        }
    }

    private sealed class SummaryApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"interview-fs-it-{Guid.NewGuid()}";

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
    public async Task Generate_Then_Get_ReturnsCachedSummary()
    {
        using var factory = new SummaryApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var candidateId = Guid.NewGuid();
        var interviewId = await CreateInterview(client, candidateId);
        await SubmitFeedback(client, interviewId);

        var generate = await client.PostAsync(
            $"/api/candidates/{candidateId}/feedback-summary", null);

        Assert.Equal(HttpStatusCode.OK, generate.StatusCode);

        using var generated = JsonDocument.Parse(await generate.Content.ReadAsStringAsync());
        var data = generated.RootElement.GetProperty("data");

        Assert.Equal("Hire", data.GetProperty("overallRecommendation").GetString());
        Assert.Equal(1, data.GetProperty("feedbackCount").GetInt32());
        Assert.Equal(2, data.GetProperty("strengths").GetArrayLength());
        Assert.Equal(1, data.GetProperty("concerns").GetArrayLength());

        var get = await client.GetAsync($"/api/candidates/{candidateId}/feedback-summary");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }

    [Fact]
    public async Task Generate_NoFeedbacks_Returns409()
    {
        using var factory = new SummaryApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var response = await client.PostAsync(
            $"/api/candidates/{Guid.NewGuid()}/feedback-summary", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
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

    private static async Task<Guid> CreateInterview(HttpClient client, Guid candidateId)
    {
        var response = await client.PostAsJsonAsync("/api/interviews", new
        {
            candidateId,
            jobId = Guid.NewGuid(),
            recruiterId = Guid.NewGuid(),
            title = "Entrevista para resumen",
            interviewType = "Technical",
            interviewStage = "Technical",
            scheduledAt = DateTime.UtcNow.AddDays(-1),
            durationMinutes = 60,
        }, Json);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();
    }

    private static async Task SubmitFeedback(HttpClient client, Guid interviewId)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/interviews/{interviewId}/feedback",
            new
            {
                reviewerId = Guid.NewGuid(),
                technicalScore = 5,
                communicationScore = 5,
                problemSolvingScore = 4,
                cultureFitScore = 5,
                comments = "Excelente candidata de integración.",
                recommendation = "StrongHire",
            },
            Json);
        response.EnsureSuccessStatusCode();
    }
}
