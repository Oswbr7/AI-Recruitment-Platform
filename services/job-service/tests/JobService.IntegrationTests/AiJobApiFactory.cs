using BuildingBlocks.Infrastructure.Options;
using BuildingBlocks.Application.Abstractions.AI;
using JobService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JobService.IntegrationTests;

/// <summary>
/// Igual que JobServiceApiFactory pero con Ai:Enabled=true y el ILlmClient
/// reemplazado por FakeLlmClient: la API de IA se prueba de punta a punta
/// SIN depender de un LLM vivo.
/// </summary>
public sealed class AiJobApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"job-ai-it-{Guid.NewGuid()}";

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

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            RemoveOptionsConfiguration(services);
            services.RemoveAll<ApplicationDbContext>();
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            // El LLM real nunca corre en tests: Fake determinístico.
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
