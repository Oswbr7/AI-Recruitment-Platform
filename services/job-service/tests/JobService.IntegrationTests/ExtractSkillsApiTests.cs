using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace JobService.IntegrationTests;

/// <summary>
/// Extracción de skills con IA (Etapa 2) end-to-end con FakeLlmClient:
/// extraer → persistir → el GET de la vacante las devuelve estructuradas.
/// </summary>
public class ExtractSkillsApiTests
{
    [Fact]
    public async Task Extract_Then_GetJob_ShowsPersistedSkills()
    {
        using var factory = new AiJobApiFactory();
        using var client = AuthorizedClient(factory);

        var create = await client.PostAsJsonAsync("/api/jobs", new
        {
            title = "Backend Developer Skills",
            description = "Vacante para extraer skills.",
            department = "Engineering",
            location = "Guadalajara",
            employmentType = "FullTime",
            experienceLevel = "MidLevel",
            remoteType = "Hybrid",
        });
        create.EnsureSuccessStatusCode();
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var jobId = created.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var extract = await client.PostAsync($"/api/jobs/{jobId}/extract-skills", null);
        Assert.Equal(HttpStatusCode.OK, extract.StatusCode);

        using var extracted = JsonDocument.Parse(await extract.Content.ReadAsStringAsync());
        var skills = extracted.RootElement
            .GetProperty("data").GetProperty("skills").EnumerateArray()
            .Select(x => x.GetString()).ToList();
        Assert.Equal(new List<string?> { ".NET", "PostgreSQL", "Docker" }, skills);

        // Persistidas: el GET las devuelve (el matching las usa).
        var get = await client.GetAsync($"/api/jobs/{jobId}");
        using var fetched = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal(3, fetched.RootElement.GetProperty("data").GetProperty("skills").GetArrayLength());
    }

    private static HttpClient AuthorizedClient(AiJobApiFactory factory)
    {
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes("IntegrationTestSecretKey_Min32Chars!"));
        var credentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
            key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            "RecruitmentPlatform",
            "RecruitmentPlatform",
            new[] { new System.Security.Claims.Claim("sub", Guid.NewGuid().ToString()), new System.Security.Claims.Claim("role", "Recruiter") },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }
}
