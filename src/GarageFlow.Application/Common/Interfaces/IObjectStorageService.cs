namespace GarageFlow.Application.Common.Interfaces;

public sealed record PresignedUploadResult(
    string ObjectKey,
    string UploadUrl,
    string ContentType,
    DateTimeOffset ExpiresAt);

public interface IObjectStorageService
{
    PresignedUploadResult GeneratePresignedUploadUrl(
        string objectKey,
        string contentType,
        TimeSpan? expiry = null);

    string GeneratePresignedReadUrl(
        string objectKey,
        TimeSpan? expiry = null);

    Task UploadObjectAsync(
        string objectKey,
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default);
}
