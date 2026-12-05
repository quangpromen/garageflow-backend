namespace GarageFlow.Infrastructure.Storage;

public sealed class StorageOptions
{
    public string Endpoint { get; set; } = "http://localhost:9000";
    public string? PublicEndpoint { get; set; }
    public string AccessKey { get; set; } = "garageflow";
    public string SecretKey { get; set; } = "garageflow_minio_password";
    public string BucketName { get; set; } = "garageflow-media";
    public bool ForcePathStyle { get; set; } = true;
    public string Region { get; set; } = "us-east-1";
    public int PresignedUploadExpiryMinutes { get; set; } = 15;
    public int PresignedReadExpiryMinutes { get; set; } = 60;
}
