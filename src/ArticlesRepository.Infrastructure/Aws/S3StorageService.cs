using Amazon.S3;
using Amazon.S3.Model;
using ArticlesRepository.Application.Interfaces;
using ArticlesRepository.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArticlesRepository.Infrastructure.Aws;

/// <summary>Armazenamento dos PDFs via API S3: Amazon S3 na AWS ou MinIO no ambiente Docker.</summary>
public class S3StorageService : IS3StorageService
{
    public const string PresignerKey = "s3-presigner";

    private readonly IAmazonS3 _s3;
    private readonly IAmazonS3 _presigner;
    private readonly AwsOptions _options;
    private readonly string _signingEndpoint;
    private readonly ILogger<S3StorageService> _logger;

    public S3StorageService(
        IAmazonS3 s3,
        [FromKeyedServices(PresignerKey)] IAmazonS3 presigner,
        IOptions<AwsOptions> options,
        IOptions<MinioOptions> minio,
        ILogger<S3StorageService> logger)
    {
        _s3 = s3;
        _presigner = presigner;
        _options = options.Value;
        _signingEndpoint = (minio.Value.Enabled ? minio.Value.SigningEndpoint : _options.ServiceUrl) ?? "";
        _logger = logger;
    }

    public async Task<string> UploadAsync(Stream stream, string fileName, string contentType, CancellationToken ct)
    {
        var key = $"articles/{Guid.NewGuid()}-{Sanitize(fileName)}";
        try
        {
            var request = new PutObjectRequest
            {
                BucketName = _options.S3Bucket,
                Key = key,
                InputStream = stream,
                ContentType = contentType,
                AutoCloseStream = false
            };

            await _s3.PutObjectAsync(request, ct);
            _logger.LogInformation("PDF enviado ao S3: {Bucket}/{Key}", _options.S3Bucket, key);
            return key;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha no upload para o S3: {Bucket}/{Key}", _options.S3Bucket, key);
            throw;
        }
    }

    public async Task<Stream> DownloadAsync(string key, CancellationToken ct)
    {
        try
        {
            using var response = await _s3.GetObjectAsync(_options.S3Bucket, key, ct);
            var buffer = new MemoryStream();
            await response.ResponseStream.CopyToAsync(buffer, ct);
            buffer.Position = 0;
            return buffer;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha no download do S3: {Bucket}/{Key}", _options.S3Bucket, key);
            throw;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken ct)
    {
        try
        {
            await _s3.DeleteObjectAsync(_options.S3Bucket, key, ct);
            _logger.LogInformation("PDF removido do S3: {Bucket}/{Key}", _options.S3Bucket, key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao remover do S3: {Bucket}/{Key}", _options.S3Bucket, key);
            throw;
        }
    }

    public async Task<string> GetPresignedUrlAsync(string key, TimeSpan expiresIn, CancellationToken ct)
    {
        try
        {
            var request = new GetPreSignedUrlRequest
            {
                BucketName = _options.S3Bucket,
                Key = key,
                Verb = HttpVerb.GET,
                // LocalStack/MinIO em http:// precisam de URL http; na AWS real o padrão é https.
                Protocol = _signingEndpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTP : Protocol.HTTPS,
                Expires = DateTime.UtcNow.Add(expiresIn)
            };

            return await _presigner.GetPreSignedURLAsync(request);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao gerar URL pré-assinada: {Bucket}/{Key}", _options.S3Bucket, key);
            throw;
        }
    }

    private static string Sanitize(string fileName)
    {
        var name = Path.GetFileName(fileName);
        var clean = new string(name.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_').ToArray());
        return string.IsNullOrWhiteSpace(clean) ? "article.pdf" : clean;
    }
}
