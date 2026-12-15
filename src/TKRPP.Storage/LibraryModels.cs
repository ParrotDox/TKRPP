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

/// <summary>Полный снимок локальной библиотеки.</summary>
public sealed record LibrarySnapshot(IReadOnlyList<Deck> Decks, IReadOnlyList<Card> Cards);
