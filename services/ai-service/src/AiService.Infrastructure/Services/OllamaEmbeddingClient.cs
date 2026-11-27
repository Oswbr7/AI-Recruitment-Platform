using System.Net.Http.Json;
using System.Text.Json;
using AiService.Application.Abstractions.Search;
using BuildingBlocks.Application.Abstractions.AI;
using Microsoft.Extensions.Options;

namespace AiService.Infrastructure.Services;

/// <summary>
/// Cliente de embeddings contra Ollama /api/embed (E5). Modelo dedicado
/// (nomic-embed-text, 768 dims) — los modelos de chat no generan embeddings
/// en este setup.
/// </summary>
public sealed class OllamaEmbeddingClient : IEmbeddingClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly AiOptions _options;

    public OllamaEmbeddingClient(HttpClient http, IOptions<AiOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException(
                "La IA no está habilitada. Actívala con Ai:Enabled=true (ver docs/ai-roadmap.md).");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        var response = await _http.PostAsJsonAsync(
            "/api/embed",
            new { model = _options.EmbeddingModel, input = text },
            Json,
            cts.Token);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            throw new InvalidOperationException(
                $"El servicio de embeddings respondió {(int)response.StatusCode}: {body}");
        }

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));

        var embedding = doc.RootElement
            .GetProperty("embeddings")[0]
            .EnumerateArray()
            .Select(x => x.GetSingle())
            .ToArray();

        if (embedding.Length != DocumentEmbeddingDimensions.Value)
            throw new InvalidOperationException(
                $"Embedding de {embedding.Length} dims; se esperaban {DocumentEmbeddingDimensions.Value}.");

        return embedding;
    }

    private static class DocumentEmbeddingDimensions
    {
        public static readonly int Value = AiService.Domain.Entities.DocumentEmbedding.Dimensions;
    }
}
