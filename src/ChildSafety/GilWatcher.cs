using System.Globalization;
using Dalamud.Game.Inventory;
using Dalamud.Game.Inventory.InventoryEventArgTypes;
using Dalamud.Game.Network.Structures;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace ChildSafety;

/// <summary>
/// Records gil movement from the currency wallet (item id 1).
/// Market board buys are labeled from the client's own purchase events.
/// Repairs, teleports, and trades stay unlabeled. Trade-window memory is not read.
/// </summary>
public sealed class GilWatcher : IDisposable
{
    private static readonly TimeSpan Hold = TimeSpan.FromSeconds(3);

    private readonly IGameInventory inventory;
    private readonly IMarketBoard market;
    private readonly IFramework framework;
    private readonly IDataManager data;
    private readonly IPlayerState player;
    private readonly IPluginLog log;
    private readonly Spool spool;
    private readonly object gate = new();
    private readonly List<PendingPurchase> pending = [];
    private readonly Timer timer;
    private WaitingDrop? waiting;

    public GilWatcher(
        IGameInventory inventory,
        IMarketBoard market,
        IFramework framework,
        IDataManager data,
        IPlayerState player,
        IPluginLog log,
        Spool spool)
    {
        this.inventory = inventory;
        this.market = market;
        this.framework = framework;
        this.data = data;
        this.player = player;
        this.log = log;
        this.spool = spool;
        this.timer = new Timer(_ => this.OnTimer(), null, 1000, 1000);
        this.market.PurchaseRequested += this.OnRequested;
        this.market.ItemPurchased += this.OnPurchased;
        this.inventory.InventoryChangedRaw += this.OnInventory;
    }

    public void Dispose()
    {
        this.market.PurchaseRequested -= this.OnRequested;
        this.market.ItemPurchased -= this.OnPurchased;
        this.inventory.InventoryChangedRaw -= this.OnInventory;
        this.timer.Change(Timeout.Infinite, Timeout.Infinite);
        lock (this.gate)
            this.FlushWaiting(DateTimeOffset.UtcNow, force: true);
        this.timer.Dispose();
    }

    private void OnRequested(IMarketBoardPurchaseHandler purchase)
    {
        var total = (long)purchase.PricePerUnit * purchase.ItemQuantity + purchase.TotalTax;
        if (purchase.ItemQuantity == 0 || total <= 0)
            return;

        var entry = new PendingPurchase(
            purchase.CatalogId,
            this.ItemLabel(purchase.CatalogId, purchase.IsHq),
            purchase.ItemQuantity,
            purchase.PricePerUnit,
            purchase.TotalTax,
            DateTimeOffset.UtcNow,
            false);

        lock (this.gate)
        {
            var now = DateTimeOffset.UtcNow;
            this.Prune(now);
            this.pending.Add(entry);
            this.TryLabelWaiting(now);
        }
    }

    private void OnPurchased(IMarketBoardPurchase purchase)
    {
        lock (this.gate)
        {
            var index = MarketBoardLabeler.ConfirmIndex(this.pending, purchase.CatalogId, purchase.ItemQuantity);
            if (index < 0)
                return;

            this.pending[index] = this.pending[index] with { Confirmed = true };
            this.TryLabelWaiting(DateTimeOffset.UtcNow);
        }
    }

    private void OnInventory(IReadOnlyCollection<InventoryEventArgs> events)
    {
        var change = ReadChange(events);
        if (change.Delta == 0)
            return;

        this.framework.RunOnFrameworkThread(() => this.Apply(change));
    }

    private void Apply(GilChange change)
    {
        var balance = this.WalletBalance() ?? change.StackBalance;
        lock (this.gate)
        {
            var now = DateTimeOffset.UtcNow;
            this.FlushWaiting(now, force: true);
            this.Prune(now);
            var index = MarketBoardLabeler.MatchIndex(change.Delta, this.pending, now);
            if (index >= 0)
            {
                var purchase = this.pending[index];
                this.pending.RemoveAt(index);
                this.Write(Guid.NewGuid(), change.Delta, balance, purchase);
            }
            else
            {
                this.waiting = new WaitingDrop(Guid.NewGuid(), now, change.Delta, balance);
            }
        }
    }

