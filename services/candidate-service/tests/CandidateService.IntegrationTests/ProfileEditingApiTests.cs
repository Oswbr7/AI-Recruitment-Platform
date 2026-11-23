using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace CandidateService.IntegrationTests;

/// <summary>
/// Edición de perfil: el candidato edita SOLO lo suyo vía PUT /me (campos
/// ausentes conservan valor); la edición por id es de gestión — Candidate
/// recibe 403, Recruiter 200.
/// </summary>
public class ProfileEditingApiTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly CandidateServiceApiFactory _factory = new();

    public void Dispose()
    {
        _factory.Dispose();
    }

    private HttpClient ClientWithRole(string role)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(role));
        return client;
    }

    private static string CreateToken(string role)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("IntegrationTestSecretKey_Min32Chars!"));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            "RecruitmentPlatform",
            "RecruitmentPlatform",
            new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", role) },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task UpdateMyProfile_WithoutProfile_Returns404()
    {
        using var candidate = ClientWithRole("Candidate");

        var response = await candidate.PutAsJsonAsync("/api/candidates/me", new
        {
            headline = "Nuevo headline",
        }, Json);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMyProfile_EditsOwnProfile_AndKeepsMissingFields()
    {
        using var candidate = ClientWithRole("Candidate");

        await candidate.PostAsJsonAsync("/api/candidates/me", new
        {
            firstName = "Original",
            lastName = "Nombre",
            email = "original@example.com",
            headline = "Headline viejo",
        }, Json);

        var update = await candidate.PutAsJsonAsync("/api/candidates/me", new
        {
            headline = "Headline nuevo",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        using var doc = JsonDocument.Parse(
            await (await candidate.GetAsync("/api/candidates/me")).Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data");

        Assert.Equal("Headline nuevo", data.GetProperty("headline").GetString());
        // Campos ausentes en el PUT conservan su valor.
        Assert.Equal("Original", data.GetProperty("firstName").GetString());
        Assert.Equal("original@example.com", data.GetProperty("email").GetString());
    }

    [Fact]
    public async Task UpdateCandidate_WithCandidateToken_Returns403()
    {
        using var candidate = ClientWithRole("Candidate");

        // Edicion por id = vista de gestion: el rol Candidate queda fuera.
        var response = await candidate.PutAsJsonAsync($"/api/candidates/{Guid.NewGuid()}", new
        {
            firstName = "Hackeo",
            lastName = "Intento",
            email = "hack@example.com",
        }, Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateCandidate_WithRecruiterToken_Returns200()
    {
        using var recruiter = ClientWithRole("Recruiter");

        var create = await recruiter.PostAsJsonAsync("/api/candidates", new
        {
            firstName = "Editable",
            lastName = "PorRecruiter",
            email = "editable@example.com",
        }, Json);
        create.EnsureSuccessStatusCode();

        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var id = created.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var update = await recruiter.PutAsJsonAsync($"/api/candidates/{id}", new
        {
            firstName = "Editada",
            lastName = "Correctamente",
            email = "editable@example.com",
            headline = "Actualizada por recruiter",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        using var get = JsonDocument.Parse(
            await (await recruiter.GetAsync($"/api/candidates/{id}")).Content.ReadAsStringAsync());
        Assert.Equal("Editada",
            get.RootElement.GetProperty("data").GetProperty("firstName").GetString());
    }
}
