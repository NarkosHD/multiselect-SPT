using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using UnityEngine;

namespace MultiSelect;

/// <summary>Exchanges the dragged item with the one it is dropped on, using the game's own Swap operation.</summary>
internal static class Swap
{
    public static bool Paused { get; set; }

    /// <summary>Turns a drop the game refuses into a swap, when one is possible. The original result stays otherwise.</summary>
    public static bool TryReplace(ItemController controller, DragItemContext drag, Item? target, LocationInGrid? hovered, ref OperationResult operation)
    {
        if (Paused || !SelectionBox.Open || SelectionBox.Trading || !Settings.Swap.Value || target == null) return false;
        var item = drag.Item;
        if (item.Id == target.Id || target.IsChildOf(item) || Selection.IsGroup(item)) return false;
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return false; // splits a stack
        if (IsForeign(item) || IsForeign(target)) return false;

        // Dropped on the armor itself: exchange with the first suitable plate, unless there is an empty slot for it.
        // An armored rig would otherwise put the plate in its pockets.
        if (item is ArmorPlate && target is CompoundItem armor)
        {
            var slots = armor.Slots.Where(s => s is ArmorSlot { Locked: false } && s.CheckCompatibility(item)).ToList();
            if (slots.All(s => s.ContainedItem is ArmorPlate plate && plate.Id != item.Id))
            {
                foreach (var slot in slots) if (TryExchange(controller, drag, slot.ContainedItem, null, ref operation)) return true;
            }
        }
        if (operation.Succeeded) return false;

        return IsSwappable(item, target, operation.Error) && TryExchange(controller, drag, target, hovered, ref operation);
    }

    /// <summary>Runs the drop if it is a swap. False when the game must handle it.</summary>
    public static bool TryRun(IContainerView view, ItemController controller, DragItemContext drag, ItemContext? target)
    {
        if (!SelectionBox.Open || target == null || !view.CanAccept(drag, target, out var operation) || operation.Value is not SwapResult) return false;
        var sound = drag.Item.ItemSound;
        controller.RunNetworkTransaction(operation.Value, null);
        Singleton<GUISounds>.Instance.PlayItemSound(sound, EInventorySoundType.drop, false);
        Selection.Clear();
        return true;
    }

    private static bool IsForeign(Item item) => item.Owner == null || item.Owner.OwnerType is EOwnerType.Mail or EOwnerType.Trader;

    /// <summary>Only when the item does not belong inside the target: a full container must not trade places with its future content.</summary>
    private static bool IsSwappable(Item item, Item target, Error? error)
    {
        if (error is not (NoPossibleActionsError or CannotApplyItemError or NoFreeSpaceError or Grid.NoFreeSpaceError
            or Slot.ItemFiltersWontAllowError or Grid.ItemFiltersWontAllowError)) return false;
        if (target is not CompoundItem { Grids.Length: > 0 } container) return true;
        var size = item.CalculateCellSize();
        return !container.Grids.Any(g => g.CheckCompatibility(item)
            && ((size.X <= g.GridWidth && size.Y <= g.GridHeight) || (size.Y <= g.GridWidth && size.X <= g.GridHeight)));
    }

    private static bool TryExchange(ItemController controller, DragItemContext drag, Item target, LocationInGrid? hovered, ref OperationResult operation)
    {
        var item = drag.Item;
        if (item.CurrentAddress is not { } from || target.CurrentAddress is not { } to || ChangesWeaponInRaid(from) || ChangesWeaponInRaid(to)) return false;

        var targetRotation = to is GridItemAddress grid ? grid.LocationInGrid.r : ItemRotation.Horizontal;
        foreach (var itemTo in Places(item, drag.ItemRotation, to, hovered))
        {
            foreach (var targetTo in Places(target, targetRotation, from, null))
            {
                // The game's Swap does not check this.
                if (Overlap(item, itemTo, target, targetTo)) continue;
                if (item.CheckAction(itemTo).Failed || target.CheckAction(targetTo).Failed) return false;
                OperationResult swap = ItemManipulator.Swap(item, itemTo, target, targetTo, controller, true);
                if (swap.Failed || swap.Value is not SwapResult { ItemsDestroyRequired: false } || !controller.CanExecute(swap.Value)) continue;
                operation = swap;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// shortcut: no swapping of weapon parts in raid, where the game's animation for a mod change does not expect it;
    /// lift this together with a fix for FirearmController.AddModOperation.
    /// </summary>
    private static bool ChangesWeaponInRaid(ItemAddress address) =>
        address is SlotItemAddress { Slot.ParentItem: Weapon or Mod } && Singleton<AbstractGame>.Instance is { InRaid: true };

    /// <summary>Where an item can go to take the given place, best first.</summary>
    private static IEnumerable<ItemAddress> Places(Item item, ItemRotation rotation, ItemAddress place, LocationInGrid? hovered)
    {
        if (place is SlotItemAddress slot)
        {
            yield return slot.Slot.CreateItemAddress();
            yield break;
        }
        if (place is not GridItemAddress address) yield break; // loose on the ground

        var at = address.LocationInGrid;
        yield return address.Grid.CreateItemAddress(new LocationInGrid(at.x, at.y, rotation));
        if (hovered != null && (hovered.x != at.x || hovered.y != at.y)) yield return address.Grid.CreateItemAddress(new LocationInGrid(hovered.x, hovered.y, rotation));
        var size = item.CalculateRotatedSize(rotation);
        if (size.X == size.Y) yield break;
        yield return address.Grid.CreateItemAddress(new LocationInGrid(at.x, at.y, rotation == ItemRotation.Horizontal ? ItemRotation.Vertical : ItemRotation.Horizontal));
    }

    private static bool Overlap(Item a, ItemAddress toA, Item b, ItemAddress toB)
    {
        if (toA is not GridItemAddress gridA || toB is not GridItemAddress gridB || gridA.Grid.Pointer != gridB.Grid.Pointer) return false;
        var (sizeA, sizeB) = (a.CalculateRotatedSize(gridA.LocationInGrid.r), b.CalculateRotatedSize(gridB.LocationInGrid.r));
        return Placement.Overlap(
            new Spot(gridA.LocationInGrid.x, gridA.LocationInGrid.y), new Piece(a.Id, sizeA.X, sizeA.Y),
            new Spot(gridB.LocationInGrid.x, gridB.LocationInGrid.y), new Piece(b.Id, sizeB.X, sizeB.Y));
    }
}
