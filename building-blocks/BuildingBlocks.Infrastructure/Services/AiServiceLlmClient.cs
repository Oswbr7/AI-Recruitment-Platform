using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Services;

/// <summary>
/// ILlmClient que enruta las completions al ai-service (gateway LLM
/// consolidado, docs/ai-roadmap.md) en vez de llamar a Ollama directo. Se
/// registra cuando Ai:GatewayUrl tiene valor (AddPlatformAi config-driven).
///
/// El JWT del usuario se PROPAGA desde el HttpContext actual: los handlers
/// llaman a la IA dentro de un request autenticado, y el ai-service exige
/// Bearer — así la llamada servicio-a-servicio hereda la identidad (y sus
/// roles) del usuario original.
/// </summary>
public sealed class AiServiceLlmClient : ILlmClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AiOptions _options;

    public AiServiceLlmClient(
        HttpClient http,
        IHttpContextAccessor httpContextAccessor,
        IOptions<AiOptions> options)
    {
        _http = http;
        _httpContextAccessor = httpContextAccessor;
        _options = options.Value;
    }

    public async Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        AiTask task = AiTask.General,
        CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // El gateway suma su propio timeout hacia Ollama: margen de 30s.
        cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds + 30));

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/llm/complete")
        {
            // task como string: el contrato nunca depende de cómo serialice
            // números el JSON por defecto (y el gateway hace TryParse
            // case-insensitive).
            Content = JsonContent.Create(
                new { systemPrompt, userPrompt, task = task.ToString() },
                options: Json),
        };

        // Propagación del JWT del usuario original (si hay request en curso).
        var authorization = _httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authorization))
            request.Headers.TryAddWithoutValidation("Authorization", authorization);

        var response = await _http.SendAsync(request, cts.Token);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            throw new InvalidOperationException(
                $"El gateway de IA (ai-service) respondió {(int)response.StatusCode}: {body}");
        }

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));

        return doc.RootElement
            .GetProperty("data")
            .GetString()
            ?? throw new InvalidOperationException("La respuesta del gateway no contiene contenido.");
    }
}
