using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TKRPP.Server.Contracts;

namespace TKRPP.Server.Tests;

public sealed class LibraryApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Startup_CreatesDatabaseFile_AndEmptyLibraryIsAvailable()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        Assert.True(File.Exists(factory.DatabasePath));

        var response = await client.GetAsync("/api/v1/library");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var library = await response.Content.ReadFromJsonAsync<LibraryResponse>();
        Assert.NotNull(library);
        Assert.Empty(library.Decks);
        Assert.Empty(library.Cards);
        Assert.Empty(library.Keywords);
    }

    [Fact]
    public async Task GetLibrary_SearchAndFilters_ReturnFilteredCardsAndFullFacets()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var firstDeck = await CreateDeckAsync(client, "Первая");
        var secondDeck = await CreateDeckAsync(client, "Вторая");
        var math = await SaveCardAsync(client, "Производная функции", "предел", [firstDeck.Id]);
        var water = await SaveCardAsync(client, "Круговорот воды", "конденсация", [secondDeck.Id]);

        var byQuery = await GetLibraryAsync(client, "?q=" + Uri.EscapeDataString("ПРОИЗВОДНАЯ"));
        Assert.Equal([math.Id], byQuery.Cards.Select(card => card.Id));
        Assert.Equal(2, byQuery.Decks.Count);
        Assert.Equal(["предел", "вода", "конденсация"], byQuery.Keywords);

        var byKeyword = await GetLibraryAsync(client, "?keyword=" + Uri.EscapeDataString("КОНДЕНСАЦИЯ"));
        Assert.Equal([water.Id], byKeyword.Cards.Select(card => card.Id));

        var byDeck = await GetLibraryAsync(client, $"?deckId={firstDeck.Id:D}");
        Assert.Equal([math.Id], byDeck.Cards.Select(card => card.Id));

        var combined = await GetLibraryAsync(
            client,
            $"?deckId={firstDeck.Id:D}&q={Uri.EscapeDataString("производная")}&keyword={Uri.EscapeDataString("предел")}");
        Assert.Equal([math.Id], combined.Cards.Select(card => card.Id));

        var emptyQuery = await GetLibraryAsync(client, "?q=%20%20&keyword=%20");
        Assert.Equal([math.Id, water.Id], emptyQuery.Cards.Select(card => card.Id));

        var noMatches = await GetLibraryAsync(client, "?q=" + Uri.EscapeDataString("нет совпадений"));
        Assert.Empty(noMatches.Cards);
        Assert.Equal(2, noMatches.Decks.Count);
        Assert.Equal(["предел", "вода", "конденсация"], noMatches.Keywords);
    }

    [Fact]
    public async Task GetLibrary_InvalidFilters_ReturnValidationOrNotFound()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var invalidDeck = await client.GetAsync("/api/v1/library?deckId=not-a-uuid");
        await AssertErrorAsync(invalidDeck, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);

        var longQuery = await client.GetAsync($"/api/v1/library?q={new string('а', 201)}");
        await AssertErrorAsync(longQuery, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);

        var longKeyword = await client.GetAsync($"/api/v1/library?keyword={new string('а', 101)}");
        await AssertErrorAsync(longKeyword, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);

        var missingDeck = await client.GetAsync($"/api/v1/library?deckId={Guid.NewGuid():D}");
        await AssertErrorAsync(missingDeck, HttpStatusCode.NotFound, ApiErrorCodes.NotFound);
    }

    [Fact]
    public async Task CreateDeck_Returns201AndTrimsName()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/decks", new { name = "  География  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var deck = await response.Content.ReadFromJsonAsync<DeckResponse>();
        Assert.NotNull(deck);
        Assert.NotEqual(Guid.Empty, deck.Id);
        Assert.Equal("География", deck.Name);
        Assert.Empty(deck.CardIds);

        var library = await GetLibraryAsync(client);
        var stored = Assert.Single(library.Decks);
        Assert.Equal(deck.Id, stored.Id);
        Assert.Equal("География", stored.Name);
    }

    [Fact]
    public async Task CreateDeck_AcceptsNameOfMaximumLength()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/decks", new { name = new string('а', 100) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CreateDeck_InvalidPayloads_ReturnValidationError()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var invalidPayloads = new[]
        {
            "{}",
            "{\"name\":null}",
            "{\"name\":\"\"}",
            "{\"name\":\"   \"}",
            $"{{\"name\":\"{new string('а', 101)}\"}}",
            "{\"name\":\"География\",\"extra\":true}",
            "{",
            "null"
        };

        foreach (var payload in invalidPayloads)
        {
            var response = await PostRawAsync(client, "/api/v1/decks", payload);

            await AssertErrorAsync(response, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);
        }

        Assert.Empty((await GetLibraryAsync(client)).Decks);
    }

    [Fact]
    public async Task SaveCard_WithDecks_Returns201AndAppearsInLibraryAndDecks()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var geography = await CreateDeckAsync(client, "География");
        var biology = await CreateDeckAsync(client, "Биология");

        var response = await client.PostAsJsonAsync("/api/v1/cards", new
        {
            draft = CreateDraftPayload("Круговорот воды", "конденсация"),
            deckIds = new[] { biology.Id, geography.Id }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var card = await response.Content.ReadFromJsonAsync<CardResponse>();
        Assert.NotNull(card);
        Assert.NotEqual(Guid.Empty, card.Id);
        Assert.Equal("Круговорот воды", card.Topic);
        Assert.Equal("Кратко: конденсация", card.Summary);
        Assert.Equal("Подробно: конденсация", card.Conspect);
        Assert.Equal(["Задание 1", "Задание 2"], card.Tasks);
        Assert.Equal(["конденсация", "вода"], card.Keywords);

        var library = await GetLibraryAsync(client);
        Assert.Equal(card.Id, Assert.Single(library.Cards).Id);
        Assert.Equal([card.Id], library.Decks.Single(deck => deck.Id == geography.Id).CardIds);
        Assert.Equal([card.Id], library.Decks.Single(deck => deck.Id == biology.Id).CardIds);
    }

    [Fact]
    public async Task SaveCard_WithEmptyDeckIds_SavesOnlyToLibrary_AndLaterCardAppends()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var deck = await CreateDeckAsync(client, "География");

        var libraryOnly = await SaveCardAsync(client, "Первая", []);
        var inDeck = await SaveCardAsync(client, "Вторая", [deck.Id]);

        var library = await GetLibraryAsync(client);
        Assert.Equal([libraryOnly.Id, inDeck.Id], library.Cards.Select(card => card.Id));
        Assert.Equal([inDeck.Id], library.Decks.Single().CardIds);
    }

    [Fact]
    public async Task SaveCard_InvalidPayloads_ReturnValidationError()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var deck = await CreateDeckAsync(client, "География");
        var id = deck.Id.ToString("D");
        var invalidPayloads = new[]
        {
            "{}",
            "{\"draft\":null,\"deckIds\":[]}",
            $"{{\"draft\":{DraftJson("", "summary", "conspect", "[\"t\"]", "[\"k\"]")},\"deckIds\":[]}}",
            $"{{\"draft\":{DraftJson("topic", "summary", "conspect", null, "[\"k\"]")},\"deckIds\":[]}}",
            $"{{\"draft\":{DraftJson("topic", "summary", "conspect", "[\"ok\",\"\"]", "[\"k\"]")},\"deckIds\":[]}}",
            $"{{\"draft\":{DraftJson("topic", "summary", "conspect", "[\"t\"]", "[null]")},\"deckIds\":[]}}",
            $"{{\"draft\":{DraftJson("topic", "summary", "conspect", "[\"t\"]", "[\"k\"]")},\"deckIds\":[\"not-a-uuid\"]}}",
            $"{{\"draft\":{DraftJson("topic", "summary", "conspect", "[\"t\"]", "[\"k\"]")},\"deckIds\":[\"{id}\",\"{id}\"]}}",
            $"{{\"draft\":{DraftJson("topic", "summary", "conspect", "[\"t\"]", "[\"k\"]")},\"deckIds\":[],\"extra\":1}}",
            $"{{\"draft\":{DraftJson("topic", "summary", "conspect", "[\"t\"]", "[\"k\"]", "\"extra\":1")},\"deckIds\":[]}}",
            "{"
        };

        foreach (var payload in invalidPayloads)
        {
            var response = await PostRawAsync(client, "/api/v1/cards", payload);

            await AssertErrorAsync(response, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);
        }

        var library = await GetLibraryAsync(client);
        Assert.Empty(library.Cards);
        Assert.Empty(library.Decks.Single().CardIds);
    }

    [Fact]
    public async Task SaveCard_WithMissingDeck_Returns404AndDoesNotSaveAnything()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var deck = await CreateDeckAsync(client, "География");
        var missingDeckId = Guid.NewGuid();

        var response = await client.PostAsJsonAsync("/api/v1/cards", new
        {
            draft = CreateDraftPayload("Круговорот воды", "конденсация"),
            deckIds = new[] { deck.Id, missingDeckId }
        });

        await AssertErrorAsync(response, HttpStatusCode.NotFound, ApiErrorCodes.NotFound);
        var library = await GetLibraryAsync(client);
        Assert.Empty(library.Cards);
        Assert.Empty(library.Decks.Single().CardIds);
    }

    [Fact]
    public async Task ReplaceDeckCards_SetsOrderIsIdempotentClearsAndKeepsCards()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var deck = await CreateDeckAsync(client, "География");
        var first = await SaveCardAsync(client, "Первая", []);
        var second = await SaveCardAsync(client, "Вторая", []);
        var third = await SaveCardAsync(client, "Третья", []);

        var updatedResponse = await client.PutAsJsonAsync(
            $"/api/v1/decks/{deck.Id}/cards",
            new { cardIds = new[] { third.Id, first.Id } });
        Assert.Equal(HttpStatusCode.OK, updatedResponse.StatusCode);
        var updated = await updatedResponse.Content.ReadFromJsonAsync<DeckResponse>();
        Assert.Equal([third.Id, first.Id], updated?.CardIds);

        var repeatedResponse = await client.PutAsJsonAsync(
            $"/api/v1/decks/{deck.Id}/cards",
            new { cardIds = new[] { third.Id, first.Id } });
        Assert.Equal(HttpStatusCode.OK, repeatedResponse.StatusCode);
        var repeated = await repeatedResponse.Content.ReadFromJsonAsync<DeckResponse>();
        Assert.Equal([third.Id, first.Id], repeated?.CardIds);

        var appended = await SaveCardAsync(client, "Четвёртая", [deck.Id]);
        Assert.Equal(
            [third.Id, first.Id, appended.Id],
            (await GetLibraryAsync(client)).Decks.Single().CardIds);

        var clearedResponse = await client.PutAsJsonAsync(
            $"/api/v1/decks/{deck.Id}/cards",
            new { cardIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.OK, clearedResponse.StatusCode);
        var cleared = await clearedResponse.Content.ReadFromJsonAsync<DeckResponse>();
        Assert.Empty(cleared?.CardIds ?? [Guid.NewGuid()]);

        var library = await GetLibraryAsync(client);
        Assert.Equal(4, library.Cards.Count);
        Assert.Empty(library.Decks.Single().CardIds);
    }

    [Fact]
    public async Task ReplaceDeckCards_InvalidPayloads_ReturnValidationError()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var deck = await CreateDeckAsync(client, "География");
        var card = await SaveCardAsync(client, "Первая", []);
        var cardId = card.Id.ToString("D");

        var invalidPathResponse = await PutRawAsync(
            client,
            "/api/v1/decks/not-a-uuid/cards",
            $"{{\"cardIds\":[\"{cardId}\"]}}");
        await AssertErrorAsync(invalidPathResponse, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);

        var invalidPayloads = new[]
        {
            "{}",
            "{\"cardIds\":null}",
            "{\"cardIds\":[\"not-a-uuid\"]}",
            $"{{\"cardIds\":[\"{cardId}\",\"{cardId}\"]}}",
            "{\"cardIds\":[],\"extra\":1}",
            "{"
        };

        foreach (var payload in invalidPayloads)
        {
            var response = await PutRawAsync(client, $"/api/v1/decks/{deck.Id}/cards", payload);

            await AssertErrorAsync(response, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);
        }
    }

    [Fact]
    public async Task ReplaceDeckCards_MissingDeckOrCard_Returns404AndKeepsComposition()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var deck = await CreateDeckAsync(client, "География");
        var card = await SaveCardAsync(client, "Первая", [deck.Id]);

        var missingCardResponse = await client.PutAsJsonAsync(
            $"/api/v1/decks/{deck.Id}/cards",
            new { cardIds = new[] { card.Id, Guid.NewGuid() } });
        await AssertErrorAsync(missingCardResponse, HttpStatusCode.NotFound, ApiErrorCodes.NotFound);

        var missingDeckResponse = await client.PutAsJsonAsync(
            $"/api/v1/decks/{Guid.NewGuid()}/cards",
            new { cardIds = new[] { card.Id } });
        await AssertErrorAsync(missingDeckResponse, HttpStatusCode.NotFound, ApiErrorCodes.NotFound);

        var library = await GetLibraryAsync(client);
        Assert.Equal([card.Id], library.Decks.Single().CardIds);
    }

    [Fact]
    public async Task DeleteDeck_RemovesDeckButKeepsCardsAndOtherDeckLinks()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var firstDeck = await CreateDeckAsync(client, "Первая");
        var secondDeck = await CreateDeckAsync(client, "Вторая");
        var card = await SaveCardAsync(client, "Общая", [firstDeck.Id, secondDeck.Id]);

        var deleteResponse = await client.DeleteAsync($"/api/v1/decks/{firstDeck.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Empty(await deleteResponse.Content.ReadAsByteArrayAsync());

        var repeatedResponse = await client.DeleteAsync($"/api/v1/decks/{firstDeck.Id}");
        await AssertErrorAsync(repeatedResponse, HttpStatusCode.NotFound, ApiErrorCodes.NotFound);

        var invalidResponse = await client.DeleteAsync("/api/v1/decks/not-a-uuid");
        await AssertErrorAsync(invalidResponse, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);

        var library = await GetLibraryAsync(client);
        var remainingDeck = Assert.Single(library.Decks);
        Assert.Equal(secondDeck.Id, remainingDeck.Id);
        Assert.Equal([card.Id], remainingDeck.CardIds);
        Assert.Equal([card.Id], library.Cards.Select(saved => saved.Id));
    }

    [Fact]
    public async Task DeleteCard_RemovesCardFromLibraryAndAllDecks()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var firstDeck = await CreateDeckAsync(client, "Первая");
        var secondDeck = await CreateDeckAsync(client, "Вторая");
        var shared = await SaveCardAsync(client, "Общая", [firstDeck.Id, secondDeck.Id]);
        var other = await SaveCardAsync(client, "Другая", [firstDeck.Id]);

        var deleteResponse = await client.DeleteAsync($"/api/v1/cards/{shared.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var repeatedResponse = await client.DeleteAsync($"/api/v1/cards/{shared.Id}");
        await AssertErrorAsync(repeatedResponse, HttpStatusCode.NotFound, ApiErrorCodes.NotFound);

        var invalidResponse = await client.DeleteAsync("/api/v1/cards/not-a-uuid");
        await AssertErrorAsync(invalidResponse, HttpStatusCode.BadRequest, ApiErrorCodes.Validation);

        var library = await GetLibraryAsync(client);
        Assert.Equal([other.Id], library.Cards.Select(card => card.Id));
        Assert.Equal([other.Id], library.Decks.Single(deck => deck.Id == firstDeck.Id).CardIds);
        Assert.Empty(library.Decks.Single(deck => deck.Id == secondDeck.Id).CardIds);
    }

    [Fact]
    public async Task Library_PersistsAcrossRestart()
    {
        var databasePath = Path.Combine(
            Path.GetTempPath(),
            "tkrpp-api-tests",
            $"{Guid.NewGuid():N}.db");

        Guid deckId;
        Guid cardId;
        try
        {
            using (var firstRun = new TestWebApplicationFactory(databasePath: databasePath))
            using (var client = firstRun.CreateClient())
            {
                var deck = await CreateDeckAsync(client, "География");
                deckId = deck.Id;
                cardId = (await SaveCardAsync(client, "Круговорот воды", [deck.Id])).Id;
            }

            using var secondRun = new TestWebApplicationFactory(databasePath: databasePath);
            using var secondClient = secondRun.CreateClient();
            var library = await GetLibraryAsync(secondClient);

            Assert.Equal(deckId, Assert.Single(library.Decks).Id);
            Assert.Equal([cardId], library.Decks.Single().CardIds);
            Assert.Equal(cardId, Assert.Single(library.Cards).Id);
        }
        finally
        {
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var path = databasePath + suffix;
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
    }

    private static async Task<DeckResponse> CreateDeckAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/decks", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DeckResponse>())!;
    }

    private static Task<CardResponse> SaveCardAsync(
        HttpClient client,
        string topic,
        IReadOnlyList<Guid> deckIds)
    {
        return SaveCardAsync(client, topic, "ключ", deckIds);
    }

    private static async Task<CardResponse> SaveCardAsync(
        HttpClient client,
        string topic,
        string keyword,
        IReadOnlyList<Guid> deckIds)
    {
        var response = await client.PostAsJsonAsync("/api/v1/cards", new
        {
            draft = CreateDraftPayload(topic, keyword),
            deckIds
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CardResponse>())!;
    }

    private static object CreateDraftPayload(string topic, string keyword)
    {
        return new
        {
            topic,
            summary = $"Кратко: {keyword}",
            conspect = $"Подробно: {keyword}",
            tasks = new[] { "Задание 1", "Задание 2" },
            keywords = new[] { keyword, "вода" }
        };
    }

    private static string DraftJson(
        string topic,
        string summary,
        string conspect,
        string? tasksJson,
        string? keywordsJson,
        string? extra = null)
    {
        var tasks = tasksJson ?? "null";
        var keywords = keywordsJson ?? "null";
        var extraPart = extra is null ? string.Empty : $",{extra}";
        return $"{{\"topic\":\"{topic}\",\"summary\":\"{summary}\",\"conspect\":\"{conspect}\",\"tasks\":{tasks},\"keywords\":{keywords}{extraPart}}}";
    }

    private static async Task<HttpResponseMessage> PostRawAsync(
        HttpClient client,
        string url,
        string json)
    {
        return await client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> PutRawAsync(
        HttpClient client,
        string url,
        string json)
    {
        return await client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));
    }

    private static Task<LibraryResponse> GetLibraryAsync(HttpClient client)
    {
        return GetLibraryAsync(client, string.Empty);
    }

    private static async Task<LibraryResponse> GetLibraryAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync("/api/v1/library" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LibraryResponse>(JsonOptions))!;
    }

    private static async Task AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal(expectedCode, error?.Error);
        Assert.False(string.IsNullOrWhiteSpace(error?.Message));
    }
}
