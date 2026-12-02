using RabbitMQ.Client;

namespace ArticlesRepository.Infrastructure.Messaging;

// Mesmo esquema do SNS + SQS com DLQ:
// articles.events (topic) -> articles.pdf-processing -> articles.events.dlx -> articles.pdf-processing.dlq
// Declarar de novo não muda nada, então a API e o Worker chamam isso ao conectar.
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
                // O Worker já controla as tentativas, isso aqui é só uma garantia a mais
                ["x-delivery-limit"] = options.MaxDeliveryAttempts,
                ["x-dead-letter-exchange"] = options.DeadLetterExchange
            },
            cancellationToken: ct);
        await channel.QueueBindAsync(options.Queue, options.Exchange, routingKey: "article.*", cancellationToken: ct);
    }
}
