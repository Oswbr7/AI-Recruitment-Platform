using System.ComponentModel.DataAnnotations;

namespace BuildingBlocks.Infrastructure.Options;

/// <summary>
/// Configuración del almacenamiento de archivos (CVs — Etapa 3,
/// docs/ai-roadmap.md). El placeholder del Epic-006 cobra vida:
/// provider "local" guarda en disco (dev/demo); S3/Azure Blob quedan como
/// providers futuros detras de la misma abstracción IFileStorage.
/// </summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    [Required]
    public string Provider { get; init; } = "local";

    /// <summary>Ruta base en disco para el provider "local".</summary>
    [Required]
    public string LocalPath { get; init; } = "./storage/cvs";

    [Range(1, 50)]
    public int MaxFileSizeMb { get; init; } = 10;
}
