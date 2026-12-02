namespace ArticlesRepository.Infrastructure.Messaging;

public class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";

    // Faz o papel do tópico SNS
    public string Exchange { get; set; } = "articles.events";

    // Faz o papel da fila SQS
    public string Queue { get; set; } = "articles.pdf-processing";

    public string DeadLetterExchange { get; set; } = "articles.events.dlx";
    public string DeadLetterQueue { get; set; } = "articles.pdf-processing.dlq";

    // Mesma ideia do maxReceiveCount da SQS
    public int MaxDeliveryAttempts { get; set; } = 3;

    public ushort PrefetchCount { get; set; } = 5;
}
