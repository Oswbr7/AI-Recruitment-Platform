using Amazon.S3;
using Amazon.S3.Model;
using BuildingBlocks.Application.Abstractions.Storage;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Storage;

/// <summary>
/// Almacenamiento de archivos en Amazon S3 (o compatible: MinIO para
/// desarrollo local — ver README). Se registra cuando Storage:Provider="s3";
/// las credenciales vienen de la cadena por defecto de AWS (variables de
/// entorno AWS_ACCESS_KEY_ID/AWS_SECRET_ACCESS_KEY, o instance profile en
/// EC2/EKS). El bucket se configura con Storage:BucketName.
/// </summary>
public sealed class S3FileStorage : IFileStorage
{
    private readonly IAmazonS3 _s3;
    private readonly string _bucketName;

    public S3FileStorage(IAmazonS3 s3, IOptions<Options.StorageOptions> options)
    {
        _s3 = s3;
        _bucketName = options.Value.BucketName
            ?? throw new InvalidOperationException(
                "Storage:BucketName es requerido cuando Storage:Provider='s3'.");
    }

    public async Task<string> SaveAsync(
        Guid ownerId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken)
    {
        var key = $"{ownerId}/{Sanitize(fileName)}";

        await _s3.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                InputStream = content,
            },
            cancellationToken);

        return key;
    }

    public async Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _s3.GetObjectAsync(_bucketName, storageKey, cancellationToken);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private static string Sanitize(string fileName)
    {
        var name = Path.GetFileName(fileName);
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');

        return name;
    }
}
