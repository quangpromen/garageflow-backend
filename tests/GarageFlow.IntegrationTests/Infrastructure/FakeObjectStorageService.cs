using GarageFlow.Application.Common.Interfaces;

namespace GarageFlow.IntegrationTests.Infrastructure;

public sealed class FakeObjectStorageService(TimeProvider timeProvider) : IObjectStorageService
{
    public PresignedUploadResult GeneratePresignedUploadUrl(
        string objectKey,
        string contentType,
        TimeSpan? expiry = null)
    {
        var expiresAt = timeProvider.GetUtcNow().Add(expiry ?? TimeSpan.FromMinutes(15));
        string url = $"https://fake-minio.local/garageflow-media/{objectKey}?presigned=put&expires={expiresAt.ToUnixTimeSeconds()}";
        return new PresignedUploadResult(objectKey, url, contentType, expiresAt);
    }

    public string GeneratePresignedReadUrl(
        string objectKey,
        TimeSpan? expiry = null)
    {
        var expiresAt = timeProvider.GetUtcNow().Add(expiry ?? TimeSpan.FromMinutes(60));
        return $"https://fake-minio.local/garageflow-media/{objectKey}?presigned=get&expires={expiresAt.ToUnixTimeSeconds()}";
    }
}
