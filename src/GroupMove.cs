using Comfort.Common;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;

namespace MultiSelect;

/// <summary>
/// Plans a group move by applying each step for real, so every item sees the previous ones moved, then always
/// rolls everything back. Run() sends the planned steps through the game's own transactions.
/// </summary>
internal static class GroupMove
{
    public record Step(Item Item, OperationResult Operation);

    /// <summary>Drop on a grid: keeps the layout around the dragged item. Empty if the dragged item does not fit.</summary>
    public static List<Step> ToGrid(GridView view, DragItemContext drag)
    {
        var grid = view.Grid;
        var hovered = view.CalculateItemLocation(drag);
        var origin = (GridItemAddress)drag.Item.CurrentAddress;
        var (dx, dy) = (hovered.x - origin.LocationInGrid.x, hovered.y - origin.LocationInGrid.y);

        // Read before planning, which moves the items.
        var targets = new Dictionary<string, LocationInGrid>();
        foreach (var item in Selection.Items)
        {
            var address = (GridItemAddress)item.CurrentAddress;
            if (address.Grid.Pointer != origin.Grid.Pointer) continue;
            var at = address.LocationInGrid;
            targets[item.Id] = new LocationInGrid(at.x + dx, at.y + dy, at.r);
        }
        targets[drag.Item.Id] = hovered;

        var steps = Plan(view._itemController, (item, tryMove) =>
            targets.TryGetValue(item.Id, out var to) && to.x >= 0 && to.y >= 0 && tryMove(grid.CreateItemAddress(to)),
            [grid, .. grid.ParentItem.Grids.Where(g => g.Pointer != grid.Pointer)]);
        return steps.Any(s => s.Item.Id == drag.Item.Id) ? steps : [];
    }

    /// <summary>Drop on a container: fills its free space.</summary>
    public static List<Step> ToContainer(ItemController controller, CompoundItem container) =>
        Plan(controller, null, [.. container.Grids]);

    /// <summary>The game's Ctrl+click destination for every selected item.</summary>
    public static List<Step> Quick(GridItemView clicked)
    {
        var ui = clicked.ItemUiContext;
        var controller = clicked.ItemController;
        return Simulate(controller, tryStep => Placement.Run(Selection.Items, item =>
        {
            var view = Selection.ViewOf(item);
            var context = view != null ? view.ItemContext : clicked.ItemContext.CreateChild(item);
            try
            {
                return tryStep(item, simulate => ui.QuickFindAppropriatePlace(context, controller, false, false, simulate));
            }
            finally
            {
                if (view == null) context.Dispose();
            }
        }));
    }

    public static void Run(ItemController controller, List<Step> steps)
    {
        if (steps.Count == 0) return;
        var sound = steps[0].Item.ItemSound;
        foreach (var step in steps)
        {
            controller.RunNetworkTransaction(step.Operation.Value, null);
            Selection.Remove(step.Item.Id);
        }
        Singleton<GUISounds>.Instance.PlayItemSound(sound, EInventorySoundType.pickup, false);
    }

    private static List<Step> Plan(ItemController controller, Func<Item, Func<ItemAddress, bool>, bool>? exact, List<Grid> grids) =>
        Simulate(controller, tryStep =>
        {
            bool TryMove(Item item, ItemAddress to) =>
                !item.CheckAction(to).Failed && tryStep(item, simulate => ItemManipulator.Move(item, to, controller, simulate));

            bool Exact(Item item) => exact != null && exact(item, to => TryMove(item, to));

            bool FreeSpace(Item item)
            {
                // Already in the destination: leave it where it is.
                if (item.CurrentAddress is GridItemAddress from && grids.Any(g => g.Pointer == from.Grid.Pointer)) return false;
                foreach (var grid in grids)
                {
                    var to = grid.FindLocationForItem(item);
                    if (to != null && TryMove(item, to)) return true;
                }
                return false;
            }

            Placement.Run(Selection.Items, Exact, FreeSpace);
        });

    private static List<Step> Simulate(ItemController controller, Action<Func<Item, Func<bool, OperationResult>, bool>> plan)
    {
        var steps = new List<Step>();
        try
        {
            plan((item, operate) =>
            {
                // A failed real Move can leave the item unpinned, so ask first.
                if (operate(true).Failed) return false;
                var operation = operate(false);
                if (operation.Failed || operation.Value == null) return false;
                if (!controller.CanExecute(operation.Value) || operation.Value is IPossibleDestroyResult { ItemsDestroyRequired: true } or IDestroyResult { ItemsDestroyRequired: true })
                {
                    operation.Value.RollBack();
                    return false;
                }
                steps.Add(new Step(item, operation));
                return true;
            });
        }
        finally
        {
            for (var i = steps.Count - 1; i >= 0; i--) steps[i].Operation.Value.RollBack();
        }
        return steps;
    }
}
