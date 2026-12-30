using System.Reflection;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.EventSystems;
using Il2CppTask = Il2CppSystem.Threading.Tasks.Task;

namespace MultiSelect;

public abstract class Patch(Type type, string method) : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(type, method);
}

public class CommonUIPatch() : Patch(typeof(CommonUI), nameof(CommonUI.Awake))
{
    [PatchPostfix]
    public static void Postfix(CommonUI __instance)
    {
        __instance.InventoryScreen.transform.Find("Items Panel").gameObject.AddComponent<SelectionBox>();
        __instance.ScavengerInventoryScreen.gameObject.AddComponent<SelectionBox>();
        __instance.TransferItemsScreen.gameObject.AddComponent<SelectionBox>();
        __instance.TransferItemsInRaidScreen.gameObject.AddComponent<SelectionBox>();
    }
}

public class MenuUIPatch() : Patch(typeof(MenuUI), nameof(MenuUI.Awake))
{
    [PatchPostfix]
    public static void Postfix(MenuUI __instance) => __instance.TraderScreensGroup._traderDealScreen.gameObject.AddComponent<SelectionBox>();
}

public class PointerDownPatch() : Patch(typeof(ItemView), nameof(ItemView.OnPointerDown))
{
    [PatchPostfix]
    public static void Postfix(ItemView __instance, PointerEventData eventData)
    {
        if (!SelectionBox.Active) return;
        if (eventData.button == PointerEventData.InputButton.Left && SelectionBox.ShiftOnly)
        {
            if (__instance is GridItemView view) Selection.Toggle(view);
        }
        else if (!Selection.Contains(__instance.Item))
        {
            Selection.Clear();
        }
    }
}

public class ItemClickPatch() : Patch(typeof(GridItemView), nameof(GridItemView.OnClick))
{
    [PatchPrefix]
    public static bool Prefix(GridItemView __instance, PointerEventData.InputButton button, out bool __state)
    {
        __state = false;
        if (!SelectionBox.Active || button != PointerEventData.InputButton.Left) return true;

        // Already handled on mouse down; the game would send the item to the sorting table.
        if (SelectionBox.ShiftOnly) return !Selection.CanSelect(__instance);

        if (SelectionBox.CtrlOnly && Selection.IsGroup(__instance.Item))
        {
            GroupMove.Run(__instance.ItemController, GroupMove.Quick(__instance));
            return false;
        }

        return __state = true;
    }

    // After the game's own handling: in pin or lock mode the click acts on the whole selection.
    [PatchPostfix]
    public static void Postfix(bool __state)
    {
        if (__state) Selection.Clear();
    }
}

/// <summary>Trader screen: Ctrl+click puts the group on the table.</summary>
public class TradingItemClickPatch() : Patch(typeof(TradingItemView), nameof(TradingItemView.OnClick))
{
    [PatchPrefix]
    public static bool Prefix(TradingItemView __instance, PointerEventData.InputButton button, out bool __state)
    {
        __state = false;
        if (!SelectionBox.Active || button != PointerEventData.InputButton.Left) return true;
        if (SelectionBox.ShiftOnly) return !Selection.CanSelect(__instance);
        if (SelectionBox.CtrlOnly && GroupSell.Applies(__instance.Item))
        {
            if (__instance._sourceContext.TradeMode != ETradeMode.Sale) __instance._sourceContext.ChangeMode(ETradeMode.Sale);
            GroupSell.Run(__instance._traderAssortment);
            return false;
        }
        return __state = true;
    }

    [PatchPostfix]
    public static void Postfix(bool __state)
    {
        if (__state) Selection.Clear();
    }
}

public class TradingTableCanAcceptPatch() : Patch(typeof(TradingTableGridView), nameof(TradingTableGridView.CanAccept))
{
    // The group is placed wherever there is room, so the hovered cells do not matter.
    [PatchPostfix]
    public static void Postfix(TradingTableGridView __instance, DragItemContext itemContext, ref bool __result)
    {
        if (GroupSell.Applies(itemContext.Item)) __result = GroupSell.CanSell(__instance._traderAssortment);
    }
}

public class TradingTableHighlightPatch() : Patch(typeof(TradingTableGridView), nameof(TradingTableGridView.GetHighlightColor))
{
    [PatchPostfix]
    public static void Postfix(TradingTableGridView __instance, DragItemContext itemContext, ref Color __result)
    {
        if (GroupSell.Applies(itemContext.Item)) __result = GroupSell.CanSell(__instance._traderAssortment) ? GridView.ValidMoveColor : GridView.InvalidOperationColor;
    }
}

