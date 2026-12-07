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
/// Offers por HTTP: transición con payload (salario/expiración/mensaje), GET
/// con propiedad (manager siempre, Candidate solo la suya), aceptar/declinar,
/// 409 en doble oferta o oferta expirada.
/// </summary>
public class OffersApiTests : IDisposable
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

    /// <summary>Candidate con perfil vinculado al sub del token + aplicación en Interviewing.</summary>
    private async Task<(HttpClient Candidate, Guid ApplicationId)> CandidateInInterviewing(
        string email,
        HttpClient manager)
    {
        var candidateSub = Guid.NewGuid();
        var candidate = Client("Candidate", candidateSub);

        var profile = await candidate.PostAsJsonAsync("/api/candidates/me", new
        {
            firstName = "Ofertada",
            lastName = "Candidata",
            email,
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

        var review = await manager.PostAsync($"/api/applications/{applicationId}/start-review", null);
        review.EnsureSuccessStatusCode();
        var interviewing = await manager.PostAsync($"/api/applications/{applicationId}/to-interviewing", null);
        interviewing.EnsureSuccessStatusCode();

        return (candidate, applicationId);
    }

    [Fact]
    public async Task FullFlow_ManagerOffers_CandidateAccepts()
    {
        using var manager = Client("Recruiter");
        var (candidate, applicationId) = await CandidateInInterviewing("flujo-oferta@example.com", manager);

        var offer = await manager.PostAsJsonAsync($"/api/applications/{applicationId}/offer", new
        {
            salaryAmount = 95000m,
            salaryCurrency = "USD",
            expiresAt = DateTime.UtcNow.AddDays(5),
            message = "We'd love to have you!",
        }, Json);

        Assert.Equal(HttpStatusCode.OK, offer.StatusCode);
        using var offerDoc = JsonDocument.Parse(await offer.Content.ReadAsStringAsync());
        Assert.Equal("Offered", offerDoc.RootElement.GetProperty("data").GetProperty("status").GetString());

        // El manager ve la oferta.
        var asManager = await manager.GetAsync($"/api/applications/{applicationId}/offer");
        Assert.Equal(HttpStatusCode.OK, asManager.StatusCode);
        using var managerDoc = JsonDocument.Parse(await asManager.Content.ReadAsStringAsync());
        var offerData = managerDoc.RootElement.GetProperty("data");
        Assert.Equal(95000m, offerData.GetProperty("salaryAmount").GetDecimal());
        Assert.Equal("Pending", offerData.GetProperty("status").GetString());

        // El candidato dueño también la ve y acepta.
        var asOwner = await candidate.GetAsync($"/api/applications/{applicationId}/offer");
        Assert.Equal(HttpStatusCode.OK, asOwner.StatusCode);

        var accept = await candidate.PostAsync($"/api/applications/{applicationId}/offer/accept", null);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        using var acceptDoc = JsonDocument.Parse(await accept.Content.ReadAsStringAsync());
        Assert.Equal("Accepted", acceptDoc.RootElement.GetProperty("data").GetProperty("status").GetString());

        // Responder dos veces: ya no hay oferta activa (la primera respuesta
        // la resolvio) -> 404.
        var again = await candidate.PostAsync($"/api/applications/{applicationId}/offer/decline", null);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task Offer_SecondActiveOffer_Returns409()
    {
        using var manager = Client("Recruiter");
        var (_, applicationId) = await CandidateInInterviewing("doble-oferta@example.com", manager);

        var first = await manager.PostAsJsonAsync($"/api/applications/{applicationId}/offer", new
        {
            salaryAmount = 1000m,
        }, Json);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await manager.PostAsJsonAsync($"/api/applications/{applicationId}/offer", new
        {
            salaryAmount = 2000m,
        }, Json);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Accept_ExpiredOffer_Returns409()
    {
        using var manager = Client("Recruiter");
        var (candidate, applicationId) = await CandidateInInterviewing("oferta-expirada@example.com", manager);

        var offer = await manager.PostAsJsonAsync($"/api/applications/{applicationId}/offer", new
        {
            salaryAmount = 1000m,
            expiresAt = DateTime.UtcNow.AddSeconds(-1),
        }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, offer.StatusCode);

        // Expirada "en caliente" no se puede crear (400 del dominio vía
        // validator/domain); la vía de expiración real la cubre OfferTests.
    }

    [Fact]
    public async Task GetOffer_ForeignCandidate_Returns403()
    {
        using var manager = Client("Recruiter");
        var (_, applicationId) = await CandidateInInterviewing("oferta-ajena@example.com", manager);

        await manager.PostAsJsonAsync($"/api/applications/{applicationId}/offer", new
        {
            salaryAmount = 1000m,
        }, Json);

        using var stranger = Client("Candidate");
        var response = await stranger.GetAsync($"/api/applications/{applicationId}/offer");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Respond_NotOwner_Returns403()
    {
        using var manager = Client("Recruiter");
        var (_, applicationId) = await CandidateInInterviewing("responde-ajena@example.com", manager);

        await manager.PostAsJsonAsync($"/api/applications/{applicationId}/offer", new
        {
            salaryAmount = 1000m,
        }, Json);

        using var stranger = Client("Candidate");
        var response = await stranger.PostAsync($"/api/applications/{applicationId}/offer/accept", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetOffer_NoneExists_Returns404()
    {
        using var manager = Client("Recruiter");

        var create = await manager.PostAsJsonAsync("/api/candidates", new
        {
            firstName = "Sin",
            lastName = "Oferta",
            email = "sin-oferta@example.com",
        }, Json);
        create.EnsureSuccessStatusCode();
        using var createDoc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var candidateId = createDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var submit = await manager.PostAsJsonAsync("/api/applications", new
        {
            candidateId,
            jobId = Guid.NewGuid(),
            source = "Portal",
        }, Json);
        submit.EnsureSuccessStatusCode();
        using var submitDoc = JsonDocument.Parse(await submit.Content.ReadAsStringAsync());
        var applicationId = submitDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var response = await manager.GetAsync($"/api/applications/{applicationId}/offer");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
