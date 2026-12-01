using RabbitMQ.Client;

namespace ArticlesRepository.Infrastructure.Messaging;

/// <summary>
/// Topologia equivalente ao SNS → SQS (+ DLQ) da AWS:
/// <code>
/// exchange topic "articles.events" ──(article.*)──► fila quorum "articles.pdf-processing"
///                                                     │ falhou MaxDeliveryAttempts vezes
///                                                     ▼
/// exchange fanout "articles.events.dlx" ──────────► fila "articles.pdf-processing.dlq"
/// </code>
/// As declarações são idempotentes, então API e Worker podem declarar ao conectar.
/// </summary>
public static class RabbitMqTopology
{
    public static async Task DeclareAsync(IConnection connection, RabbitMqOptions options, CancellationToken ct)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await channel.ExchangeDeclareAsync(options.DeadLetterExchange, ExchangeType.Fanout, durable: true, autoDelete: false,
            cancellationToken: ct);
        await channel.QueueDeclareAsync(options.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: ct);
        await channel.QueueBindAsync(options.DeadLetterQueue, options.DeadLetterExchange, routingKey: "", cancellationToken: ct);

        await channel.ExchangeDeclareAsync(options.Exchange, ExchangeType.Topic, durable: true, autoDelete: false,
            cancellationToken: ct);
        await channel.QueueDeclareAsync(options.Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                // Rede de segurança: o Worker já manda para a DLQ após MaxDeliveryAttempts (nack sem requeue).
                ["x-delivery-limit"] = options.MaxDeliveryAttempts,
                ["x-dead-letter-exchange"] = options.DeadLetterExchange
            },
            cancellationToken: ct);
        await channel.QueueBindAsync(options.Queue, options.Exchange, routingKey: "article.*", cancellationToken: ct);
    }
}
