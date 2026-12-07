using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;

namespace BuildingBlocks.Infrastructure.Services;

/// <summary>
/// Cliente LLM contra Ollama (localhost:11434). format:"json" fuerza al
/// modelo a devolver JSON estricto. El timeout viene de AiOptions: los
/// modelos locales tardan ~30-60s por respuesta.
/// </summary>
public sealed class OllamaLlmClient : ILlmClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly AiOptions _options;

    public OllamaLlmClient(HttpClient http, Microsoft.Extensions.Options.IOptions<AiOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        AiTask task = AiTask.General,
        CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        var request = new
        {
            model = _options.ResolveModel(task),
            stream = false,
            format = "json",
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt },
            },
        };

        var response = await _http.PostAsJsonAsync("/api/chat", request, Json, cts.Token);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            throw new InvalidOperationException(
                $"El LLM local respondió {(int)response.StatusCode}: {body}");
        }

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));

        return doc.RootElement
            .GetProperty("message")
            .GetProperty("content")
            .GetString()
            ?? throw new InvalidOperationException("La respuesta del LLM no contiene contenido.");
    }
}
