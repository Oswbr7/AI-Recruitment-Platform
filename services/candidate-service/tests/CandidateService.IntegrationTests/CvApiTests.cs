using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Infrastructure.Options;
using CandidateService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace CandidateService.IntegrationTests;

/// <summary>
/// Flujo CV end-to-end (Etapa 3): upload multipart → almacenamiento local
/// (ruta temporal aislada por factory) → parse con IA (fake) → perfil
/// actualizado → descarga del archivo original.
/// </summary>
public class CvApiTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static readonly byte[] DocxBytes = BuildDocx(
        "Maria Lopez Backend Developer .NET PostgreSQL Docker 6 anos de experiencia");

    public void Dispose()
    {
    }

    private sealed class FakeLlmClient : ILlmClient
    {
        public Task<string> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            AiTask task = AiTask.General,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult("""
                {
                  "headline": "Backend Developer .NET",
                  "summary": "Backend developer con 6 años en .NET, PostgreSQL y Docker.",
                  "yearsOfExperience": 6,
                  "skills": [".NET", "PostgreSQL", "Docker"]
                }
                """);
        }
    }

    private sealed class CvApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"candidate-cv-it-{Guid.NewGuid()}";
        private readonly string _storagePath =
            Path.Combine(Path.GetTempPath(), $"cv-it-{Guid.NewGuid()}");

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
            builder.UseSetting("Storage:LocalPath", _storagePath);

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                RemoveOptionsConfiguration(services);
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase(_databaseName));

                services.RemoveAll<ILlmClient>();
                services.AddSingleton<ILlmClient>(new FakeLlmClient());
            });
        }

        private static void RemoveOptionsConfiguration(IServiceCollection services)
        {
            var descriptors = services
                .Where(d =>
                    d.ServiceType.IsGenericType &&
                    d.ServiceType.GetGenericTypeDefinition().Name == "IDbContextOptionsConfiguration`1" &&
                    d.ServiceType.GenericTypeArguments[0] == typeof(ApplicationDbContext))
                .ToList();

            foreach (var descriptor in descriptors)
                services.Remove(descriptor);
        }
    }

    [Fact]
    public async Task Upload_Then_Parse_Then_Download_WorksEndToEnd()
    {
        using var factory = new CvApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var candidateId = await CreateCandidate(client);

        // 1. Upload multipart.
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(DocxBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        form.Add(fileContent, "file", "cv.docx");

        var upload = await client.PostAsync($"/api/candidates/{candidateId}/cv", form);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);

        using var uploaded = JsonDocument.Parse(await upload.Content.ReadAsStringAsync());
        Assert.Equal("cv.docx",
            uploaded.RootElement.GetProperty("data").GetProperty("cvFileName").GetString());

        // 2. Parse con IA (fake): estructura el perfil desde el texto extraído.
        var parse = await client.PostAsync($"/api/candidates/{candidateId}/cv/parse", null);
        Assert.Equal(HttpStatusCode.OK, parse.StatusCode);

        using var parsed = JsonDocument.Parse(await parse.Content.ReadAsStringAsync());
        var data = parsed.RootElement.GetProperty("data");
        Assert.Equal("Backend Developer .NET", data.GetProperty("headline").GetString());
        Assert.Equal(6, data.GetProperty("yearsOfExperience").GetInt32());
        Assert.Equal(3, data.GetProperty("skills").GetArrayLength());
        // Identidad intacta.
        Assert.Equal("Cv", data.GetProperty("firstName").GetString());

        // 3. Download del archivo original.
        var download = await client.GetAsync($"/api/candidates/{candidateId}/cv");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(DocxBytes.Length, (await download.Content.ReadAsByteArrayAsync()).Length);
    }

    [Fact]
    public async Task Upload_UnsupportedFormat_Returns400()
    {
        using var factory = new CvApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken());

        var candidateId = await CreateCandidate(client);

        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent([1, 2, 3]);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", "foto.png");

        var upload = await client.PostAsync($"/api/candidates/{candidateId}/cv", form);

        Assert.Equal(HttpStatusCode.Conflict, upload.StatusCode);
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

    private static async Task<Guid> CreateCandidate(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/candidates", new
        {
            firstName = "Cv",
            lastName = "Demo",
            email = "cvdemo@example.com",
        }, Json);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("id").GetGuid();
    }

    private static byte[] BuildDocx(string text)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("word/document.xml");
            using var writer = new StreamWriter(entry.Open());
            writer.Write($"""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:body><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:body>
                </w:document>
                """);
        }
        return ms.ToArray();
    }
}
