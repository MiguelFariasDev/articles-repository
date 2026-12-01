using System.Text.Json;

namespace ArticlesRepository.Worker.Services;

public record ArticleProcessEvent(Guid ArticleId, string PdfS3Key)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Lê o evento do corpo da mensagem. O SNS envelopa o JSON original no campo "Message";
    /// sem envelope (raw delivery do SNS ou RabbitMQ) usa o corpo direto.
    /// </summary>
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
