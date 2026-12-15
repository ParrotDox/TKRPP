namespace TKRPP.AI;

/// <summary>
/// Генерация черновика карточки по тексту учебного материала.
/// Модуль отвечает за промпт, вызов LLM-провайдера и валидацию ответа;
/// сохранение карточки в его обязанности не входит.
/// </summary>
public interface ICardGenerator
{
    Task<GenerationResult> GenerateAsync(
        GenerationInput input,
        CancellationToken cancellationToken = default);
}
