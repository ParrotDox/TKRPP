using Microsoft.Data.Sqlite;

namespace TKRPP.Storage.Tests;

public sealed class SqliteLibraryStoreTests : IDisposable
{
    private readonly string _tempDirectory = Path.Combine(
        Path.GetTempPath(),
        "tkrpp-storage-tests",
        Guid.NewGuid().ToString("N"));

    private string DatabasePath => Path.Combine(_tempDirectory, "tkrpp.db");

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // The temp directory is best-effort cleanup.
        }
    }

    [Fact]
    public void Constructor_CreatesDatabaseFileAndSchema()
    {
        _ = new SqliteLibraryStore(DatabasePath);

        Assert.True(File.Exists(DatabasePath));

        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table';";
        using var reader = command.ExecuteReader();

        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            tables.Add(reader.GetString(0));
        }

        Assert.Contains("Decks", tables);
        Assert.Contains("Cards", tables);
        Assert.Contains("DeckCards", tables);
        Assert.Contains("Tags", tables);
        Assert.Contains("CardTags", tables);
        Assert.Contains("History", tables);
    }

    [Fact]
    public async Task CreateDeck_PersistsAcrossReopen()
    {
        var store = new SqliteLibraryStore(DatabasePath);
        var first = await store.CreateDeckAsync("География");
        var second = await store.CreateDeckAsync("Биология");

        var reopened = new SqliteLibraryStore(DatabasePath);
        var library = await reopened.GetLibraryAsync();

        Assert.Equal([first.Id, second.Id], library.Decks.Select(deck => deck.Id));
        Assert.Equal(["География", "Биология"], library.Decks.Select(deck => deck.Name));
        Assert.All(library.Decks, deck => Assert.Empty(deck.CardIds));
        Assert.Empty(library.Cards);
    }

    [Fact]
    public async Task SaveCard_StoresFieldsAndAppendsToSelectedDecks()
    {
        var store = new SqliteLibraryStore(DatabasePath);
        var geography = await store.CreateDeckAsync("География");
        var biology = await store.CreateDeckAsync("Биология");
        var draft = CreateDraft("Круговорот воды", "конденсация");

        var first = await store.SaveCardAsync(draft, [biology.Id, geography.Id]);
        var second = await store.SaveCardAsync(CreateDraft("Фотосинтез", "хлорофилл"), [geography.Id]);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal("Круговорот воды", first.Topic);
        Assert.Equal("Кратко: конденсация", first.Summary);
        Assert.Equal("Подробно: конденсация", first.Conspect);
        Assert.Equal(["Задание 1", "Задание 2"], first.Tasks);
        Assert.Equal(["конденсация", "вода"], first.Keywords);

        var reopened = new SqliteLibraryStore(DatabasePath);
        var library = await reopened.GetLibraryAsync();

        Assert.Equal([first.Id, second.Id], library.Cards.Select(card => card.Id));
        var storedGeography = library.Decks.Single(deck => deck.Id == geography.Id);
        var storedBiology = library.Decks.Single(deck => deck.Id == biology.Id);
        Assert.Equal([first.Id, second.Id], storedGeography.CardIds);
        Assert.Equal([first.Id], storedBiology.CardIds);
    }

    [Fact]
    public async Task SaveCard_WithMissingDeck_DoesNotSaveAnything()
    {
        var store = new SqliteLibraryStore(DatabasePath);
        var existingDeck = await store.CreateDeckAsync("География");
        var saved = await store.SaveCardAsync(CreateDraft("Первая", "ключ"), [existingDeck.Id]);
        Assert.NotNull(saved);

        var missingDeckId = Guid.NewGuid();
        var result = await store.SaveCardAsync(
            CreateDraft("Вторая", "ключ"),
            [existingDeck.Id, missingDeckId]);

        Assert.Null(result);
        var library = await store.GetLibraryAsync();
        Assert.Single(library.Cards);
        Assert.Equal(saved.Id, library.Cards[0].Id);
        Assert.Equal([saved.Id], library.Decks.Single().CardIds);
    }

    [Fact]
    public async Task SaveCard_WhenLinkInsertFails_RollsBackCardInsert()
    {
        var store = new SqliteLibraryStore(DatabasePath);
        var deck = await store.CreateDeckAsync("География");

        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            using var trigger = connection.CreateCommand();
            trigger.CommandText = """
                CREATE TRIGGER fail_deck_card_insert
                BEFORE INSERT ON DeckCards
                BEGIN
                    SELECT RAISE(ABORT, 'simulated failure');
                END;
                """;
            trigger.ExecuteNonQuery();
        }

        await Assert.ThrowsAsync<SqliteException>(
            () => store.SaveCardAsync(CreateDraft("Черновик", "ключ"), [deck.Id]));

        var library = await store.GetLibraryAsync();
        Assert.Empty(library.Cards);
        Assert.Empty(library.Decks.Single().CardIds);
    }

    [Fact]
    public async Task ReplaceDeckCards_SetsOrderClearsAndIsIdempotent()
    {
        var store = new SqliteLibraryStore(DatabasePath);
        var deck = await store.CreateDeckAsync("География");
        var first = await store.SaveCardAsync(CreateDraft("Первая", "а"), []);
        var second = await store.SaveCardAsync(CreateDraft("Вторая", "б"), []);
        var third = await store.SaveCardAsync(CreateDraft("Третья", "в"), []);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotNull(third);

        var updated = await store.ReplaceDeckCardsAsync(deck.Id, [third.Id, first.Id]);
        Assert.NotNull(updated);
        Assert.Equal([third.Id, first.Id], updated.CardIds);

        var repeated = await store.ReplaceDeckCardsAsync(deck.Id, [third.Id, first.Id]);
        Assert.NotNull(repeated);
        Assert.Equal([third.Id, first.Id], repeated.CardIds);

        var reopened = new SqliteLibraryStore(DatabasePath);
        Assert.Equal([third.Id, first.Id], (await reopened.GetLibraryAsync()).Decks.Single().CardIds);

        var cleared = await reopened.ReplaceDeckCardsAsync(deck.Id, []);
        Assert.NotNull(cleared);
        Assert.Empty(cleared.CardIds);
        Assert.Equal(3, (await reopened.GetLibraryAsync()).Cards.Count);
    }

    [Fact]
    public async Task ReplaceDeckCards_WithMissingDeckOrCard_ReturnsNullAndKeepsComposition()
    {
        var store = new SqliteLibraryStore(DatabasePath);
        var deck = await store.CreateDeckAsync("География");
        var card = await store.SaveCardAsync(CreateDraft("Первая", "а"), [deck.Id]);
        Assert.NotNull(card);

        var missingDeckResult = await store.ReplaceDeckCardsAsync(Guid.NewGuid(), [card.Id]);
        var missingCardResult = await store.ReplaceDeckCardsAsync(deck.Id, [card.Id, Guid.NewGuid()]);

        Assert.Null(missingDeckResult);
        Assert.Null(missingCardResult);
        Assert.Equal([card.Id], (await store.GetLibraryAsync()).Decks.Single().CardIds);
    }

    [Fact]
    public async Task DeleteDeck_KeepsCardsAndOtherDeckLinks()
    {
        var store = new SqliteLibraryStore(DatabasePath);
        var firstDeck = await store.CreateDeckAsync("Первая");
        var secondDeck = await store.CreateDeckAsync("Вторая");
        var card = await store.SaveCardAsync(CreateDraft("Общая", "ключ"), [firstDeck.Id, secondDeck.Id]);
        Assert.NotNull(card);

        var deleted = await store.DeleteDeckAsync(firstDeck.Id);
        var deletedAgain = await store.DeleteDeckAsync(firstDeck.Id);

        Assert.True(deleted);
        Assert.False(deletedAgain);

        var reopened = new SqliteLibraryStore(DatabasePath);
        var library = await reopened.GetLibraryAsync();
        var remainingDeck = Assert.Single(library.Decks);
        Assert.Equal(secondDeck.Id, remainingDeck.Id);
        Assert.Equal([card.Id], remainingDeck.CardIds);
        Assert.Equal([card.Id], library.Cards.Select(saved => saved.Id));
    }

    [Fact]
    public async Task DeleteCard_RemovesCardFromLibraryAndAllDecks()
    {
        var store = new SqliteLibraryStore(DatabasePath);
        var firstDeck = await store.CreateDeckAsync("Первая");
        var secondDeck = await store.CreateDeckAsync("Вторая");
        var shared = await store.SaveCardAsync(CreateDraft("Общая", "ключ"), [firstDeck.Id, secondDeck.Id]);
        var other = await store.SaveCardAsync(CreateDraft("Другая", "ключ"), [firstDeck.Id]);
        Assert.NotNull(shared);
        Assert.NotNull(other);

        var deleted = await store.DeleteCardAsync(shared.Id);
        var deletedAgain = await store.DeleteCardAsync(shared.Id);

        Assert.True(deleted);
        Assert.False(deletedAgain);

        var reopened = new SqliteLibraryStore(DatabasePath);
        var library = await reopened.GetLibraryAsync();
        Assert.Equal([other.Id], library.Cards.Select(card => card.Id));
        Assert.Equal([other.Id], library.Decks.Single(deck => deck.Id == firstDeck.Id).CardIds);
        Assert.Empty(library.Decks.Single(deck => deck.Id == secondDeck.Id).CardIds);
    }

    private static CardDraft CreateDraft(string topic, string keyword)
    {
        return new CardDraft(
            topic,
            $"Кратко: {keyword}",
            $"Подробно: {keyword}",
            ["Задание 1", "Задание 2"],
            [keyword, "вода"]);
    }
}
