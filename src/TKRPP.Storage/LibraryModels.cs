namespace TKRPP.Storage;

/// <summary>Колода и упорядоченный состав её карточек.</summary>
public sealed record Deck(Guid Id, string Name, IReadOnlyList<Guid> CardIds);

/// <summary>Сохранённая карточка конспекта.</summary>
public sealed record Card(
    Guid Id,
    string Topic,
    string Summary,
    string Conspect,
    IReadOnlyList<string> Tasks,
    IReadOnlyList<string> Keywords);

/// <summary>Черновик карточки до сохранения в библиотеку.</summary>
public sealed record CardDraft(
    string Topic,
    string Summary,
    string Conspect,
    IReadOnlyList<string> Tasks,
    IReadOnlyList<string> Keywords);

/// <summary>Параметры поиска и фильтрации карточек библиотеки.</summary>
public sealed record LibraryFilter(string? Query = null, Guid? DeckId = null, string? Keyword = null);

/// <summary>
/// Снимок локальной библиотеки. <see cref="Keywords"/> содержит уникальные
/// ключевые слова всех карточек и не зависит от применённых фильтров.
/// </summary>
public sealed record LibrarySnapshot(
    IReadOnlyList<Deck> Decks,
    IReadOnlyList<Card> Cards,
    IReadOnlyList<string> Keywords);
