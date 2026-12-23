namespace TKRPP.AI;

/// <summary>
/// Результат генерации: либо черновик карточки, либо код ошибки.
/// </summary>
public sealed record GenerationResult
{
    public bool IsSuccess { get; init; }

    public CardDraft? Draft { get; init; }

    public GenerationErrorCode Error { get; init; }

    public static GenerationResult Ok(CardDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return new() { IsSuccess = true, Draft = draft };
    }

    public static GenerationResult Fail(GenerationErrorCode error) =>
        new() { IsSuccess = false, Error = error };
}
