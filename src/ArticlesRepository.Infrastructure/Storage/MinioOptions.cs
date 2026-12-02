namespace ArticlesRepository.Infrastructure.Storage;

// Com o Endpoint preenchido o cliente S3 passa a usar o MinIO.
public class MinioOptions
{
    public const string SectionName = "Minio";

    // ex.: http://minio:9000 (rede do Docker)
    public string? Endpoint { get; set; }

    // ex.: http://localhost:9000, usado para assinar os links de download
    public string? PublicEndpoint { get; set; }

    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";

    public bool Enabled => !string.IsNullOrWhiteSpace(Endpoint);

    public string SigningEndpoint => string.IsNullOrWhiteSpace(PublicEndpoint) ? Endpoint! : PublicEndpoint;
}
