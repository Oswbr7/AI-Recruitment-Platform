using Amazon.S3;
using BuildingBlocks.Application.Abstractions.Storage;
using BuildingBlocks.Infrastructure.Configuration;
using BuildingBlocks.Infrastructure.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Infrastructure.Storage;

/// <summary>
/// Registra el almacenamiento de archivos de la plataforma (CVs — Etapa 3).
/// El provider se elige por config (Storage:Provider):
///   "local" (default) → LocalFileStorage (disco);
///   "s3" → S3FileStorage (requiere Storage:BucketName y credenciales AWS
///          en la cadena por defecto — env vars o instance profile).
/// </summary>
public static class StorageExtensions
{
    public static IServiceCollection AddPlatformStorage(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddValidatedOptions<StorageOptions>(configuration, StorageOptions.SectionName);

        var provider = configuration
            .GetSection(StorageOptions.SectionName)
            .GetValue<string>("Provider") ?? "local";

        if (provider.Equals("s3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client());
            services.AddSingleton<IFileStorage, S3FileStorage>();
        }
        else
        {
            services.AddSingleton<IFileStorage, LocalFileStorage>();
        }

        return services;
    }
}
