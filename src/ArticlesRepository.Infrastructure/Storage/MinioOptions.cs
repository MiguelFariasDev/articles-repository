namespace ArticlesRepository.Infrastructure.Storage;

/// <summary>
/// MinIO (API compatível com S3) substitui o Amazon S3 no ambiente Docker.
/// Com <see cref="Endpoint"/> preenchido o cliente S3 passa a apontar para o MinIO.
/// </summary>
public class MinioOptions
{
    public const string SectionName = "Minio";

    /// <summary>Endpoint interno usado pela API/Worker (ex.: http://minio:9000).</summary>
    public string? Endpoint { get; set; }

    /// <summary>Endpoint acessível pelo navegador, usado só para assinar as URLs de download (ex.: http://localhost:9000).</summary>
    public string? PublicEndpoint { get; set; }

    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";

    public bool Enabled => !string.IsNullOrWhiteSpace(Endpoint);

    public string SigningEndpoint => string.IsNullOrWhiteSpace(PublicEndpoint) ? Endpoint! : PublicEndpoint;
}
