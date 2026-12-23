namespace TKRPP.Server.Contracts;

public sealed record DeckResponse(Guid Id, string Name, IReadOnlyList<Guid> CardIds);

public sealed record CardResponse(
    Guid Id,
    string Topic,
    string Summary,
    string Conspect,
    IReadOnlyList<string> Tasks,
    IReadOnlyList<string> Keywords);

public sealed record LibraryResponse(
    IReadOnlyList<DeckResponse> Decks,
    IReadOnlyList<CardResponse> Cards,
    IReadOnlyList<string> Keywords);

public sealed record DeckCreateRequest(string? Name);

public sealed record DeckCardsUpdateRequest(IReadOnlyList<string?>? CardIds);

public sealed record CardCreateRequest(CardDraftRequest? Draft, IReadOnlyList<string?>? DeckIds);

public sealed record CardDraftRequest(
    string? Topic,
    string? Summary,
    string? Conspect,
    IReadOnlyList<string?>? Tasks,
    IReadOnlyList<string?>? Keywords);
