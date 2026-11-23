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
/// Notificaciones del ciclo de vida de Applications: el recruiter mueve la
/// aplicacion, el candidato ve la notificacion (misma transaccion que el
/// cambio de estado), la marca como leida. Marcar la de OTRO usuario -> 404.
/// </summary>
public class NotificationsApiTests : IDisposable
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

    private static async Task<Guid> CreateProfileAndApply(HttpClient candidate)
    {
        await candidate.PostAsJsonAsync("/api/candidates/me", new
        {
            firstName = "Notificada",
            lastName = "Demo",
            email = "notificada@example.com",
        }, Json);

        using var profile = JsonDocument.Parse(
            await (await candidate.GetAsync("/api/candidates/me")).Content.ReadAsStringAsync());
        var candidateId = profile.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var apply = await candidate.PostAsJsonAsync("/api/applications", new
        {
            candidateId,
            jobId = Guid.NewGuid(),
            source = "Portal",
        }, Json);
        apply.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await apply.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();
    }

    private static async Task<(int Total, int Unread)> GetCounts(HttpClient client)
    {
        var response = await client.GetAsync("/api/notifications/mine");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data");
        return (
            data.GetProperty("totalCount").GetInt32(),
            data.GetProperty("unreadCount").GetInt32());
    }

    [Fact]
    public async Task TransitionByRecruiter_CreatesNotificationForCandidate()
    {
        using var candidate = ClientWithRole("Candidate");
        using var recruiter = ClientWithRole("Recruiter");

        var applicationId = await CreateProfileAndApply(candidate);

        // Sin notificaciones hasta que algo pase en la aplicacion.
        Assert.Equal((0, 0), await GetCounts(candidate));

        // El recruiter mueve la aplicacion: notificacion en la misma transaccion.
        var move = await recruiter.PostAsync($"/api/applications/{applicationId}/start-review", null);
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);

        var (total, unread) = await GetCounts(candidate);
        Assert.Equal(1, total);
        Assert.Equal(1, unread);

        using var list = JsonDocument.Parse(
            await (await candidate.GetAsync("/api/notifications/mine")).Content.ReadAsStringAsync());
        var item = list.RootElement.GetProperty("data").GetProperty("items")[0];
        Assert.Contains("Reviewing", item.GetProperty("message").GetString());
        Assert.False(item.GetProperty("isRead").GetBoolean());
    }

    [Fact]
    public async Task MarkRead_ThenUnreadDrops()
    {
        using var candidate = ClientWithRole("Candidate");
        using var recruiter = ClientWithRole("Recruiter");

        var applicationId = await CreateProfileAndApply(candidate);
        await recruiter.PostAsync($"/api/applications/{applicationId}/start-review", null);

        using var list = JsonDocument.Parse(
            await (await candidate.GetAsync("/api/notifications/mine")).Content.ReadAsStringAsync());
        var notificationId = list.RootElement
            .GetProperty("data").GetProperty("items")[0]
            .GetProperty("id").GetGuid();

        var mark = await candidate.PostAsync($"/api/notifications/{notificationId}/read", null);
        Assert.Equal(HttpStatusCode.OK, mark.StatusCode);

        Assert.Equal((1, 0), await GetCounts(candidate));
    }

    [Fact]
    public async Task MarkAllRead_ClearsUnread()
    {
        using var candidate = ClientWithRole("Candidate");
        using var recruiter = ClientWithRole("Recruiter");

        var applicationId = await CreateProfileAndApply(candidate);
        await recruiter.PostAsync($"/api/applications/{applicationId}/start-review", null);
        await recruiter.PostAsync($"/api/applications/{applicationId}/to-interviewing", null);

        Assert.Equal(2, (await GetCounts(candidate)).Unread);

        var markAll = await candidate.PostAsync("/api/notifications/read-all", null);
        Assert.Equal(HttpStatusCode.OK, markAll.StatusCode);

        Assert.Equal((2, 0), await GetCounts(candidate));
    }

    [Fact]
    public async Task MarkRead_OtherUsersNotification_Returns404()
    {
        using var candidate = ClientWithRole("Candidate");
        using var recruiter = ClientWithRole("Recruiter");

        var applicationId = await CreateProfileAndApply(candidate);
        await recruiter.PostAsync($"/api/applications/{applicationId}/start-review", null);

        using var list = JsonDocument.Parse(
            await (await candidate.GetAsync("/api/notifications/mine")).Content.ReadAsStringAsync());
        var notificationId = list.RootElement
            .GetProperty("data").GetProperty("items")[0]
            .GetProperty("id").GetGuid();

        // Otra persona (otro sub) no puede marcarla: 404, sin filtrar ids.
        using var stranger = ClientWithRole("Candidate");
        var forbidden = await stranger.PostAsync($"/api/notifications/{notificationId}/read", null);

        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
    }
}
