using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace ArticlesRepository.Worker.Services;

/// <summary>Tradução via LLM no OpenRouter (API compatível com a da OpenAI).</summary>
public class OpenRouterTranslator : ITranslator
{
    private const string DefaultModel = "deepseek/deepseek-v4.1-flash";

    private const string SystemPrompt =
        "You are a professional translator of academic texts. Translate the user's text into English. " +
        "Return only the translation, with no comments, notes, quotes or preamble.";

    private readonly HttpClient _http;
    private readonly string _model;

    public OpenRouterTranslator(HttpClient http, IConfiguration configuration)
    {
        var apiKey = configuration["OPENROUTER_API_KEY"] ?? throw new InvalidOperationException("OPENROUTER_API_KEY não configurada.");
        _model = configuration["OPENROUTER_MODEL"] is { Length: > 0 } model ? model : DefaultModel;

        _http = http;
        _http.BaseAddress = new Uri("https://openrouter.ai/api/v1/");
        _http.Timeout = TimeSpan.FromSeconds(60);
        _http.DefaultRequestHeaders.Authorization = new("Bearer", apiKey);
        _http.DefaultRequestHeaders.Add("X-Title", "Articles Repository");
    }

    public async Task<string> TranslateToEnglishAsync(string text, CancellationToken ct)
    {
        var request = new
        {
            model = _model,
            temperature = 0.1,
            messages = new[]
            {
                new { role = "system", content = SystemPrompt },
                new { role = "user", content = text }
            }
        };

        // Erro (inclusive 429) lança exceção ⇒ mensagem volta para a fila ⇒ DLQ após as tentativas.
        using var response = await _http.PostAsJsonAsync("chat/completions", request, ct);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<ChatResponse>(ct);
        var translation = body?.Choices.FirstOrDefault()?.Message.Content?.Trim();
        return string.IsNullOrEmpty(translation)
            ? throw new InvalidOperationException("Resposta do OpenRouter sem tradução.")
            : translation;
    }

    private record ChatResponse([property: JsonPropertyName("choices")] List<ChatChoice> Choices);

    private record ChatChoice([property: JsonPropertyName("message")] ChatMessage Message);

    private record ChatMessage([property: JsonPropertyName("content")] string? Content);
}
