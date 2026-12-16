using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace TKRPP.AI;

/// <summary>
/// Клиент OpenAI-совместимого Chat Completions API с настраиваемым таймаутом,
/// валидацией ответа и преобразованием сбоев в <see cref="GenerationErrorCode"/>.
/// </summary>
public sealed class OpenAiCompatibleCardGenerator : ICardGenerator
{
    private readonly HttpClient _httpClient;
    private readonly AiOptions _options;
    private readonly ILogger<OpenAiCompatibleCardGenerator> _logger;

    public OpenAiCompatibleCardGenerator(
        HttpClient httpClient, AiOptions options, ILogger<OpenAiCompatibleCardGenerator>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        _httpClient = httpClient;
        _options = options;
        _logger = logger ?? NullLogger<OpenAiCompatibleCardGenerator>.Instance;
    }

    public async Task<GenerationResult> GenerateAsync(
        GenerationInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!_options.IsConfigured)
        {
            return GenerationResult.Fail(GenerationErrorCode.NotConfigured);
        }

        var messages = PromptBuilder.Build(input);
        var payload = BuildPayload(messages);
        var endpoint = new Uri(_options.BaseUrl!.TrimEnd('/') + "/chat/completions");

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        request.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_options.Timeout);

        try
        {
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                return GenerationResult.Fail(GenerationErrorCode.Network);
            }

            var body = await response.Content.ReadAsStringAsync(timeoutCts.Token);
            if (_options.LogResponses)
            {
                _logger.LogInformation("AI response from {Model} ({OutputFormat}, {DetailLevel}):\n{ResponseBody}",
                    _options.Model, input.Preferences.OutputFormat, input.Preferences.DetailLevel, body);
            }

            if (!AiResponseParser.TryParse(body, input.Preferences.OutputFormat, out var draft))
            {
                return GenerationResult.Fail(GenerationErrorCode.InvalidResponse);
            }

            return GenerationResult.Ok(draft);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return GenerationResult.Fail(GenerationErrorCode.Timeout);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return GenerationResult.Fail(GenerationErrorCode.Network);
        }
    }

    private Dictionary<string, object?> BuildPayload(PromptMessages messages)
    {
        var payload = new Dictionary<string, object?>
        {
            ["model"] = _options.Model,
            ["messages"] = new object[]
            {
                new { role = "system", content = messages.System },
                new { role = "user", content = messages.User }
            },
            ["temperature"] = 0.2
        };

        if (_options.UseJsonMode)
        {
            payload["response_format"] = new { type = "json_object" };
        }

        return payload;
    }
}
