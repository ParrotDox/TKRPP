namespace TKRPP.AI;

/// <summary>
/// Настройки OpenAI-совместимого провайдера. Секретный ключ задаётся только
/// через переменную окружения <c>Ai__ApiKey</c> и не хранится в репозитории.
/// </summary>
public sealed class AiOptions
{
    public const int MaximumTimeoutSeconds = 300;

    public string? ApiKey { get; init; }

    public string? BaseUrl { get; init; }

    public string? Model { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(MaximumTimeoutSeconds);

    public bool UseJsonMode { get; init; } = true;

    public bool LogResponses { get; init; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ApiKey) &&
        !string.IsNullOrWhiteSpace(Model) &&
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
        Timeout > TimeSpan.Zero;
}
