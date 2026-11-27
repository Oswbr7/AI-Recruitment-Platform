using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AiService.Application.Abstractions.Search;
using AiService.Domain.Entities;
using AiService.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace AiService.IntegrationTests;

/// <summary>
/// Búsqueda semántica (E5) end-to-end SIN pgvector ni Ollama: el fake de
/// embeddings genera vectores deterministas donde textos con tokens
/// compartidos quedan cerca (semántica real de juguete), y el fake del
/// store calcula similitud coseno en memoria. Prueba todo el pipeline HTTP
/// menos el SQL de pgvector (que se verifica en vivo con Docker).
/// </summary>
public class SemanticSearchApiTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public void Dispose()
    {
    }

    /// <summary>
    /// Embedding determinista: cada token suma 1 en su dimensión (hash % 768)
    /// y se normaliza. Textos con tokens compartidos → coseno alto.
    /// </summary>
    private sealed class FakeEmbeddingClient : IEmbeddingClient
    {
        public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
        {
            var vector = new float[DocumentEmbedding.Dimensions];

            foreach (var token in text.ToLowerInvariant().Split(
                         ' ', '.', ',', ';', ':', '(', ')', '\n', '\r', '\t'))
            {
                if (token.Length < 3) continue;
                vector[Math.Abs(token.GetHashCode()) % vector.Length] += 1f;
            }

            var norm = MathF.Sqrt(vector.Sum(x => x * x));
            if (norm > 0)
                for (var i = 0; i < vector.Length; i++)
                    vector[i] /= norm;

            return Task.FromResult(vector);
        }
    }

    /// <summary>Store en memoria con coseno real (reemplaza el SQL de pgvector).</summary>
    private sealed class FakeSearchRepository : ISearchRepository
    {
        private readonly List<DocumentEmbedding> _documents = [];

        public Task<DocumentEmbedding?> GetBySourceAsync(
            string sourceType, Guid sourceId, CancellationToken cancellationToken)
        {
            return Task.FromResult(
                _documents.FirstOrDefault(x => x.SourceType == sourceType && x.SourceId == sourceId));
        }

        public Task AddAsync(DocumentEmbedding document, CancellationToken cancellationToken)
        {
            _documents.Add(document);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(DocumentEmbedding document, CancellationToken cancellationToken)
        {
            return Task.CompletedTask; // los objetos son mutables y ya están en la lista
        }

        public Task<IReadOnlyList<SearchHit>> SearchAsync(
            float[] queryEmbedding, string sourceType, int limit, CancellationToken cancellationToken)
        {
            var hits = _documents
                .Where(x => x.SourceType == sourceType)
                .Select(x => new SearchHit(
                    x.SourceId, x.SourceType, x.Text, Cosine(queryEmbedding, x.Embedding)))
                .OrderByDescending(x => x.Similarity)
                .Take(limit)
                .ToList();

            return Task.FromResult<IReadOnlyList<SearchHit>>(hits);
        }

        private static double Cosine(float[] a, float[] b)
        {
            double dot = 0, normA = 0, normB = 0;
            for (var i = 0; i < a.Length; i++)
            {
                dot += a[i] * b[i];
                normA += a[i] * a[i];
                normB += b[i] * b[i];
            }
            return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
        }
    }

    /// <summary>UoW no-op: el fake repo tiene su propia lista; el DbContext
    /// (cuyo modelo mapea Vector de pgvector, no soportado por InMemory)
    /// nunca se materializa en estos tests.</summary>
    private sealed class NoOpUnitOfWork : AiService.Domain.Repositories.IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(0);
        }
    }

    private sealed class SearchApiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Integration");

            builder.UseSetting($"Jwt:{nameof(JwtOptions.Key)}", "IntegrationTestSecretKey_Min32Chars!");
            builder.UseSetting($"Jwt:{nameof(JwtOptions.Issuer)}", "RecruitmentPlatform");
            builder.UseSetting($"Jwt:{nameof(JwtOptions.Audience)}", "RecruitmentPlatform");
            builder.UseSetting($"Cors:{nameof(CorsOptions.AllowedOrigins)}:0", "http://localhost:5173");
            builder.UseSetting("ConnectionStrings:DefaultConnection",
                "Host=localhost;Port=5432;Database=unused;Username=unused;Password=unused");
            builder.UseSetting("Ai:Enabled", "true");
            builder.UseSetting("Ai:Model", "fake-model");
            builder.UseSetting("Ai:EmbeddingModel", "fake-embed-model");

            builder.ConfigureServices(services =>
            {
                // El DbContext pgvector no aplica aquí: el store se reemplaza
                // por el fake en memoria con coseno real. Como siempre, hay
                // que quitar TAMBIÉN IDbContextOptionsConfiguration<T> (si
                // no, EF detecta Npgsql+InMemory juntos → 409 disfrazado).
                services.RemoveAll<DbContextOptions<AiServiceDbContext>>();
                RemoveOptionsConfiguration(services);
                services.RemoveAll<AiServiceDbContext>();
                services.AddDbContext<AiServiceDbContext>(options =>
                    options.UseInMemoryDatabase($"ai-it-{Guid.NewGuid()}"));

                services.RemoveAll<ISearchRepository>();
                services.AddSingleton<ISearchRepository>(new FakeSearchRepository());

                services.RemoveAll<IEmbeddingClient>();
                services.AddSingleton<IEmbeddingClient>(new FakeEmbeddingClient());

                services.RemoveAll<AiService.Domain.Repositories.IUnitOfWork>();
                services.AddScoped<AiService.Domain.Repositories.IUnitOfWork, NoOpUnitOfWork>();
            });
        }

        private static void RemoveOptionsConfiguration(IServiceCollection services)
        {
            var descriptors = services
                .Where(d =>
                    d.ServiceType.IsGenericType &&
                    d.ServiceType.GetGenericTypeDefinition().Name == "IDbContextOptionsConfiguration`1" &&
                    d.ServiceType.GenericTypeArguments[0] == typeof(AiServiceDbContext))
                .ToList();

            foreach (var descriptor in descriptors)
                services.Remove(descriptor);
        }
    }

    [Fact]
    public async Task Index_Then_Search_FindsByMeaning()
    {
        using var factory = new SearchApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var backendId = Guid.NewGuid();
        var frontendId = Guid.NewGuid();

        // 1. Indexar dos perfiles distintos.
        var index = await client.PostAsJsonAsync("/api/search/index", new
        {
            sourceType = "candidate",
            documents = new[]
            {
                new { sourceId = backendId, text = "Backend developer con experiencia en .NET PostgreSQL y Docker" },
                new { sourceId = frontendId, text = "Frontend developer especializado en React TypeScript y CSS" },
            },
        }, Json);
        var indexBody = await index.Content.ReadAsStringAsync();
        Assert.True(
            index.StatusCode == HttpStatusCode.OK,
            $"Index falló con {index.StatusCode}: {indexBody}");

        using var indexed = JsonDocument.Parse(await index.Content.ReadAsStringAsync());
        Assert.Equal(2, indexed.RootElement.GetProperty("data").GetProperty("indexed").GetInt32());

        // 2. Buscar por significado: "contenedores docker backend" debe
        //    rankear el perfil backend primero aunque no use esas palabras exactas.
        var search = await client.GetAsync("/api/search?q=backend%20docker%20containers&sourceType=candidate&limit=2");
        Assert.Equal(HttpStatusCode.OK, search.StatusCode);

        using var results = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
        var hits = results.RootElement.GetProperty("data");

        Assert.Equal(2, hits.GetArrayLength());
        Assert.Equal(backendId, hits[0].GetProperty("sourceId").GetGuid());
        Assert.True(
            hits[0].GetProperty("similarity").GetDouble() >
            hits[1].GetProperty("similarity").GetDouble(),
            "El perfil backend debe tener mayor similitud que el frontend.");
    }

    [Fact]
    public async Task Search_WithoutToken_Returns401()
    {
        using var factory = new SearchApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/search?q=test&sourceType=candidate");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string CreateToken()
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("IntegrationTestSecretKey_Min32Chars!"));
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            "RecruitmentPlatform",
            "RecruitmentPlatform",
            new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", "Recruiter") },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }
}
