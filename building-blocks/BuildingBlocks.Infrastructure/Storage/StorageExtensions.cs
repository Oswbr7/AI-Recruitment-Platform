using BuildingBlocks.Application.Abstractions.Storage;
using BuildingBlocks.Infrastructure.Configuration;
using BuildingBlocks.Infrastructure.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Infrastructure.Storage;

/// <summary>
/// Registra el almacenamiento de archivos de la plataforma (CVs — Etapa 3).
/// </summary>
public static class StorageExtensions
{
    public static IServiceCollection AddPlatformStorage(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddValidatedOptions<StorageOptions>(configuration, StorageOptions.SectionName);
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        return services;
    }
}
