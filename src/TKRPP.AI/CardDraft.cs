namespace TKRPP.AI;

/// <summary>
/// Черновик карточки, сгенерированный ИИ. Не сохраняется до подтверждения пользователем.
/// Соответствует схеме <c>CardDraft</c> из openapi.yaml.
/// </summary>
public sealed record CardDraft
{
    public required string Topic { get; init; }

    public required string Summary { get; init; }

    public required string Conspect { get; init; }

    public required IReadOnlyList<string> Tasks { get; init; }

    public required IReadOnlyList<string> Keywords { get; init; }
}
