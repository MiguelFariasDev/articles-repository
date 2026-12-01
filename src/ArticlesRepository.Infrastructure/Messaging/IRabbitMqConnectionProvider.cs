using RabbitMQ.Client;

namespace ArticlesRepository.Infrastructure.Messaging;

public interface IRabbitMqConnectionProvider
{
    /// <summary>Conexão compartilhada (criada sob demanda) com a topologia já declarada.</summary>
    Task<IConnection> GetConnectionAsync(CancellationToken ct);

    bool IsConnected { get; }
}
