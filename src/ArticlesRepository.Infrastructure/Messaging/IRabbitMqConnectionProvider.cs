using RabbitMQ.Client;

namespace ArticlesRepository.Infrastructure.Messaging;

public interface IRabbitMqConnectionProvider
{
    // Abre a conexão na primeira chamada e reaproveita nas próximas
    Task<IConnection> GetConnectionAsync(CancellationToken ct);

    bool IsConnected { get; }
}
