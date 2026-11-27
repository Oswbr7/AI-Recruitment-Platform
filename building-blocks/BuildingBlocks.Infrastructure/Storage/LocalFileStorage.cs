using BuildingBlocks.Application.Abstractions.Storage;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Storage;

/// <summary>
/// Almacenamiento local en disco: {LocalPath}/{ownerId}/{fileName saneado}.
/// Suficiente para dev/demo; el contrato IFileStorage permite cambiar a
/// S3/Blob sin tocar los handlers.
/// </summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _basePath;

    public LocalFileStorage(IOptions<Options.StorageOptions> options)
    {
        _basePath = Path.GetFullPath(options.Value.LocalPath);
    }

    public async Task<string> SaveAsync(
        Guid ownerId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken)
    {
        var directory = Path.Combine(_basePath, ownerId.ToString());
        Directory.CreateDirectory(directory);

        var safeName = Sanitize(fileName);
        var key = Path.Combine(ownerId.ToString(), safeName);
        var fullPath = Path.Combine(_basePath, key);

        await using var file = File.Create(fullPath);
        await content.CopyToAsync(file, cancellationToken);

        return key;
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var fullPath = Path.Combine(_basePath, storageKey);

        // Defensa contra path traversal (../../etc).
        var fullPathResolved = Path.GetFullPath(fullPath);
        if (!fullPathResolved.StartsWith(_basePath, StringComparison.OrdinalIgnoreCase))
            return Task.FromResult<Stream?>(null);

        if (!File.Exists(fullPathResolved))
            return Task.FromResult<Stream?>(null);

        Stream stream = File.OpenRead(fullPathResolved);
        return Task.FromResult<Stream?>(stream);
    }

    private static string Sanitize(string fileName)
    {
        var name = Path.GetFileName(fileName);
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');

        return name;
    }
}
