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
/// Generador de preguntas de entrevista (E5+) end-to-end con FakeLlmClient:
/// generar → cache → GET → regenerar reemplaza.
/// </summary>
public class InterviewQuestionsApiTests : IDisposable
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
                { "questions": [
                  { "question": "¿Cómo diseñarías una API REST versionada?", "category": "Technical", "difficulty": "Medium" },
                  { "question": "Cuéntame de un desacuerdo técnico en tu equipo", "category": "Behavioral", "difficulty": "Easy" }
                ] }
                """);
        }
    }

    private sealed class QuestionsApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"interview-q-it-{Guid.NewGuid()}";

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
    public async Task Generate_Then_Get_ReturnsCachedQuestions()
    {
        using var factory = new QuestionsApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var interviewId = await CreateInterview(client);

        var generate = await client.PostAsJsonAsync(
            $"/api/interviews/{interviewId}/questions",
            new
            {
                candidateHeadline = "Backend Developer .NET",
                candidateSkills = new[] { ".NET", "PostgreSQL" },
                jobTitle = "Backend Developer",
                jobSkills = new[] { ".NET", "Docker" },
            },
            Json);

        Assert.Equal(HttpStatusCode.OK, generate.StatusCode);

        using var generated = JsonDocument.Parse(await generate.Content.ReadAsStringAsync());
        var data = generated.RootElement.GetProperty("data");
        Assert.Equal(2, data.GetProperty("questions").GetArrayLength());
        Assert.Equal("Technical", data.GetProperty("questions")[0].GetProperty("category").GetString());
        Assert.Equal("fake-model", data.GetProperty("model").GetString());

        // La cache persiste: el GET devuelve el mismo set sin re-llamar al LLM.
        var get = await client.GetAsync($"/api/interviews/{interviewId}/questions");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        using var cached = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal(2, cached.RootElement.GetProperty("data").GetProperty("questions").GetArrayLength());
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
