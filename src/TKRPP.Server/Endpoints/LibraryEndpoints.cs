using System.Text.Json;
using System.Text.Json.Serialization;
using TKRPP.Server.Contracts;
using TKRPP.Storage;

namespace TKRPP.Server.Endpoints;

/// <summary>
/// Операции библиотеки, колод и карточек из контракта openapi.yaml (T-09).
/// </summary>
public static class LibraryEndpoints
{
    private static readonly JsonSerializerOptions RequestJsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static void MapLibraryApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1");

        api.MapGet("/library", GetLibraryAsync);
        api.MapPost("/decks", CreateDeckAsync);
        api.MapDelete("/decks/{deckId}", DeleteDeckAsync);
        api.MapPut("/decks/{deckId}/cards", ReplaceDeckCardsAsync);
        api.MapPost("/cards", SaveCardAsync);
        api.MapDelete("/cards/{cardId}", DeleteCardAsync);
    }

    private static async Task<IResult> GetLibraryAsync(
        HttpContext context,
        ILibraryStore store,
        CancellationToken cancellationToken)
    {
        var query = context.Request.Query;
        var search = query["q"].ToString().Trim();
        var keyword = query["keyword"].ToString().Trim();
        var deckIdValue = query["deckId"].ToString().Trim();

        if (search.Length > 200 || keyword.Length > 100)
        {
            return ApiErrors.Validation();
        }

        Guid? deckId = null;
        if (deckIdValue.Length > 0)
        {
            if (!TryParseUuid(deckIdValue, out var parsedDeckId))
            {
                return ApiErrors.Validation();
            }

            deckId = parsedDeckId;
        }

        LibrarySnapshot? library;
        if (search.Length == 0 && keyword.Length == 0 && deckId is null)
        {
            library = await store.GetLibraryAsync(cancellationToken);
        }
        else
        {
            library = await store.SearchLibraryAsync(
                new LibraryFilter(search, deckId, keyword),
                cancellationToken);
        }

        if (library is null)
        {
            return ApiErrors.NotFound();
        }

        return Results.Ok(new LibraryResponse(
            library.Decks.Select(ToResponse).ToArray(),
            library.Cards.Select(ToResponse).ToArray(),
            library.Keywords.ToArray()));
    }

    private static async Task<IResult> CreateDeckAsync(
        HttpContext context,
        ILibraryStore store,
        CancellationToken cancellationToken)
    {
        var (ok, request) = await ReadJsonAsync<DeckCreateRequest>(context.Request, cancellationToken);
        if (!ok || request is null)
        {
            return ApiErrors.Validation();
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return ApiErrors.Validation();
        }

        var name = request.Name.Trim();
        if (name.Length > 100)
        {
            return ApiErrors.Validation();
        }

        var deck = await store.CreateDeckAsync(name, cancellationToken);
        return Results.Json(ToResponse(deck), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> DeleteDeckAsync(
        string deckId,
        ILibraryStore store,
        CancellationToken cancellationToken)
    {
        if (!TryParseUuid(deckId, out var id))
        {
            return ApiErrors.Validation();
        }

        var deleted = await store.DeleteDeckAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : ApiErrors.NotFound();
    }

    private static async Task<IResult> ReplaceDeckCardsAsync(
        string deckId,
        HttpContext context,
        ILibraryStore store,
        CancellationToken cancellationToken)
    {
        if (!TryParseUuid(deckId, out var id))
        {
            return ApiErrors.Validation();
        }

        var (ok, request) = await ReadJsonAsync<DeckCardsUpdateRequest>(context.Request, cancellationToken);
        if (!ok || request is null || !TryParseUuidList(request.CardIds, out var cardIds))
        {
            return ApiErrors.Validation();
        }

        var deck = await store.ReplaceDeckCardsAsync(id, cardIds, cancellationToken);
        return deck is null ? ApiErrors.NotFound() : Results.Ok(ToResponse(deck));
    }

    private static async Task<IResult> SaveCardAsync(
        HttpContext context,
        ILibraryStore store,
        CancellationToken cancellationToken)
    {
        var (ok, request) = await ReadJsonAsync<CardCreateRequest>(context.Request, cancellationToken);
        if (!ok || request is null)
        {
            return ApiErrors.Validation();
        }

        if (!TryValidateDraft(request.Draft, out var draft) ||
            !TryParseUuidList(request.DeckIds, out var deckIds))
        {
            return ApiErrors.Validation();
        }

        var card = await store.SaveCardAsync(draft, deckIds, cancellationToken);
        return card is null
            ? ApiErrors.NotFound()
            : Results.Json(ToResponse(card), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> DeleteCardAsync(
        string cardId,
        ILibraryStore store,
        CancellationToken cancellationToken)
    {
        if (!TryParseUuid(cardId, out var id))
        {
            return ApiErrors.Validation();
        }

        var deleted = await store.DeleteCardAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : ApiErrors.NotFound();
    }

    private static async Task<(bool Ok, T? Value)> ReadJsonAsync<T>(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var value = await JsonSerializer.DeserializeAsync<T>(
                request.Body,
                RequestJsonOptions,
                cancellationToken);
            return value is null ? (false, default) : (true, value);
        }
        catch (JsonException)
        {
            return (false, default);
        }
        catch (NotSupportedException)
        {
            return (false, default);
        }
    }

    private static bool TryParseUuidList(
        IReadOnlyList<string?>? values,
        out List<Guid> ids)
    {
        ids = [];
        if (values is null)
        {
            return false;
        }

        var seen = new HashSet<Guid>();
        foreach (var value in values)
        {
            if (!TryParseUuid(value, out var id) || !seen.Add(id))
            {
                return false;
            }

            ids.Add(id);
        }

        return true;
    }

    private static bool TryParseUuid(string? value, out Guid id)
    {
        id = Guid.Empty;
        return value is not null && Guid.TryParseExact(value, "D", out id);
    }

    private static bool TryValidateDraft(CardDraftRequest? request, out CardDraft draft)
    {
        draft = null!;
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Topic) ||
            string.IsNullOrWhiteSpace(request.Summary) ||
            string.IsNullOrWhiteSpace(request.Conspect) ||
            !TryValidateTextList(request.Tasks, out var tasks) ||
            !TryValidateTextList(request.Keywords, out var keywords))
        {
            return false;
        }

        draft = new CardDraft(
            request.Topic,
            request.Summary,
            request.Conspect,
            tasks,
            keywords);
        return true;
    }

    private static bool TryValidateTextList(
        IReadOnlyList<string?>? values,
        out string[] result)
    {
        result = [];
        if (values is null)
        {
            return false;
        }

        result = new string[values.Count];
        for (var index = 0; index < values.Count; index++)
        {
            var value = values[index];
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            result[index] = value;
        }

        return true;
    }

    private static DeckResponse ToResponse(Deck deck) =>
        new(deck.Id, deck.Name, deck.CardIds.ToArray());

    private static CardResponse ToResponse(Card card) =>
        new(card.Id, card.Topic, card.Summary, card.Conspect, card.Tasks.ToArray(), card.Keywords.ToArray());
}
