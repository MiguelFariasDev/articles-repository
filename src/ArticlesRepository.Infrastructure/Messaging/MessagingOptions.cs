namespace ArticlesRepository.Infrastructure.Messaging;

public static class MessagingOptions
{
    public const string ProviderKey = "Messaging:Provider";

    public const string RabbitMq = "RabbitMq";
    public const string Sns = "Sns";

    // "RabbitMq" no Docker, "Sns" na AWS (padrão)
    public static bool UsesRabbitMq(string? provider) =>
        string.Equals(provider, RabbitMq, StringComparison.OrdinalIgnoreCase);
}
