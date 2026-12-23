namespace TKRPP.AI;

/// <summary>
/// Коды ошибок модуля генерации. Сервер преобразует их в коды API из openapi.yaml.
/// </summary>
public enum GenerationErrorCode
{
    None = 0,
    NotConfigured,
    Network,
    InvalidResponse,
    Timeout
}
