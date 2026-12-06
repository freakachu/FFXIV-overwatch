namespace ChildSafety;

public sealed record PendingPurchase(
    uint ItemId,
    string ItemName,
    uint Quantity,
    uint PricePerUnit,
    uint Tax,
    DateTimeOffset At,
    bool Confirmed)
{
    public long Total => (long)this.PricePerUnit * this.Quantity + this.Tax;
}

/// <summary>
/// Labels a gil drop only when it equals the client's own market-board total (price times quantity, plus tax).
/// </summary>
public static class MarketBoardLabeler
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(20);

    public static int MatchIndex(long delta, IReadOnlyList<PendingPurchase> pending, DateTimeOffset now)
    {
        if (delta >= 0 || pending.Count == 0)
            return -1;

        var spend = -delta;
        var best = -1;
        for (var i = 0; i < pending.Count; i++)
        {
            var purchase = pending[i];
            if (now - purchase.At > Window || purchase.Total != spend)
                continue;

            if (best < 0)
            {
                best = i;
                continue;
            }

            var current = pending[best];
            var betterConfirm = purchase.Confirmed && !current.Confirmed;
            var newerTie = purchase.Confirmed == current.Confirmed && purchase.At > current.At;
            if (betterConfirm || newerTie)
                best = i;
        }

        return best;
    }

    public static int ConfirmIndex(IReadOnlyList<PendingPurchase> pending, uint itemId, uint quantity)
    {
        var best = -1;
        for (var i = 0; i < pending.Count; i++)
        {
            var purchase = pending[i];
            if (purchase.Confirmed || purchase.ItemId != itemId || purchase.Quantity != quantity)
                continue;

            if (best < 0 || purchase.At > pending[best].At)
                best = i;
        }

        return best;
    }
}