    private void OnTimer()
    {
        try
        {
            lock (this.gate)
                this.FlushWaiting(DateTimeOffset.UtcNow, force: false);
        }
        catch (Exception ex)
        {
            this.log.Warning(ex, "Could not write a gil change");
        }
    }

    private void TryLabelWaiting(DateTimeOffset now)
    {
        if (this.waiting is null)
            return;

        var index = MarketBoardLabeler.MatchIndex(this.waiting.Delta, this.pending, now);
        if (index < 0)
            return;

        var purchase = this.pending[index];
        this.pending.RemoveAt(index);
        var drop = this.waiting;
        this.waiting = null;
        this.Write(drop.Id, drop.Delta, drop.Balance, purchase);
    }

    private void FlushWaiting(DateTimeOffset now, bool force)
    {
        if (this.waiting is null)
            return;
        if (!force && now - this.waiting.At < Hold)
            return;

        var drop = this.waiting;
        this.waiting = null;
        this.Write(drop.Id, drop.Delta, drop.Balance, null);
    }

    private void Prune(DateTimeOffset now)
    {
        this.pending.RemoveAll(purchase => now - purchase.At > MarketBoardLabeler.Window);
    }

    private void Write(Guid id, long delta, long? balance, PendingPurchase? purchase)
    {
        this.spool.AppendGil(new GilUpload
        {
            Id = id,
            Utc = DateTimeOffset.UtcNow,
            ContentId = this.player.ContentId.ToString(CultureInfo.InvariantCulture),
            Character = this.player.CharacterName ?? "",
            Delta = delta,
            Balance = balance,
            Reason = purchase is null ? Gil.Unlabeled : Gil.MarketBoard,
            ItemId = purchase?.ItemId,
            ItemName = purchase?.ItemName,
            Quantity = purchase?.Quantity,
            PricePerUnit = purchase?.PricePerUnit,
            Tax = purchase?.Tax,
        });
    }

    private long? WalletBalance()
    {
        if (!this.framework.IsInFrameworkUpdateThread)
            return null;

        var items = this.inventory.GetInventoryItems(GameInventoryType.Currency);
        if (items.IsEmpty)
            return null;

        long sum = 0;
        foreach (var item in items)
        {
            if (item.ItemId == Gil.ItemId || item.BaseItemId == Gil.ItemId)
                sum += item.Quantity;
        }

        return sum;
    }

    private string ItemLabel(uint itemId, bool hq)
    {
        var name = "item " + itemId.ToString(CultureInfo.InvariantCulture);
        try
        {
            var sheet = this.data.GetExcelSheet<Item>();
            if (sheet.TryGetRow(itemId, out var row))
            {
                var text = row.Name.ExtractText();
                if (!string.IsNullOrWhiteSpace(text))
                    name = text;
            }
        }
        catch (Exception ex)
        {
            this.log.Warning(ex, "Could not read item {ItemId}", itemId);
        }

        return hq ? name + " (HQ)" : name;
    }

    private static GilChange ReadChange(IReadOnlyCollection<InventoryEventArgs> events)
    {
        long delta = 0;
        long? balance = null;
        foreach (var ev in events)
        {
            switch (ev)
            {
                case InventoryItemChangedArgs changed:
                    delta += Stack(changed.Item) - Stack(changed.OldItemState);
                    if (IsGil(changed.Item))
                        balance = changed.Item.Quantity;
                    break;
                case InventoryItemAddedArgs added:
                    delta += Stack(added.Item);
                    if (IsGil(added.Item))
                        balance = added.Item.Quantity;
                    break;
                case InventoryItemRemovedArgs removed:
                    delta -= Stack(removed.Item);
                    if (IsGil(removed.Item))
                        balance = 0;
                    break;
            }
        }

        return new GilChange(delta, balance);
    }

    private static long Stack(in GameInventoryItem item) => IsGil(item) ? item.Quantity : 0;

    private static bool IsGil(in GameInventoryItem item) =>
        item.ContainerType == GameInventoryType.Currency
        && (item.ItemId == Gil.ItemId || item.BaseItemId == Gil.ItemId);

    private readonly record struct GilChange(long Delta, long? StackBalance);

    private sealed record WaitingDrop(Guid Id, DateTimeOffset At, long Delta, long? Balance);
}
