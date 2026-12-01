using Amazon;
using Amazon.DynamoDBv2;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.SimpleNotificationService;
using Amazon.SQS;
using ArticlesRepository.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace ArticlesRepository.Infrastructure.Aws;

/// <summary>Único lugar onde os clientes AWS são instanciados. Em produção usa a cadeia padrão de credenciais (IAM role).</summary>
public class AwsClientFactory
{
    private readonly AwsOptions _options;
    private readonly MinioOptions _minio;

    public AwsClientFactory(IOptions<AwsOptions> options, IOptions<MinioOptions> minio)
    {
        _options = options.Value;
        _minio = minio.Value;
    }

    public IAmazonS3 CreateS3()
    {
        if (_minio.Enabled)
        {
            return CreateMinioClient(_minio.Endpoint!);
        }

        var config = Configure(new AmazonS3Config { ForcePathStyle = _options.UseLocalStack });
        if (_options.UseLocalStack)
        {
            config.RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED;
            config.ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED;
        }

        return _options.UseLocalStack ? new AmazonS3Client(LocalCredentials(), config) : new AmazonS3Client(config);
    }

    /// <summary>
    /// Cliente usado só para assinar URLs de download. No MinIO a assinatura inclui o host,
    /// então ela é gerada com o endpoint público (acessível pelo navegador), não o interno da rede Docker.
    /// </summary>
    public IAmazonS3 CreateS3Presigner() => _minio.Enabled ? CreateMinioClient(_minio.SigningEndpoint) : CreateS3();

    public IAmazonSimpleNotificationService CreateSns()
    {
        var config = Configure(new AmazonSimpleNotificationServiceConfig());
        return _options.UseLocalStack
            ? new AmazonSimpleNotificationServiceClient(LocalCredentials(), config)
            : new AmazonSimpleNotificationServiceClient(config);
    }

    public IAmazonSQS CreateSqs()
    {
        var config = Configure(new AmazonSQSConfig());
        return _options.UseLocalStack ? new AmazonSQSClient(LocalCredentials(), config) : new AmazonSQSClient(config);
    }

    public IAmazonDynamoDB CreateDynamoDb()
    {
        var config = Configure(new AmazonDynamoDBConfig());
        if (!string.IsNullOrWhiteSpace(_options.DynamoDbServiceUrl))
        {
            config.ServiceURL = _options.DynamoDbServiceUrl;
            config.AuthenticationRegion = _options.Region;
        }

        return _options.UseLocalStack ? new AmazonDynamoDBClient(LocalCredentials(), config) : new AmazonDynamoDBClient(config);
    }

    private AmazonS3Client CreateMinioClient(string endpoint)
    {
        var config = new AmazonS3Config
        {
            ServiceURL = endpoint,
            AuthenticationRegion = _options.Region,
            ForcePathStyle = true, // MinIO usa http://host/bucket/key
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };

        return new AmazonS3Client(new BasicAWSCredentials(_minio.AccessKey, _minio.SecretKey), config);
    }

    private T Configure<T>(T config) where T : ClientConfig
    {
        if (_options.UseLocalStack)
        {
            config.ServiceURL = _options.ServiceUrl;
            config.AuthenticationRegion = _options.Region;
        }
        else
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(_options.Region);
        }

        return config;
    }

    private static BasicAWSCredentials LocalCredentials() => new("test", "test");
}
