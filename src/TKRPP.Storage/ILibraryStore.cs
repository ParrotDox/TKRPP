namespace TKRPP.Storage;

/// <summary>
/// Интерфейс слоя хранения библиотеки колод и карточек.
/// Все изменяющие операции атомарны.
/// </summary>
public interface ILibraryStore
{
    /// <summary>Возвращает снимок всех колод и карточек.</summary>
    Task<LibrarySnapshot> GetLibraryAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Возвращает снимок библиотеки с карточками, отфильтрованными по запросу.
    /// Колоды и список ключевых слов всегда возвращаются полностью.
    /// Возвращает <see langword="null"/>, если указанная колода не найдена.
    /// </summary>
    Task<LibrarySnapshot?> SearchLibraryAsync(
        LibraryFilter filter,
        CancellationToken cancellationToken = default);

    /// <summary>Создаёт пустую колоду с заданным названием.</summary>
    Task<Deck> CreateDeckAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Заменяет состав колоды. Возвращает <see langword="null"/>, если колода
    /// или хотя бы одна карточка не найдены; в этом случае состав не меняется.
    /// </summary>
    Task<Deck?> ReplaceDeckCardsAsync(
        Guid deckId,
        IReadOnlyList<Guid> cardIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Удаляет колоду и её связи с карточками. Сами карточки и связи с другими
    /// колодами сохраняются. Возвращает <see langword="false"/>, если колоды нет.
    /// </summary>
    Task<bool> DeleteDeckAsync(Guid deckId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Сохраняет карточку и добавляет её в конец каждой выбранной колоды.
    /// Возвращает <see langword="null"/>, если хотя бы одной колоды нет;
    /// в этом случае карточка и связи не создаются.
    /// </summary>
    Task<Card?> SaveCardAsync(
        CardDraft draft,
        IReadOnlyList<Guid> deckIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Удаляет карточку из общего хранилища и всех колод.
    /// Возвращает <see langword="false"/>, если карточки нет.
    /// </summary>
    Task<bool> DeleteCardAsync(Guid cardId, CancellationToken cancellationToken = default);
}
