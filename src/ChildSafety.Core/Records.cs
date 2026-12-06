using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChildSafety;

public static class Gil
{
    public const uint ItemId = 1;
    public const string MarketBoard = "market-board";
    public const string Unlabeled = "unlabeled";
}

public static class Api
{
    public const string Chat = "/api/v1/chat";
    public const string Gil = "/api/v1/gil";
}

public static class RecordJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}

public sealed class ChatUpload
{
    public Guid Id { get; set; }
    public DateTimeOffset Utc { get; set; }
    public string ContentId { get; set; } = "";
    public string Character { get; set; } = "";
    public string Channel { get; set; } = "";
    public string Sender { get; set; } = "";
    public string Text { get; set; } = "";
    public bool Hidden { get; set; }
    public string Direction { get; set; } = "";
}

public sealed class GilUpload
{
    public Guid Id { get; set; }
    public DateTimeOffset Utc { get; set; }
    public string ContentId { get; set; } = "";
    public string Character { get; set; } = "";
    public long Delta { get; set; }
    public long? Balance { get; set; }
    public string Reason { get; set; } = Gil.Unlabeled;
    public uint? ItemId { get; set; }
    public string? ItemName { get; set; }
    public uint? Quantity { get; set; }
    public uint? PricePerUnit { get; set; }
    public uint? Tax { get; set; }
}

public sealed class ChatBatch
{
    public List<ChatUpload> Records { get; set; } = [];
}

public sealed class GilBatch
{
    public List<GilUpload> Records { get; set; } = [];
}

public sealed class AcceptResponse
{
    public List<Guid> Accepted { get; set; } = [];
    public List<Guid> Rejected { get; set; } = [];
}
