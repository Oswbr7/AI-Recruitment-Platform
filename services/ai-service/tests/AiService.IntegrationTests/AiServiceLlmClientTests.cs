using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Infrastructure.Services;
using Microsoft.AspNetCore.Http;

namespace AiService.IntegrationTests;

/// <summary>
/// AiServiceLlmClient (el ILlmClient gateway de BuildingBlocks): verifica
/// que postea systemPrompt/userPrompt al ai-service, PROPAGA el JWT del
/// usuario desde el HttpContext, y parsea el envelope. HttpMessageHandler
/// stub a mano (sin Moq).
/// </summary>
public class AiServiceLlmClientTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        public string? LastBody { get; private set; }

        public HttpStatusCode StatusToReturn { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(StatusToReturn)
            {
                Content = new StringContent(
                    """{ "success": true, "message": "", "data": "respuesta-del-gateway" }"""),
            };
        }
    }

    private static AiServiceLlmClient CreateClient(
        StubHandler handler,
        string? authorizationHeader)
    {
        var httpContext = new DefaultHttpContext();
        if (authorizationHeader is not null)
            httpContext.Request.Headers.Authorization = authorizationHeader;

        return new AiServiceLlmClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://ai-service:8080") },
            new HttpContextAccessor { HttpContext = httpContext },
            Microsoft.Extensions.Options.Options.Create(new AiOptions()));
    }

    [Fact]
    public async Task CompleteAsync_PostsPrompts_AndParsesEnvelope()
    {
        var handler = new StubHandler();
        var client = CreateClient(handler, authorizationHeader: null);

        var result = await client.CompleteAsync("system", "user", task: AiTask.General, cancellationToken: CancellationToken.None);

        Assert.Equal("respuesta-del-gateway", result);
        Assert.Equal("/api/llm/complete", handler.LastRequest!.RequestUri!.AbsolutePath);

        using var body = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("system", body.RootElement.GetProperty("systemPrompt").GetString());
        Assert.Equal("user", body.RootElement.GetProperty("userPrompt").GetString());
    }

    [Fact]
    public async Task CompleteAsync_SerializesTaskAsString()
    {
        var handler = new StubHandler();
        var client = CreateClient(handler, authorizationHeader: null);

        await client.CompleteAsync("s", "u", task: AiTask.CvParsing, cancellationToken: CancellationToken.None);

        using var body = JsonDocument.Parse(handler.LastBody!);
        // El contrato con el gateway es el NOMBRE del enum (string), nunca el
        // número: así el TryParse case-insensitive del gateway es estable.
        Assert.Equal("CvParsing", body.RootElement.GetProperty("task").GetString());
    }

    [Fact]
    public async Task CompleteAsync_PropagatesUserJwt()
    {
        var handler = new StubHandler();
        var client = CreateClient(handler, authorizationHeader: "Bearer token-del-usuario");

        await client.CompleteAsync("s", "u", task: AiTask.General, cancellationToken: CancellationToken.None);

        // El JWT del usuario original viaja al gateway: la llamada
        // servicio-a-servicio hereda su identidad.
        Assert.Equal("Bearer token-del-usuario",
            handler.LastRequest!.Headers.Authorization!.ToString());
    }

    [Fact]
    public async Task CompleteAsync_GatewayError_ThrowsWithStatus()
    {
        var handler = new StubHandler { StatusToReturn = HttpStatusCode.ServiceUnavailable };
        var client = CreateClient(handler, authorizationHeader: null);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.CompleteAsync("s", "u", task: AiTask.General, cancellationToken: CancellationToken.None));

        Assert.Contains("503", ex.Message);
    }
}
