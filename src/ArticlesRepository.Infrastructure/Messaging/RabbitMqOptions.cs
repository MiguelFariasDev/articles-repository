namespace ArticlesRepository.Infrastructure.Messaging;

/// <summary>RabbitMQ substitui o SNS/SQS no ambiente Docker (seção "RabbitMq").</summary>
public class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";

    /// <summary>Exchange (topic) onde a API publica article.created / article.updated — papel do tópico SNS.</summary>
    public string Exchange { get; set; } = "articles.events";

    /// <summary>Fila consumida pelo Worker — papel da fila SQS.</summary>
    public string Queue { get; set; } = "articles.pdf-processing";

    public string DeadLetterExchange { get; set; } = "articles.events.dlx";
    public string DeadLetterQueue { get; set; } = "articles.pdf-processing.dlq";

    /// <summary>Tentativas de processamento antes de a mensagem ir para a DLQ (equivale ao maxReceiveCount da SQS).</summary>
    public int MaxDeliveryAttempts { get; set; } = 3;

    public ushort PrefetchCount { get; set; } = 5;
}
