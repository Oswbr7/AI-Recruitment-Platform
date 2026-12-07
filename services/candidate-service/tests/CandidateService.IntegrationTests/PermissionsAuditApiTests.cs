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
/// Auditoría de permisos (2026-12-01): los endpoints de GESTIÓN exigen rol
/// explícito Admin/Recruiter y los flujos propios del candidato verifican
/// propiedad (sub→candidato). Aquí: 403 del Candidate fuera de su ámbito.
/// </summary>
public class PermissionsAuditApiTests : IDisposable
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

    private HttpClient Client(string role, Guid? sub = null)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(role, sub ?? Guid.NewGuid()));
        return client;
    }

    private static string CreateToken(string role, Guid sub)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("IntegrationTestSecretKey_Min32Chars!"));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            "RecruitmentPlatform",
            "RecruitmentPlatform",
            new[] { new Claim("sub", sub.ToString()), new Claim("role", role) },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task Candidate_CannotCreateCandidateProfile_Returns403()
    {
        using var candidate = Client("Candidate");

        var response = await candidate.PostAsJsonAsync("/api/candidates", new
        {
            firstName = "Intruso",
            lastName = "Gestiona",
            email = "intruso-gestion@example.com",
        }, Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Candidate_CannotListCandidates_Returns403()
    {
        using var candidate = Client("Candidate");

        var response = await candidate.GetAsync("/api/candidates");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Candidate_CannotMovePipelineStages_Returns403()
    {
        using var recruiter = Client("Recruiter");
        var create = await recruiter.PostAsJsonAsync("/api/candidates", new
        {
            firstName = "Etapa",
            lastName = "Pipeline",
            email = "etapa-pipeline@example.com",
        }, Json);
        create.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var candidateId = doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var submit = await recruiter.PostAsJsonAsync("/api/applications", new
        {
            candidateId,
            jobId = Guid.NewGuid(),
            source = "Portal",
        }, Json);
        submit.EnsureSuccessStatusCode();
        using var submitDoc = JsonDocument.Parse(await submit.Content.ReadAsStringAsync());
        var applicationId = submitDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        using var candidate = Client("Candidate");
        var response = await candidate.PostAsync($"/api/applications/{applicationId}/start-review", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Candidate_SubmittingForForeignProfile_Returns403()
    {
        using var recruiter = Client("Recruiter");
        var create = await recruiter.PostAsJsonAsync("/api/candidates", new
        {
            firstName = "Ajena",
            lastName = "Aplicacion",
            email = "ajena-aplicacion@example.com",
        }, Json);
        create.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var foreignCandidateId = doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        using var candidate = Client("Candidate");
        var response = await candidate.PostAsJsonAsync("/api/applications", new
        {
            candidateId = foreignCandidateId,
            jobId = Guid.NewGuid(),
            source = "Portal",
        }, Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Candidate_WithdrawForeignApplication_Returns403()
    {
        using var recruiter = Client("Recruiter");
        var create = await recruiter.PostAsJsonAsync("/api/candidates", new
        {
            firstName = "Retiro",
            lastName = "Ajeno",
            email = "retiro-ajeno@example.com",
        }, Json);
        create.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var candidateId = doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var submit = await recruiter.PostAsJsonAsync("/api/applications", new
        {
            candidateId,
            jobId = Guid.NewGuid(),
            source = "Portal",
        }, Json);
        submit.EnsureSuccessStatusCode();
        using var submitDoc = JsonDocument.Parse(await submit.Content.ReadAsStringAsync());
        var applicationId = submitDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        using var stranger = Client("Candidate");
        var response = await stranger.PostAsync($"/api/applications/{applicationId}/withdraw", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task OwnerCandidate_CanWithdrawOwnApplication()
    {
        var ownerSub = Guid.NewGuid();
        using var candidate = Client("Candidate", ownerSub);

        var profile = await candidate.PostAsJsonAsync("/api/candidates/me", new
        {
            firstName = "Propia",
            lastName = "Retirada",
            email = "propia-retirada@example.com",
        }, Json);
        profile.EnsureSuccessStatusCode();
        using var profileDoc = JsonDocument.Parse(await profile.Content.ReadAsStringAsync());
        var candidateId = profileDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var submit = await candidate.PostAsJsonAsync("/api/applications", new
        {
            candidateId,
            jobId = Guid.NewGuid(),
            source = "Portal",
        }, Json);
        submit.EnsureSuccessStatusCode();
        using var submitDoc = JsonDocument.Parse(await submit.Content.ReadAsStringAsync());
        var applicationId = submitDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var withdraw = await candidate.PostAsync($"/api/applications/{applicationId}/withdraw", null);

        Assert.Equal(HttpStatusCode.OK, withdraw.StatusCode);
    }
}
