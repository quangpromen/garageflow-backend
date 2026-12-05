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
    private readonly AmazonS3Client _internalClient;
    private readonly AmazonS3Client _presignClient;
    private readonly bool _presignUseHttp;

    public MinioS3StorageService(IOptions<StorageOptions> options, TimeProvider timeProvider)
    {
        _options = options.Value;
        _timeProvider = timeProvider;

        var credentials = new BasicAWSCredentials(_options.AccessKey, _options.SecretKey);

        bool internalUseHttp = _options.Endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        var internalConfig = new AmazonS3Config
        {
            ServiceURL = _options.Endpoint,
            ForcePathStyle = _options.ForcePathStyle,
            AuthenticationRegion = _options.Region,
            UseHttp = internalUseHttp,
            Timeout = TimeSpan.FromSeconds(5),
            MaxErrorRetry = 1
        };
        _internalClient = new AmazonS3Client(credentials, internalConfig);

        string effectivePublicEndpoint = string.IsNullOrWhiteSpace(_options.PublicEndpoint)
            ? _options.Endpoint
            : _options.PublicEndpoint;

        _presignUseHttp = effectivePublicEndpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        var presignConfig = new AmazonS3Config
        {
            ServiceURL = effectivePublicEndpoint,
            ForcePathStyle = _options.ForcePathStyle,
            AuthenticationRegion = _options.Region,
            UseHttp = _presignUseHttp
        };
        _presignClient = new AmazonS3Client(credentials, presignConfig);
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
            Protocol = _presignUseHttp ? Protocol.HTTP : Protocol.HTTPS
        };

        string uploadUrl = _presignClient.GetPreSignedURL(request);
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
            Protocol = _presignUseHttp ? Protocol.HTTP : Protocol.HTTPS
        };

        return _presignClient.GetPreSignedURL(request);
    }

    public async Task UploadObjectAsync(
        string objectKey,
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var stream = new MemoryStream(content, writable: false);
        var request = new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            InputStream = stream,
            ContentType = contentType,
            AutoCloseStream = false
        };

        await _internalClient.PutObjectAsync(request, cancellationToken);
    }

    public void Dispose()
    {
        _internalClient.Dispose();
        _presignClient.Dispose();
    }
}
