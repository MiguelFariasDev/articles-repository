using ArticlesRepository.Infrastructure.Messaging;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ArticlesRepository.Api.Health;

public class RabbitMqHealthCheck : IHealthCheck
{
    private readonly IRabbitMqConnectionProvider _connections;

    public RabbitMqHealthCheck(IRabbitMqConnectionProvider connections)
    {
        _connections = connections;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            var connection = await _connections.GetConnectionAsync(ct);
            return connection.IsOpen ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Conexão com o RabbitMQ fechada");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("RabbitMQ indisponível", ex);
        }
    }
}
