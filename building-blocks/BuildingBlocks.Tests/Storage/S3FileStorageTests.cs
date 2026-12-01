using Amazon.S3;
using Amazon.S3.Model;
using BuildingBlocks.Infrastructure.Options;
using BuildingBlocks.Infrastructure.Storage;
using Microsoft.Extensions.Options;
using Moq;

namespace BuildingBlocks.Tests.Storage;

/// <summary>
/// S3FileStorage (provider S3 de CVs, item 20): la clave ownerId/archivo,
/// el 404 como null, y el BucketName requerido. IAmazonS3 mockeado — ningún
/// test toca AWS real.
/// </summary>
public class S3FileStorageTests
{
    private readonly Mock<IAmazonS3> _s3 = new();

    private S3FileStorage CreateStorage(string? bucketName = "test-bucket") =>
        new(_s3.Object, Options.Create(new StorageOptions
        {
            Provider = "s3",
            BucketName = bucketName,
        }));

    [Fact]
    public void Ctor_WithoutBucketName_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => CreateStorage(null));
        Assert.Contains("BucketName", ex.Message);
    }

    [Fact]
    public async Task SaveAsync_PutsObjectWithOwnerKey_AndReturnsKey()
    {
        _s3.Setup(x => x.PutObjectAsync(
                It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PutObjectResponse());

        var storage = CreateStorage();
        using var content = new MemoryStream([1, 2, 3]);
        var ownerId = Guid.NewGuid();

        var key = await storage.SaveAsync(ownerId, "mi cv.pdf", content, CancellationToken.None);

        Assert.Equal($"{ownerId}/mi cv.pdf", key);
        _s3.Verify(x => x.PutObjectAsync(
            It.Is<PutObjectRequest>(r =>
                r.BucketName == "test-bucket" && r.Key == key),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OpenReadAsync_ExistingKey_ReturnsStream()
    {
        var stream = new MemoryStream([4, 5, 6]);
        _s3.Setup(x => x.GetObjectAsync(
                "test-bucket", "owner/cv.pdf", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetObjectResponse { ResponseStream = stream });

        var storage = CreateStorage();
        var result = await storage.OpenReadAsync("owner/cv.pdf", CancellationToken.None);

        Assert.Same(stream, result);
    }

    [Fact]
    public async Task OpenReadAsync_NotFound_ReturnsNull()
    {
        _s3.Setup(x => x.GetObjectAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("Not Found")
            {
                StatusCode = System.Net.HttpStatusCode.NotFound,
            });

        var storage = CreateStorage();
        var result = await storage.OpenReadAsync("no/existe.pdf", CancellationToken.None);

        Assert.Null(result);
    }
}
