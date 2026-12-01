using System.Text;
using ArticlesRepository.Infrastructure.Messaging;
using ArticlesRepository.Worker.Services;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace ArticlesRepository.Worker.Workers;

/// <summary>
/// Consumidor da fila do RabbitMQ (ambiente Docker). Ack manual: a mensagem só sai da fila depois de
/// processada; em caso de erro volta para a fila e, ao exceder o x-delivery-limit, vai para a DLQ.
/// </summary>
public class RabbitMqPdfConsumer : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly IRabbitMqConnectionProvider _connections;
    private readonly RabbitMqOptions _options;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RabbitMqPdfConsumer> _logger;
    private IChannel? _channel;

    public RabbitMqPdfConsumer(
        IRabbitMqConnectionProvider connections,
        IOptions<RabbitMqOptions> options,
        IServiceScopeFactory scopeFactory,
        ILogger<RabbitMqPdfConsumer> logger)
    {
        _connections = connections;
        _options = options.Value;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _channel is null)
        {
            try
            {
                await StartConsumingAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Não foi possível consumir a fila {Queue}; nova tentativa em {Delay}s",
                    _options.Queue, RetryDelay.TotalSeconds);
                await Task.Delay(RetryDelay, ct);
            }
        }

        // O cliente recupera conexão/consumidor sozinho; aqui só aguardamos o encerramento do host.
        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Worker encerrado");
        }
    }

    private async Task StartConsumingAsync(CancellationToken ct)
    {
        var connection = await _connections.GetConnectionAsync(ct);
        var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: _options.PrefetchCount, global: false, ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleMessageAsync(channel, delivery, ct);

        await channel.BasicConsumeAsync(_options.Queue, autoAck: false, consumer, ct);
        _channel = channel;

        _logger.LogInformation("Worker iniciado; consumindo a fila {Queue} do RabbitMQ", _options.Queue);
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        var messageId = delivery.BasicProperties.MessageId ?? delivery.DeliveryTag.ToString();
        try
        {
            var evt = ArticleProcessEvent.Parse(Encoding.UTF8.GetString(delivery.Body.Span));
            _logger.LogInformation("Mensagem {MessageId} ({EventType}) recebida para o artigo {ArticleId}",
                messageId, delivery.RoutingKey, evt.ArticleId);

            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<IPdfProcessor>().ProcessAsync(evt, ct);
            }

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Encerrando: a mensagem não confirmada volta para a fila automaticamente.
        }
        catch (Exception ex)
        {
            var attempt = GetAttempt(delivery);
            var sendToDlq = attempt >= _options.MaxDeliveryAttempts;
            _logger.LogError(ex, "Falha ao processar a mensagem {MessageId} (tentativa {Attempt}/{MaxAttempts}); {Destino}",
                messageId, attempt, _options.MaxDeliveryAttempts, sendToDlq ? "enviada para a DLQ" : "será reentregue");
            try
            {
                if (!sendToDlq)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), ct); // evita reentrega imediata em loop
                }

                // requeue=false + x-dead-letter-exchange da fila ⇒ a mensagem vai para a DLQ.
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: !sendToDlq, ct);
            }
            catch (Exception nackEx) when (nackEx is not OperationCanceledException)
            {
                _logger.LogError(nackEx, "Falha ao devolver a mensagem {MessageId} para a fila", messageId);
            }
        }
    }

    /// <summary>
    /// Número da tentativa atual. Filas quorum informam em "x-acquired-count" quantas vezes a mensagem
    /// já foi entregue antes (o nack com requeue não incrementa o "x-delivery-count" no RabbitMQ 4).
    /// </summary>
    private static long GetAttempt(BasicDeliverEventArgs delivery)
    {
        var headers = delivery.BasicProperties.Headers;
        long previous = 0;
        if (headers is not null)
        {
            foreach (var name in new[] { "x-acquired-count", "x-delivery-count" })
            {
                if (headers.TryGetValue(name, out var value) && value is IConvertible)
                {
                    previous = Math.Max(previous, Convert.ToInt64(value));
                }
            }
        }

        return previous + 1;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null)
        {
            await _channel.CloseAsync(cancellationToken);
            await _channel.DisposeAsync();
        }
    }
}