public class TradingTableAcceptItemPatch() : Patch(typeof(TradingTableGridView), nameof(TradingTableGridView.AcceptItem))
{
    [PatchPrefix]
    public static bool Prefix(TradingTableGridView __instance, DragItemContext itemContext, ref Il2CppTask __result)
    {
        if (!GroupSell.Applies(itemContext.Item)) return true;
        itemContext.DragCancelled();
        GroupSell.Run(__instance._traderAssortment);
        __result = Il2CppTask.CompletedTask;
        return false;
    }
}

/// <summary>Both the context menu and the stash's pin and lock modes end up here, with the clicked item only.</summary>
public class PinLockPatch() : Patch(typeof(ItemUiContext), nameof(ItemUiContext.SetPinLockState))
{
    private static bool _applying;

    [PatchPrefix]
    public static void Prefix(ItemUiContext __instance, Item item, EItemPinLockState state)
    {
        if (_applying || !Settings.GroupPinLock.Value || !Selection.IsGroup(item)) return;
        _applying = true;
        try
        {
            var before = item.PinLockState;
            foreach (var other in Selection.Items)
            {
                // Unpinning must not unlock the locked items of the group, and vice versa.
                if (other.Id == item.Id || other.PinLockState == state || (state == EItemPinLockState.Free && other.PinLockState != before)) continue;
                __instance.SetPinLockState(other, state);
            }
        }
        finally
        {
            _applying = false;
        }
    }
}

public class UnloadAmmoPatch() : Patch(typeof(ItemUiContext), nameof(ItemUiContext.UnloadAmmo))
{
    [PatchPrefix]
    public static void Prefix(ItemUiContext __instance, ItemContext itemContext) => GroupUnload.Prepare(__instance, itemContext);

    [PatchPostfix]
    public static void Postfix(ItemContext itemContext, Il2CppTask __result) => GroupUnload.Started(itemContext.Item, __result);
}

public class BeginDragPatch() : Patch(typeof(ItemView), nameof(ItemView.OnBeginDrag))
{
    // A small mouse movement during Shift+click must not start a drag.
    [PatchPrefix]
    public static bool Prefix() => !SelectionBox.Active || !SelectionBox.ShiftOnly;
}

public class ItemViewInitPatch() : Patch(typeof(ItemView), nameof(ItemView.Init))
{
    [PatchPostfix]
    public static void Postfix(ItemView __instance)
    {
        if (Selection.Count > 0 && __instance is GridItemView view) Selection.OnViewCreated(view);
    }
}

public class ItemViewKillPatch() : Patch(typeof(ItemView), nameof(ItemView.Kill))
{
    [PatchPrefix]
    public static void Prefix(ItemView __instance)
    {
        if (Selection.Count > 0 && __instance is GridItemView view) Selection.OnViewKilled(view);
    }
}

public class GridCanAcceptPatch() : Patch(typeof(GridView), nameof(GridView.CanAccept))
{
    /// <summary>Null when the game must handle the drop itself, which includes the cases it always refuses.</summary>
    internal static List<GroupMove.Step>? Plan(GridView view, DragItemContext drag, ItemContext? target)
    {
        if (!Selection.IsGroup(drag.Item) || drag.Item.CurrentAddress is not GridItemAddress from) return null;
        if (view.Grid == null || view._nonInteractable || target is { ModificationAvailable: false }) return null;

        // Over any other item the group settles in the free space around it.
        var targetItem = target == null ? null : view.GetTargetItem(target);
        if (targetItem is CompoundItem { Grids.Length: > 0 } container and not SortingTable && !Selection.Contains(targetItem))
        {
            return GroupMove.ToContainer(view._itemController, container);
        }
        // shortcut: no group drop on the sorting table, it resizes while items move; handle it if someone needs it
        if (view.Grid.ParentItem is SortingTable) return [];

        var hovered = view.CalculateItemLocation(drag);
        var at = from.LocationInGrid;
        if (from.Grid.Pointer == view.Grid.Pointer && at.x == hovered.x && at.y == hovered.y && at.r == hovered.r) return null;
        return GroupMove.ToGrid(view, drag);
    }

    [PatchPrefix]
    public static bool Prefix(GridView __instance, DragItemContext itemContext, ItemContext targetItemContext, ref OperationResult operation, ref bool __result)
    {
        var steps = Plan(__instance, itemContext, targetItemContext);
        if (steps == null) return true;
        __result = steps.Count > 0;
        operation = __result
            ? (steps.Find(s => s.Item.Id == itemContext.Item.Id) ?? steps[0]).Operation
            : new Grid.NoFreeSpaceError(itemContext.Item, __instance.Grid);
        return false;
    }

