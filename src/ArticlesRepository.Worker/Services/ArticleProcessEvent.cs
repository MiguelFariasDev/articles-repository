using System.Text.Json;

namespace ArticlesRepository.Worker.Services;

public record ArticleProcessEvent(Guid ArticleId, string PdfS3Key)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // O SNS manda o JSON dentro do campo "Message"; no RabbitMQ o corpo já é o evento.
    public static ArticleProcessEvent Parse(string body)
    {
        using var document = JsonDocument.Parse(body);
        var payload = document.RootElement.TryGetProperty("Message", out var inner) && inner.ValueKind == JsonValueKind.String
            ? inner.GetString()!
            : body;

        return JsonSerializer.Deserialize<ArticleProcessEvent>(payload, JsonOptions)
            ?? throw new InvalidOperationException("Mensagem sem conteúdo.");
    }
}
