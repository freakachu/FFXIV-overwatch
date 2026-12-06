using System.Globalization;
using System.Text;
using ChildSafety;
using Microsoft.Data.Sqlite;

namespace ChildSafety.Server;

public sealed class ChatRow
{
    public required DateTimeOffset Utc { get; init; }
    public required string ContentId { get; init; }
    public required string Character { get; init; }
    public required string Channel { get; init; }
    public required string Sender { get; init; }
    public required string Text { get; init; }
    public required bool Hidden { get; init; }
    public required string Direction { get; init; }

    public bool Flagged => Channels.IsDashboardFlag(this.Channel, this.Hidden);
}

public sealed class GilRow
{
    public required DateTimeOffset Utc { get; init; }
    public required string ContentId { get; init; }
    public required string Character { get; init; }
    public required long Delta { get; init; }
    public required long? Balance { get; init; }
    public required string Reason { get; init; }
    public required uint? ItemId { get; init; }
    public required string? ItemName { get; init; }
    public required uint? Quantity { get; init; }
    public required uint? PricePerUnit { get; init; }
    public required uint? Tax { get; init; }
}

public sealed class CharacterOption
{
    public required string ContentId { get; init; }
    public required string Name { get; init; }
}

public sealed class DashboardData
{
    public required IReadOnlyList<CharacterOption> Characters { get; init; }
    public required string SelectedContentId { get; init; }
    public required IReadOnlyList<ChatRow> Flags { get; init; }
    public required IReadOnlyList<ChatRow> Chat { get; init; }
    public required IReadOnlyList<GilRow> Gil { get; init; }
}

public sealed class Store : IDisposable
{
    private readonly SqliteConnection connection;
    private readonly object gate = new();

