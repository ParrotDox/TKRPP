using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TKRPP.Storage;

/// <summary>
/// Хранение библиотеки в локальном файле SQLite.
/// Схема создаётся при первом открытии, соединения не пулятся, чтобы
/// файл БД можно было безопасно переоткрывать и удалять в тестах.
/// </summary>
public sealed class SqliteLibraryStore : ILibraryStore
{
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS Decks (
            Id TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Cards (
            Id TEXT NOT NULL PRIMARY KEY,
            Topic TEXT NOT NULL,
            Summary TEXT NOT NULL,
            Conspect TEXT NOT NULL,
            TasksJson TEXT NOT NULL,
            KeywordsJson TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS DeckCards (
            DeckId TEXT NOT NULL REFERENCES Decks(Id) ON DELETE CASCADE,
            CardId TEXT NOT NULL REFERENCES Cards(Id) ON DELETE CASCADE,
            Position INTEGER NOT NULL,
            PRIMARY KEY (DeckId, CardId)
        );

        CREATE INDEX IF NOT EXISTS IX_DeckCards_CardId ON DeckCards(CardId);

        CREATE TABLE IF NOT EXISTS Tags (
            Id TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL UNIQUE
        );

        CREATE TABLE IF NOT EXISTS CardTags (
            CardId TEXT NOT NULL REFERENCES Cards(Id) ON DELETE CASCADE,
            TagId TEXT NOT NULL REFERENCES Tags(Id) ON DELETE CASCADE,
            PRIMARY KEY (CardId, TagId)
        );

        CREATE TABLE IF NOT EXISTS History (
            Id TEXT NOT NULL PRIMARY KEY,
            EntityType TEXT NOT NULL,
            EntityId TEXT NOT NULL,
            Action TEXT NOT NULL,
            OccurredAt TEXT NOT NULL
        );
        """;

    private readonly string _connectionString;

    public SqliteLibraryStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var fullPath = Path.GetFullPath(databasePath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            ForeignKeys = true,
            Pooling = false
        }.ToString();

        InitializeSchema();
    }

    public async Task<LibrarySnapshot> GetLibraryAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var decks = new List<Deck>();
        var cards = new List<Card>();
        var deckCardIds = new Dictionary<Guid, List<Guid>>();

        await using (var deckCommand = CreateCommand(connection, transaction, "SELECT Id, Name FROM Decks ORDER BY rowid;"))
        await using (var reader = await deckCommand.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var id = ParseGuid(reader.GetString(0));
                decks.Add(new Deck(id, reader.GetString(1), []));
                deckCardIds[id] = [];
            }
        }

        await using (var cardsCommand = CreateCommand(
            connection,
            transaction,
            "SELECT Id, Topic, Summary, Conspect, TasksJson, KeywordsJson FROM Cards ORDER BY rowid;"))
        await using (var reader = await cardsCommand.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                cards.Add(ReadCard(reader));
            }
        }

        await using (var linksCommand = CreateCommand(
            connection,
            transaction,
            "SELECT DeckId, CardId FROM DeckCards ORDER BY DeckId, Position;"))
        await using (var reader = await linksCommand.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var deckId = ParseGuid(reader.GetString(0));
                if (deckCardIds.TryGetValue(deckId, out var ids))
                {
                    ids.Add(ParseGuid(reader.GetString(1)));
                }
            }
        }

        await transaction.CommitAsync(cancellationToken);

        var resultDecks = decks
            .Select(deck => deck with { CardIds = deckCardIds[deck.Id] })
            .ToList();

        return new LibrarySnapshot(resultDecks, cards, CollectKeywords(cards));
    }

    public async Task<LibrarySnapshot?> SearchLibraryAsync(
        LibraryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var library = await GetLibraryAsync(cancellationToken);
        IEnumerable<Card> cards = library.Cards;

        if (filter.DeckId is { } deckId)
        {
            var deck = library.Decks.FirstOrDefault(item => item.Id == deckId);
            if (deck is null)
            {
                return null;
            }

            var deckCardIds = deck.CardIds.ToHashSet();
            cards = cards.Where(card => deckCardIds.Contains(card.Id));
        }

        var tokens = SplitQuery(filter.Query);
        var keyword = filter.Keyword?.Trim();
        if (tokens.Count > 0)
        {
            cards = cards.Where(card => MatchesAllTokens(card, tokens));
        }

        if (!string.IsNullOrEmpty(keyword))
        {
            cards = cards.Where(card => card.Keywords.Any(
                item => string.Equals(item, keyword, StringComparison.OrdinalIgnoreCase)));
        }

        return library with { Cards = cards.ToArray() };
    }

    public async Task<Deck> CreateDeckAsync(string name, CancellationToken cancellationToken = default)
    {
        var deck = new Deck(Guid.NewGuid(), name, []);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = CreateCommand(
            connection,
            transaction,
            "INSERT INTO Decks (Id, Name) VALUES (@id, @name);");
        command.Parameters.AddWithValue("@id", FormatGuid(deck.Id));
        command.Parameters.AddWithValue("@name", deck.Name);
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return deck;
    }

    public async Task<Deck?> ReplaceDeckCardsAsync(
        Guid deckId,
        IReadOnlyList<Guid> cardIds,
        CancellationToken cancellationToken = default)
    {
        var uniqueCardIds = DistinctPreservingOrder(cardIds);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var deckName = await FindDeckNameAsync(connection, transaction, deckId, cancellationToken);
        if (deckName is null)
        {
            return null;
        }

        foreach (var cardId in uniqueCardIds)
        {
            if (!await ExistsAsync(connection, transaction, "Cards", cardId, cancellationToken))
            {
                return null;
            }
        }

        await using (var deleteCommand = CreateCommand(
            connection,
            transaction,
            "DELETE FROM DeckCards WHERE DeckId = @deckId;"))
        {
            deleteCommand.Parameters.AddWithValue("@deckId", FormatGuid(deckId));
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        for (var position = 0; position < uniqueCardIds.Count; position++)
        {
            await using var insertCommand = CreateCommand(
                connection,
                transaction,
                "INSERT INTO DeckCards (DeckId, CardId, Position) VALUES (@deckId, @cardId, @position);");
            insertCommand.Parameters.AddWithValue("@deckId", FormatGuid(deckId));
            insertCommand.Parameters.AddWithValue("@cardId", FormatGuid(uniqueCardIds[position]));
            insertCommand.Parameters.AddWithValue("@position", position);
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new Deck(deckId, deckName, uniqueCardIds);
    }

    public async Task<bool> DeleteDeckAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = CreateCommand(
            connection,
            "DELETE FROM Decks WHERE Id = @id;");
        command.Parameters.AddWithValue("@id", FormatGuid(deckId));
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<Card?> SaveCardAsync(
        CardDraft draft,
        IReadOnlyList<Guid> deckIds,
        CancellationToken cancellationToken = default)
    {
        var uniqueDeckIds = DistinctPreservingOrder(deckIds);
        var card = new Card(
            Guid.NewGuid(),
            draft.Topic,
            draft.Summary,
            draft.Conspect,
            draft.Tasks.ToArray(),
            draft.Keywords.ToArray());

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var deckId in uniqueDeckIds)
        {
            if (!await ExistsAsync(connection, transaction, "Decks", deckId, cancellationToken))
            {
                return null;
            }
        }

        await using (var cardCommand = CreateCommand(
            connection,
            transaction,
            """
            INSERT INTO Cards (Id, Topic, Summary, Conspect, TasksJson, KeywordsJson)
            VALUES (@id, @topic, @summary, @conspect, @tasks, @keywords);
            """))
        {
            cardCommand.Parameters.AddWithValue("@id", FormatGuid(card.Id));
            cardCommand.Parameters.AddWithValue("@topic", card.Topic);
            cardCommand.Parameters.AddWithValue("@summary", card.Summary);
            cardCommand.Parameters.AddWithValue("@conspect", card.Conspect);
            cardCommand.Parameters.AddWithValue("@tasks", JsonSerializer.Serialize(card.Tasks));
            cardCommand.Parameters.AddWithValue("@keywords", JsonSerializer.Serialize(card.Keywords));
            await cardCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var deckId in uniqueDeckIds)
        {
            await using (var positionCommand = CreateCommand(
                connection,
                transaction,
                "SELECT COALESCE(MAX(Position), -1) + 1 FROM DeckCards WHERE DeckId = @deckId;"))
            {
                positionCommand.Parameters.AddWithValue("@deckId", FormatGuid(deckId));
                var nextPosition = Convert.ToInt32(
                    await positionCommand.ExecuteScalarAsync(cancellationToken));

                await using var linkCommand = CreateCommand(
                    connection,
                    transaction,
                    "INSERT INTO DeckCards (DeckId, CardId, Position) VALUES (@deckId, @cardId, @position);");
                linkCommand.Parameters.AddWithValue("@deckId", FormatGuid(deckId));
                linkCommand.Parameters.AddWithValue("@cardId", FormatGuid(card.Id));
                linkCommand.Parameters.AddWithValue("@position", nextPosition);
                await linkCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return card;
    }

    public async Task<bool> DeleteCardAsync(Guid cardId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = CreateCommand(
            connection,
            "DELETE FROM Cards WHERE Id = @id;");
        command.Parameters.AddWithValue("@id", FormatGuid(cardId));
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private void InitializeSchema()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            pragma.ExecuteNonQuery();
        }

        using var command = connection.CreateCommand();
        command.CommandText = Schema;
        command.ExecuteNonQuery();
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        await pragma.ExecuteNonQueryAsync(cancellationToken);

        return connection;
    }

    private static SqliteCommand CreateCommand(
        SqliteConnection connection,
        string commandText)
    {
        return new SqliteCommand(commandText, connection);
    }

    private static SqliteCommand CreateCommand(
        SqliteConnection connection,
        System.Data.Common.DbTransaction transaction,
        string commandText)
    {
        var command = new SqliteCommand(commandText, connection);
        command.Transaction = (SqliteTransaction)transaction;
        return command;
    }

    private static async Task<string?> FindDeckNameAsync(
        SqliteConnection connection,
        System.Data.Common.DbTransaction transaction,
        Guid deckId,
        CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(
            connection,
            transaction,
            "SELECT Name FROM Decks WHERE Id = @id;");
        command.Parameters.AddWithValue("@id", FormatGuid(deckId));
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    private static async Task<bool> ExistsAsync(
        SqliteConnection connection,
        System.Data.Common.DbTransaction transaction,
        string table,
        Guid id,
        CancellationToken cancellationToken)
    {
        // table – only internal constants "Cards"/"Decks", never user input.
        await using var command = CreateCommand(
            connection,
            transaction,
            $"SELECT 1 FROM {table} WHERE Id = @id LIMIT 1;");
        command.Parameters.AddWithValue("@id", FormatGuid(id));
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static Card ReadCard(SqliteDataReader reader)
    {
        return new Card(
            ParseGuid(reader.GetString(0)),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            JsonSerializer.Deserialize<List<string>>(reader.GetString(4)) ?? [],
            JsonSerializer.Deserialize<List<string>>(reader.GetString(5)) ?? []);
    }

    private static List<Guid> DistinctPreservingOrder(IReadOnlyList<Guid> ids)
    {
        var seen = new HashSet<Guid>();
        var result = new List<Guid>(ids.Count);
        foreach (var id in ids)
        {
            if (seen.Add(id))
            {
                result.Add(id);
            }
        }

        return result;
    }

    private static IReadOnlyList<string> SplitQuery(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        return query.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static bool MatchesAllTokens(Card card, IReadOnlyList<string> tokens)
    {
        foreach (var token in tokens)
        {
            if (!ContainsToken(card, token))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsToken(Card card, string token) =>
        card.Topic.Contains(token, StringComparison.OrdinalIgnoreCase)
        || card.Summary.Contains(token, StringComparison.OrdinalIgnoreCase)
        || card.Conspect.Contains(token, StringComparison.OrdinalIgnoreCase)
        || card.Tasks.Any(task => task.Contains(token, StringComparison.OrdinalIgnoreCase))
        || card.Keywords.Any(keyword => keyword.Contains(token, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<string> CollectKeywords(IEnumerable<Card> cards)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var card in cards)
        {
            foreach (var keyword in card.Keywords)
            {
                if (seen.Add(keyword))
                {
                    result.Add(keyword);
                }
            }
        }

        return result;
    }

    private static string FormatGuid(Guid id) => id.ToString("D");

    private static Guid ParseGuid(string value) => Guid.Parse(value);
}
