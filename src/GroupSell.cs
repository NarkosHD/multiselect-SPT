using Comfort.Common;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;

namespace MultiSelect;

/// <summary>Puts the selected items on the trader's table. The sale itself stays with the game's Deal button.</summary>
internal static class GroupSell
{
    public static bool Applies(Item item) => Settings.GroupSell.Value && Selection.IsGroup(item);

    public static bool CanSell(Assortment trader) => !trader.TransactionInProgress && Selection.Items.Any(i => CanSell(trader, i));

    /// <summary>What the trader does not buy, or does not fit on the table, stays selected.</summary>
    public static void Run(Assortment trader)
    {
        if (!CanSell(trader)) return;
        Item? last = null;
        // Largest first, so that small items do not take the only space large enough.
        foreach (var item in Selection.Items.OrderByDescending(i => { var size = i.CalculateCellSize(); return size.X * size.Y; }))
        {
            if (!CanSell(trader, item) || trader.QuickFindTradingLocation(item) is not { } place) continue;
            trader.PrepareToSell(item, place.LocationInGrid);
            Selection.Remove(item.Id);
            last = item;
        }
        if (last != null) Singleton<GUISounds>.Instance.PlayItemSound(last.ItemSound, EInventorySoundType.pickup, false);
    }

    private static bool CanSell(Assortment trader, Item item) => item.PinLockState != EItemPinLockState.Locked && trader.CanPrepareItemToSell(item);
}