    [PatchPostfix]
    public static void Postfix(GridView __instance, DragItemContext itemContext, ItemContext targetItemContext, ref OperationResult operation, ref bool __result)
    {
        if (targetItemContext is not { ModificationAvailable: true } || __instance._nonInteractable) return;
        // Repair kits act on the item under them.
        if (__instance.ItemViews.TryGetValue(targetItemContext.Item.Id, out var view) && view.CanInteract(itemContext)) return;
        __result |= Swap.TryReplace(__instance._itemController, itemContext, targetItemContext.Item, __instance.CalculateItemLocation(itemContext), ref operation);
    }
}

public class GridAcceptItemPatch() : Patch(typeof(GridView), nameof(GridView.AcceptItem))
{
    [PatchPrefix]
    public static bool Prefix(GridView __instance, DragItemContext itemContext, ItemContext targetItemContext, ref Il2CppTask __result)
    {
        var steps = GridCanAcceptPatch.Plan(__instance, itemContext, targetItemContext);
        if (steps == null)
        {
            if (!Swap.TryRun(__instance, __instance._itemController, itemContext, targetItemContext)) return true;
            __result = Il2CppTask.CompletedTask;
            return false;
        }
        GroupMove.Run(__instance._itemController, steps);
        __result = Il2CppTask.CompletedTask;
        return false;
    }
}

public class SlotCanAcceptPatch() : Patch(typeof(SlotView), nameof(SlotView.CanAccept))
{
    /// <summary>Drop on an equipped container, such as the backpack. Null when the game must handle the drop.</summary>
    internal static List<GroupMove.Step>? Plan(SlotView view, DragItemContext drag, ItemContext? target) =>
        Selection.IsGroup(drag.Item) && target is { ModificationAvailable: true } && target.Item is CompoundItem { Grids.Length: > 0 } container
            ? GroupMove.ToContainer(view.ItemController, container)
            : null;

    [PatchPrefix]
    public static bool Prefix(SlotView __instance, DragItemContext itemContext, ItemContext targetItemContext, ref OperationResult operation, ref bool __result)
    {
        var steps = Plan(__instance, itemContext, targetItemContext);
        if (steps == null) return true;
        __result = steps.Count > 0;
        operation = __result ? steps[0].Operation : new Grid.ModificationUnavailable(__instance.Slot);
        return false;
    }

    [PatchPostfix]
    public static void Postfix(SlotView __instance, DragItemContext itemContext, ItemContext targetItemContext, ref OperationResult operation, ref bool __result)
    {
        // The target is missing when the game only asks which slots to light up for the dragged item.
        if (targetItemContext is not { ModificationAvailable: true } || __instance.Slot?.ContainedItem is not { } contained) return;
        if (targetItemContext.Item.Id != contained.Id || itemContext.Item is RepairKit) return;
        __result |= Swap.TryReplace(__instance.ItemController, itemContext, contained, null, ref operation);
    }
}

public class SlotAcceptItemPatch() : Patch(typeof(SlotView), nameof(SlotView.AcceptItem))
{
    [PatchPrefix]
    public static bool Prefix(SlotView __instance, DragItemContext itemContext, ItemContext targetItemContext, ref Il2CppTask __result)
    {
        var steps = SlotCanAcceptPatch.Plan(__instance, itemContext, targetItemContext);
        if (steps == null)
        {
            if (!Swap.TryRun(__instance, __instance.ItemController, itemContext, targetItemContext)) return true;
            __result = Il2CppTask.CompletedTask;
            return false;
        }
        GroupMove.Run(__instance.ItemController, steps);
        __result = Il2CppTask.CompletedTask;
        return false;
    }
}

/// <summary>The game lights up in green the items that accept the dragged one: a swap, possible almost everywhere, must not count.</summary>
public class AcceptHighlightPatch() : Patch(typeof(GridItemView), nameof(GridItemView.ShowAcceptHighlight))
{
    [PatchPrefix]
    public static void Prefix() => Swap.Paused = true;

    [PatchFinalizer]
    public static void Finalizer() => Swap.Paused = false;
}

/// <summary>Unlike a move, the game's swap leaves the quick bar pointing at items that are no longer within reach.</summary>
public class SwapUnbindPatch() : Patch(typeof(SwapResult), nameof(SwapResult.RaiseEvents))
{
    [PatchPostfix]
    public static void Postfix(SwapResult __instance, IItemOwner controller, CommandStatus status)
    {
        if (status != CommandStatus.Succeed || controller is not InventoryController inventory) return;
        foreach (var item in new[] { __instance.Item, __instance.Item2 })
        {
            if (item == null || inventory.IsAtBindablePlace(item)) continue;
            var unbind = inventory.UnbindItemDirect(item, false);
            if (unbind.Failed || unbind.Value == null) continue;
            unbind.Value.RaiseEvents(controller, CommandStatus.Begin);
            unbind.Value.RaiseEvents(controller, CommandStatus.Succeed);
        }
    }
}
