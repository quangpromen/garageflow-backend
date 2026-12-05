using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using GarageFlow.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace GarageFlow.Infrastructure.Storage;

public sealed class MinioS3StorageService : IObjectStorageService, IDisposable
{
    private readonly StorageOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly AmazonS3Client _s3Client;
    private readonly bool _useHttp;

    public MinioS3StorageService(IOptions<StorageOptions> options, TimeProvider timeProvider)
    {
        _options = options.Value;
        _timeProvider = timeProvider;

        string effectiveEndpoint = string.IsNullOrWhiteSpace(_options.PublicEndpoint)
            ? _options.Endpoint
            : _options.PublicEndpoint;

        _useHttp = effectiveEndpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

        var config = new AmazonS3Config
        {
            ServiceURL = effectiveEndpoint,
            ForcePathStyle = _options.ForcePathStyle,
            AuthenticationRegion = _options.Region,
            UseHttp = _useHttp
        };

        var credentials = new BasicAWSCredentials(_options.AccessKey, _options.SecretKey);
        _s3Client = new AmazonS3Client(credentials, config);
    }

    public PresignedUploadResult GeneratePresignedUploadUrl(
        string objectKey,
        string contentType,
        TimeSpan? expiry = null)
    {
        var now = _timeProvider.GetUtcNow();
        var effectiveExpiry = expiry ?? TimeSpan.FromMinutes(Math.Max(1, _options.PresignedUploadExpiryMinutes));
        var expiresAt = now.Add(effectiveExpiry);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Verb = HttpVerb.PUT,
            ContentType = contentType,
            Expires = expiresAt.UtcDateTime,
            Protocol = _useHttp ? Protocol.HTTP : Protocol.HTTPS
        };

        string uploadUrl = _s3Client.GetPreSignedURL(request);
        return new PresignedUploadResult(objectKey, uploadUrl, contentType, expiresAt);
    }

    public string GeneratePresignedReadUrl(
        string objectKey,
        TimeSpan? expiry = null)
    {
        var now = _timeProvider.GetUtcNow();
        var effectiveExpiry = expiry ?? TimeSpan.FromMinutes(Math.Max(1, _options.PresignedReadExpiryMinutes));
        var expiresAt = now.Add(effectiveExpiry);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Expires = expiresAt.UtcDateTime,
            Protocol = _useHttp ? Protocol.HTTP : Protocol.HTTPS
        };

        return _s3Client.GetPreSignedURL(request);
    }

    public void Dispose()
    {
        _s3Client.Dispose();
    }
}
