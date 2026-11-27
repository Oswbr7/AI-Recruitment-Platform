namespace BuildingBlocks.Application.Abstractions.Storage;

/// <summary>
/// Almacenamiento de archivos abstraído (CVs — Etapa 3). Implementación
/// "local" (disco) hoy; S3/Azure Blob mañana sin tocar consumidores.
/// </summary>
public interface IFileStorage
{
    /// <summary>
    /// Guarda el archivo y devuelve su clave de almacenamiento (path relativo).
    /// </summary>
    Task<string> SaveAsync(
        Guid ownerId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken);

    /// <summary>Abre el archivo para lectura; null si la clave no existe.</summary>
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
}
