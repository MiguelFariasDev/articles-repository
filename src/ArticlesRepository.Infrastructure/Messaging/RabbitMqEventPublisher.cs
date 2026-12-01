using System.Text.Json;
using ArticlesRepository.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace ArticlesRepository.Infrastructure.Messaging;

/// <summary>Publica os eventos de artigo no exchange do RabbitMQ (substitui o SnsEventPublisher).</summary>
public class RabbitMqEventPublisher : IEventPublisher
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IRabbitMqConnectionProvider _connections;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<RabbitMqEventPublisher> _logger;

    public RabbitMqEventPublisher(
        IRabbitMqConnectionProvider connections,
        IOptions<RabbitMqOptions> options,
        ILogger<RabbitMqEventPublisher> logger)
    {
        _connections = connections;
        _options = options.Value;
        _logger = logger;
    }

    public Task PublishArticleCreatedAsync(Guid articleId, string pdfS3Key, CancellationToken ct) =>
        PublishAsync("article.created", articleId, pdfS3Key, ct);

    public Task PublishArticleUpdatedAsync(Guid articleId, string pdfS3Key, CancellationToken ct) =>
        PublishAsync("article.updated", articleId, pdfS3Key, ct);

    private async Task PublishAsync(string eventType, Guid articleId, string pdfS3Key, CancellationToken ct)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new { articleId, pdfS3Key, occurredAt = DateTime.UtcNow }, JsonOptions);
        var messageId = Guid.NewGuid().ToString();

        var properties = new BasicProperties
        {
            MessageId = messageId,
            Type = eventType,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        };

        var connection = await _connections.GetConnectionAsync(ct);

        // Publisher confirms: o await só termina quando o broker confirma que gravou a mensagem.
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);

        await channel.BasicPublishAsync(_options.Exchange, routingKey: eventType, mandatory: true,
            basicProperties: properties, body: body, cancellationToken: ct);

        _logger.LogInformation("Evento {EventType} publicado no RabbitMQ para o artigo {ArticleId} (MessageId {MessageId})",
            eventType, articleId, messageId);
    }
}
