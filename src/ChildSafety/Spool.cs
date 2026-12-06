using System.Text.Json;

namespace ChildSafety;

/// <summary>
/// Local buffer. The copy the parent reads is the one on the home server.
/// </summary>
public sealed class Spool
{
    private readonly object gate = new();
    private readonly string chatPath;
    private readonly string gilPath;

    public Spool(string directory)
    {
        Directory.CreateDirectory(directory);
        this.chatPath = Path.Combine(directory, "chat.jsonl");
        this.gilPath = Path.Combine(directory, "gil.jsonl");
        this.ChatWaiting = CountLines(this.chatPath);
        this.GilWaiting = CountLines(this.gilPath);
    }

    public int ChatWaiting { get; private set; }

    public int GilWaiting { get; private set; }

    public void AppendChat(ChatUpload record) => this.Append(this.chatPath, record, chat: true);

    public void AppendGil(GilUpload record) => this.Append(this.gilPath, record, chat: false);

    public List<ChatUpload> ReadChat() => this.Read(this.chatPath, ParseChat, chat: true);

    public List<GilUpload> ReadGil() => this.Read(this.gilPath, ParseGil, chat: false);

    public void RetainChat(IReadOnlyCollection<Guid> removeIds) =>
        this.Retain(this.chatPath, removeIds, ParseChat, static record => record.Id, chat: true);

    public void RetainGil(IReadOnlyCollection<Guid> removeIds) =>
        this.Retain(this.gilPath, removeIds, ParseGil, static record => record.Id, chat: false);

    private void Append<T>(string path, T record, bool chat)
    {
        var line = JsonSerializer.Serialize(record, RecordJson.Options) + "\n";
        lock (this.gate)
        {
            File.AppendAllText(path, line);
            if (chat)
                this.ChatWaiting++;
            else
                this.GilWaiting++;
        }
    }

    private List<T> Read<T>(string path, Func<string, T?> parse, bool chat)
    {
        lock (this.gate)
        {
            var (records, dirty) = Load(path, parse);
            if (dirty)
                this.Write(path, records, chat);
            return records;
        }
    }

    private void Retain<T>(
        string path,
        IReadOnlyCollection<Guid> removeIds,
        Func<string, T?> parse,
        Func<T, Guid> id,
        bool chat)
    {
        var remove = removeIds as HashSet<Guid> ?? removeIds.ToHashSet();
        lock (this.gate)
        {
            var (records, _) = Load(path, parse);
            var keep = records.Where(record => !remove.Contains(id(record))).ToList();
            this.Write(path, keep, chat);
        }
    }

    private static (List<T> Records, bool Dirty) Load<T>(string path, Func<string, T?> parse)
    {
        var records = new List<T>();
        var dirty = false;
        if (!File.Exists(path))
            return (records, false);

        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var record = parse(line);
            if (record is null)
                dirty = true;
            else
                records.Add(record);
        }

        return (records, dirty);
    }

    private void Write<T>(string path, List<T> records, bool chat)
    {
        var temp = path + ".tmp";
        var body = records.Count == 0
            ? ""
            : string.Join('\n', records.Select(record => JsonSerializer.Serialize(record, RecordJson.Options))) + "\n";
        File.WriteAllText(temp, body);
        File.Move(temp, path, overwrite: true);
        if (chat)
            this.ChatWaiting = records.Count;
        else
            this.GilWaiting = records.Count;
    }

    private static int CountLines(string path)
    {
        if (!File.Exists(path))
            return 0;

        return File.ReadLines(path).Count(line => !string.IsNullOrWhiteSpace(line));
    }

    private static ChatUpload? ParseChat(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<ChatUpload>(line, RecordJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static GilUpload? ParseGil(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<GilUpload>(line, RecordJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
