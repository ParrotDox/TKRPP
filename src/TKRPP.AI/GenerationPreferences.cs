namespace TKRPP.AI;

/// <summary>
/// Настройки генерации (US-03-03): детализация, стиль, формат вывода и пожелания пользователя.
/// </summary>
public sealed record GenerationPreferences
{
    public string DetailLevel { get; init; } = PreferenceValues.Brief;

    public string WritingStyle { get; init; } = PreferenceValues.Formal;

    public string OutputFormat { get; init; } = PreferenceValues.Conspect;

    public string UserPrompt { get; init; } = string.Empty;
}
