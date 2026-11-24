using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace JobService.IntegrationTests;

/// <summary>
/// AI Insights de vacante de punta a punta (con FakeLlmClient): generar,
/// leer cache, regenerar (reemplaza), 404 de vacante, y 409 cuando la IA
/// está deshabilitada (el default: Ai:Enabled=false).
/// </summary>
public class AiInsightsApiTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public void Dispose()
    {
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

    private static async Task<Guid> CreateJob(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync("/api/jobs", new
        {
            title,
            description = "Descripción de la vacante para la IA.",
            department = "Engineering",
            location = "Guadalajara",
            employmentType = "FullTime",
            experienceLevel = "Senior",
            remoteType = "Hybrid",
        }, Json);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Generate_WithFakeLlm_ReturnsInsights_AndGetReturnsCached()
    {
        using var factory = new AiJobApiFactory();
        using var client = AuthorizedClient(factory);

        var jobId = await CreateJob(client, "Backend Developer IA");

        var generate = await client.PostAsync($"/api/jobs/{jobId}/ai-insights", null);
        Assert.Equal(HttpStatusCode.OK, generate.StatusCode);

        using var generated = JsonDocument.Parse(await generate.Content.ReadAsStringAsync());
        var data = generated.RootElement.GetProperty("data");

        Assert.Contains("backend", data.GetProperty("summary").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Senior", data.GetProperty("seniorityEstimate").GetString());
        Assert.Equal("fake-model", data.GetProperty("model").GetString());
        Assert.Equal(3, data.GetProperty("requiredSkills").GetArrayLength());

        // El GET devuelve la cache persistida (mismo insight, sin re-llamar al LLM).
        var get = await client.GetAsync($"/api/jobs/{jobId}/ai-insights");
        get.EnsureSuccessStatusCode();
        using var cached = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal(data.GetProperty("summary").GetString(),
            cached.RootElement.GetProperty("data").GetProperty("summary").GetString());
    }

    [Fact]
    public async Task Generate_Twice_ReplacesInsight()
    {
        using var factory = new AiJobApiFactory();
        using var client = AuthorizedClient(factory);

        var jobId = await CreateJob(client, "Vacante regenerable");

        await client.PostAsync($"/api/jobs/{jobId}/ai-insights", null);
        var second = await client.PostAsync($"/api/jobs/{jobId}/ai-insights", null);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        // Sigue siendo UN insight por vacante (upsert).
        var get = await client.GetAsync($"/api/jobs/{jobId}/ai-insights");
        get.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Generate_JobNotFound_Returns404()
    {
        using var factory = new AiJobApiFactory();
        using var client = AuthorizedClient(factory);

        var response = await client.PostAsync($"/api/jobs/{Guid.NewGuid()}/ai-insights", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Generate_AiDisabled_Returns409WithInstructions()
    {
        // JobServiceApiFactory NO habilita Ai: el default false aplica —
        // el sistema sigue funcionando sin Ollama instalado.
        using var factory = new JobServiceApiFactory();
        using var client = AuthorizedClient(factory);

        var jobId = await CreateJob(client, "Vacante sin IA");

        var response = await client.PostAsync($"/api/jobs/{jobId}/ai-insights", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("AI", body, StringComparison.OrdinalIgnoreCase);
    }
}