    public Store(string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
        };
        this.connection = new SqliteConnection(builder.ConnectionString);
        this.connection.Open();
        this.Execute("PRAGMA journal_mode=WAL;");
        this.Execute(
            """
            CREATE TABLE IF NOT EXISTS chat (
                id TEXT PRIMARY KEY,
                utc TEXT NOT NULL,
                content_id TEXT NOT NULL,
                character TEXT NOT NULL,
                channel TEXT NOT NULL,
                sender TEXT NOT NULL,
                text TEXT NOT NULL,
                hidden INTEGER NOT NULL,
                direction TEXT NOT NULL
            );
            """);
        this.Execute(
            """
            CREATE TABLE IF NOT EXISTS gil (
                id TEXT PRIMARY KEY,
                utc TEXT NOT NULL,
                content_id TEXT NOT NULL,
                character TEXT NOT NULL,
                delta INTEGER NOT NULL,
                balance INTEGER NULL,
                reason TEXT NOT NULL,
                item_id INTEGER NULL,
                item_name TEXT NULL,
                quantity INTEGER NULL,
                price_per_unit INTEGER NULL,
                tax INTEGER NULL
            );
            """);
    }

    public (List<Guid> Accepted, List<Guid> Rejected) SaveChat(IReadOnlyList<ChatUpload> records)
    {
        var accepted = new List<Guid>();
        var rejected = new List<Guid>();
        lock (this.gate)
        {
            using var tx = this.connection.BeginTransaction();
            foreach (var record in records)
            {
                if (!TryNormalizeChat(record, out var row))
                {
                    if (record.Id != Guid.Empty)
                        rejected.Add(record.Id);
                    continue;
                }

                using var command = this.connection.CreateCommand();
                command.Transaction = tx;
                command.CommandText =
                    """
                    INSERT INTO chat (id, utc, content_id, character, channel, sender, text, hidden, direction)
                    VALUES ($id, $utc, $contentId, $character, $channel, $sender, $text, $hidden, $direction)
                    ON CONFLICT(id) DO NOTHING;
                    """;
                Add(command, "$id", row.Id.ToString("D"));
                Add(command, "$utc", FormatUtc(row.Utc));
                Add(command, "$contentId", row.ContentId);
                Add(command, "$character", row.Character);
                Add(command, "$channel", row.Channel);
                Add(command, "$sender", row.Sender);
                Add(command, "$text", row.Text);
                Add(command, "$hidden", row.Hidden ? 1 : 0);
                Add(command, "$direction", row.Direction);
                command.ExecuteNonQuery();
                accepted.Add(row.Id);
            }

            tx.Commit();
        }

        return (accepted, rejected);
    }

    public (List<Guid> Accepted, List<Guid> Rejected) SaveGil(IReadOnlyList<GilUpload> records)
    {
        var accepted = new List<Guid>();
        var rejected = new List<Guid>();
        lock (this.gate)
        {
            using var tx = this.connection.BeginTransaction();
            foreach (var record in records)
            {
                if (!TryNormalizeGil(record, out var row))
                {
                    if (record.Id != Guid.Empty)
                        rejected.Add(record.Id);
                    continue;
                }

                using var command = this.connection.CreateCommand();
                command.Transaction = tx;
                command.CommandText =
                    """
                    INSERT INTO gil (
                        id, utc, content_id, character, delta, balance, reason,
                        item_id, item_name, quantity, price_per_unit, tax)
                    VALUES (
                        $id, $utc, $contentId, $character, $delta, $balance, $reason,
                        $itemId, $itemName, $quantity, $price, $tax)
                    ON CONFLICT(id) DO NOTHING;
                    """;
                Add(command, "$id", row.Id.ToString("D"));
                Add(command, "$utc", FormatUtc(row.Utc));
                Add(command, "$contentId", row.ContentId);
                Add(command, "$character", row.Character);
                Add(command, "$delta", row.Delta);
                Add(command, "$balance", row.Balance.HasValue ? row.Balance.Value : DBNull.Value);
                Add(command, "$reason", row.Reason);
                Add(command, "$itemId", row.ItemId.HasValue ? row.ItemId.Value : DBNull.Value);
                Add(command, "$itemName", (object?)row.ItemName ?? DBNull.Value);
                Add(command, "$quantity", row.Quantity.HasValue ? row.Quantity.Value : DBNull.Value);
                Add(command, "$price", row.PricePerUnit.HasValue ? row.PricePerUnit.Value : DBNull.Value);
                Add(command, "$tax", row.Tax.HasValue ? row.Tax.Value : DBNull.Value);
                command.ExecuteNonQuery();
                accepted.Add(row.Id);
            }

            tx.Commit();
        }

        return (accepted, rejected);
    }

    public DashboardData Load(string? selectedContentId)
    {
        lock (this.gate)
        {
            var characters = this.Characters();
            var selected = selectedContentId ?? "";
            if (selected.Length > 32 || characters.All(character => character.ContentId != selected))
                selected = "";

            return new DashboardData
            {
                Characters = characters,
                SelectedContentId = selected,
                Flags = this.ReadChat(selected, flagsOnly: true, limit: 100),
                Chat = this.ReadChat(selected, flagsOnly: false, limit: 300),
                Gil = this.ReadGil(selected, limit: 300),
            };
        }
    }

    public void Dispose() => this.connection.Dispose();

    private List<CharacterOption> Characters()
    {
        using var command = this.connection.CreateCommand();
        command.CommandText =
            """
            SELECT content_id, character, utc FROM chat
            UNION ALL
            SELECT content_id, character, utc FROM gil
            """;
        var best = new Dictionary<string, (string Name, string Utc)>(StringComparer.Ordinal);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var name = reader.GetString(1);
            var utc = reader.GetString(2);
            if (!best.TryGetValue(id, out var current) || string.CompareOrdinal(utc, current.Utc) > 0)
                best[id] = (name, utc);
        }

        return best
            .Select(pair => new CharacterOption { ContentId = pair.Key, Name = pair.Value.Name })
            .OrderBy(option => option.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private List<ChatRow> ReadChat(string contentId, bool flagsOnly, int limit)
    {
        using var command = this.connection.CreateCommand();
        var sql = new StringBuilder(
            """
            SELECT utc, content_id, character, channel, sender, text, hidden, direction
            FROM chat
            WHERE ($contentId = '' OR content_id = $contentId)
            """);
        if (flagsOnly)
        {
            sql.Append(" AND hidden = 1 AND channel IN (");
            var names = Channels.FlagChannels;
            for (var i = 0; i < names.Count; i++)
            {
                if (i > 0)
                    sql.Append(", ");
                var parameter = "$flag" + i;
                sql.Append(parameter);
                Add(command, parameter, names[i]);
            }

            sql.Append(')');
        }

        sql.Append(" ORDER BY utc DESC LIMIT $limit");
        command.CommandText = sql.ToString();
        Add(command, "$contentId", contentId);
        Add(command, "$limit", limit);

        var rows = new List<ChatRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new ChatRow
            {
                Utc = ParseUtc(reader.GetString(0)),
                ContentId = reader.GetString(1),
                Character = reader.GetString(2),
                Channel = reader.GetString(3),
                Sender = reader.GetString(4),
                Text = reader.GetString(5),
                Hidden = reader.GetInt64(6) != 0,
                Direction = reader.GetString(7),
            });
        }

        return rows;
    }

    private List<GilRow> ReadGil(string contentId, int limit)
    {
        using var command = this.connection.CreateCommand();
        command.CommandText =
            """
            SELECT utc, content_id, character, delta, balance, reason, item_id, item_name, quantity, price_per_unit, tax
            FROM gil
            WHERE ($contentId = '' OR content_id = $contentId)
            ORDER BY utc DESC
            LIMIT $limit
            """;
        Add(command, "$contentId", contentId);
        Add(command, "$limit", limit);
        var rows = new List<GilRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new GilRow
            {
                Utc = ParseUtc(reader.GetString(0)),
                ContentId = reader.GetString(1),
                Character = reader.GetString(2),
                Delta = reader.GetInt64(3),
                Balance = reader.IsDBNull(4) ? null : reader.GetInt64(4),
                Reason = reader.GetString(5),
                ItemId = reader.IsDBNull(6) ? null : (uint)reader.GetInt64(6),
                ItemName = reader.IsDBNull(7) ? null : reader.GetString(7),
                Quantity = reader.IsDBNull(8) ? null : (uint)reader.GetInt64(8),
                PricePerUnit = reader.IsDBNull(9) ? null : (uint)reader.GetInt64(9),
                Tax = reader.IsDBNull(10) ? null : (uint)reader.GetInt64(10),
            });
        }

        return rows;
    }

    private void Execute(string sql)
    {
        using var command = this.connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void Add(SqliteCommand command, string name, object value)
    {
        command.Parameters.AddWithValue(name, value);
    }

    private static bool TryNormalizeChat(ChatUpload record, out ChatUpload row)
    {
        row = record;
        if (record.Id == Guid.Empty || !PlausibleTime(record.Utc))
            return false;

        var channel = (record.Channel ?? "").Trim();
        var direction = (record.Direction ?? "").Trim();
        var text = record.Text ?? "";
        if (channel.Length is 0 or > 64 || text.Length > 8000)
            return false;
        if (direction is not (ChatDirection.Sent or ChatDirection.Received))
            return false;

        var sender = record.Sender ?? "";
        var character = record.Character ?? "";
        var contentId = record.ContentId ?? "";
        if (sender.Length > 200 || character.Length > 64 || contentId.Length > 32)
            return false;

        row = new ChatUpload
        {
            Id = record.Id,
            Utc = record.Utc.ToUniversalTime(),
            ContentId = contentId,
            Character = character,
            Channel = channel,
            Sender = sender,
            Text = text,
            Hidden = record.Hidden,
            Direction = direction,
        };
        return true;
    }

    private static bool TryNormalizeGil(GilUpload record, out GilUpload row)
    {
        row = record;
        if (record.Id == Guid.Empty || record.Delta == 0 || !PlausibleTime(record.Utc))
            return false;

        var character = record.Character ?? "";
        var contentId = record.ContentId ?? "";
        if (character.Length > 64 || contentId.Length > 32)
            return false;

        var market = string.Equals(record.Reason, Gil.MarketBoard, StringComparison.Ordinal)
            && record.ItemId is > 0
            && record.Quantity is > 0
            && record.PricePerUnit is not null
            && record.Tax is not null;

        string? itemName = null;
        if (market && !string.IsNullOrWhiteSpace(record.ItemName))
        {
            itemName = record.ItemName.Trim();
            if (itemName.Length > 200)
                itemName = itemName[..200];
        }

        row = new GilUpload
        {
            Id = record.Id,
            Utc = record.Utc.ToUniversalTime(),
            ContentId = contentId,
            Character = character,
            Delta = record.Delta,
            Balance = record.Balance is >= 0 ? record.Balance : null,
            Reason = market ? Gil.MarketBoard : Gil.Unlabeled,
            ItemId = market ? record.ItemId : null,
            ItemName = itemName,
            Quantity = market ? record.Quantity : null,
            PricePerUnit = market ? record.PricePerUnit : null,
            Tax = market ? record.Tax : null,
        };
        return true;
    }

    private static bool PlausibleTime(DateTimeOffset utc) => utc.Year is >= 2020 and <= 2100;

    private static string FormatUtc(DateTimeOffset utc) =>
        utc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseUtc(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
