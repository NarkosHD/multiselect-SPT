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

    /// <summary>Drop on a grid: keeps the layout around the dragged item, or gathers the group in the free space nearby.</summary>
    public static List<Step> ToGrid(GridView view, DragItemContext drag)
    {
        var grid = view.Grid;
        var hovered = view.CalculateItemLocation(drag);
        var origin = (GridItemAddress)drag.Item.CurrentAddress;
        var (dx, dy) = (hovered.x - origin.LocationInGrid.x, hovered.y - origin.LocationInGrid.y);

        // Read before planning, which moves the items.
        var items = Selection.Items.OrderByDescending(i => i.Id == drag.Item.Id).ToList();
        var pieces = new Dictionary<string, (Piece Piece, ItemRotation Rotation)>();
        var layout = new Dictionary<string, Spot>();
        foreach (var item in items)
        {
            var address = (GridItemAddress)item.CurrentAddress;
            var at = item.Id == drag.Item.Id ? hovered : address.LocationInGrid;
            var size = item.CalculateRotatedSize(at.r);
            pieces[item.Id] = (new Piece(item.Id, size.X, size.Y), at.r);
            if (item.Id == drag.Item.Id) layout[item.Id] = new Spot(at.x, at.y);
            else if (address.Grid.Pointer == origin.Grid.Pointer) layout[item.Id] = new Spot(at.x + dx, at.y + dy);
        }

        var dragged = pieces[drag.Item.Id].Piece;
        var (centerX, centerY) = (hovered.x + dragged.Width / 2.0, hovered.y + dragged.Height / 2.0);
        var spots = Placement.Arrange(UsedCells(grid, pieces.ContainsKey), [.. items.Select(i => pieces[i.Id].Piece)], layout, centerX, centerY);

        bool MoveTo(Item item, Spot spot, Func<ItemAddress, bool> tryMove)
        {
            var rotation = pieces[item.Id].Rotation;
            if (spot.Turned) rotation = rotation == ItemRotation.Horizontal ? ItemRotation.Vertical : ItemRotation.Horizontal;
            if (item.CurrentAddress is GridItemAddress now && now.Grid.Pointer == grid.Pointer
                && now.LocationInGrid.x == spot.X && now.LocationInGrid.y == spot.Y && now.LocationInGrid.r == rotation) return true;
            return tryMove(grid.CreateItemAddress(new LocationInGrid(spot.X, spot.Y, rotation)));
        }

        return Plan(view._itemController, [grid, .. grid.ParentItem.Grids.Where(g => g.Pointer != grid.Pointer)],
            (item, tryMove) => spots.TryGetValue(item.Id, out var spot) && MoveTo(item, spot, tryMove),
            // The planned spot can stay taken, for example by a locked item of the group.
            (item, tryMove) => Placement.Nearest(UsedCells(grid, id => id == item.Id), pieces[item.Id].Piece, centerX, centerY) is { } spot && MoveTo(item, spot, tryMove));
    }

    /// <summary>Drop on a container: fills its free space.</summary>
    public static List<Step> ToContainer(ItemController controller, CompoundItem container) =>
        Plan(controller, [.. container.Grids]);

    private static bool[,] UsedCells(Grid grid, Func<string, bool> ignore)
    {
        var used = new bool[grid.GridWidth, grid.GridHeight];
        foreach (var item in grid.ContainedItems.Keys)
        {
            if (ignore(item.Id)) continue;
            var at = grid.GetItemLocation(item);
            var size = item.CalculateRotatedSize(at.r);
            for (var x = at.x; x < Math.Min(at.x + size.X, grid.GridWidth); x++)
                for (var y = at.y; y < Math.Min(at.y + size.Y, grid.GridHeight); y++)
                    used[x, y] = true;
        }
        return used;
    }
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

    private static List<Step> Plan(ItemController controller, List<Grid> grids, params Func<Item, Func<ItemAddress, bool>, bool>[] strategies) =>
        Simulate(controller, tryStep =>
        {
            bool TryMove(Item item, ItemAddress to) =>
                !item.CheckAction(to).Failed && tryStep(item, simulate => ItemManipulator.Move(item, to, controller, simulate));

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

            // Largest first, so that small items do not take the only space large enough.
            Placement.Run(
                Selection.Items.OrderByDescending(i => { var size = i.CalculateCellSize(); return size.X * size.Y; }),
                [.. strategies.Select(s => (Func<Item, bool>)(item => s(item, to => TryMove(item, to)))), FreeSpace]);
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
