using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.UI;

namespace MultiSelect;

/// <summary>The selected items. The view is null while the item is scrolled out of sight.</summary>
internal static class Selection
{
    private const string MarkName = "MultiSelectMark";
    private static readonly Dictionary<string, (Item Item, GridItemView? View)> Selected = [];

    /// <summary>Selected items that still exist, in grid order.</summary>
    public static List<Item> Items =>
        [.. Selected.Values.Select(s => s.Item)
            .Where(i => i.CurrentAddress is GridItemAddress)
            .OrderBy(i => ((GridItemAddress)i.CurrentAddress).LocationInGrid.y)
            .ThenBy(i => ((GridItemAddress)i.CurrentAddress).LocationInGrid.x)];

    public static int Count => Selected.Count;

    public static List<string> Ids => [.. Selected.Keys];

    public static bool Contains(Item? item) => item != null && Selected.ContainsKey(item.Id);

    /// <summary>True when acting on this item must act on the whole group.</summary>
    public static bool IsGroup(Item? item) => Selected.Count > 1 && Contains(item);

    public static GridItemView? ViewOf(Item item) => Selected.TryGetValue(item.Id, out var s) ? s.View : null;

    public static bool CanSelect(GridItemView view) =>
        SelectionBox.Active
        && (view is not TradingItemView || view is TradingPlayerItemView { _itemViewType: ETradingItemViewType.Person, _isBeingSold.Value: false })
        && view is not SelectableSlotItemView and not RagfairNewOfferItemView
        && view.Item?.CurrentAddress is GridItemAddress
        && view.IsInteractable && view.IsSearched
        && (view.RemoveError.Value == null || view.Item.PinLockState == EItemPinLockState.Locked) // to unlock a group
        && view.ItemContext != null && view.ItemContext.ViewType != EItemViewType.Empty;

    public static void Add(GridItemView view)
    {
        if (!CanSelect(view) || !Selected.TryAdd(view.Item.Id, (view.Item, view))) return;
        Mark(view);

        // Closing a container window deselects what was picked in it.
        var window = view.GetComponentInParent<EFT.UI.GridWindow>();
        if (window != null && window.WindowContext != null)
        {
            var id = view.Item.Id;
            window.WindowContext.OnClose += (Action)(() => Remove(id));
        }
    }

    public static void Remove(string id)
    {
        if (Selected.Remove(id, out var s)) Unmark(s.View);
    }

    public static void Toggle(GridItemView view)
    {
        if (Contains(view.Item)) Remove(view.Item.Id);
        else Add(view);
    }

    public static void Clear()
    {
        foreach (var id in Ids) Remove(id);
    }

    public static void OnViewCreated(GridItemView view)
    {
        if (!Contains(view.Item)) return;
        Unmark(ViewOf(view.Item));
        Selected[view.Item.Id] = (view.Item, view);
        Mark(view);
    }

    public static void OnViewKilled(GridItemView view)
    {
        if (view.Item == null || ViewOf(view.Item) != view) return;
        Selected[view.Item.Id] = (view.Item, null);
        Unmark(view); // views are pooled
    }

    private static void Mark(GridItemView view)
    {
        var mark = new GameObject(MarkName);
        mark.transform.SetParent(view.transform, false);
        var image = mark.AddComponent<Image>();
        image.color = new Color(0.25f, 0.6f, 1f, 0.35f);
        image.raycastTarget = false;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = Vector2.zero;
        image.rectTransform.offsetMax = Vector2.zero;
    }

    private static void Unmark(GridItemView? view)
    {
        if (view == null) return;
        var mark = view.transform.Find(MarkName);
        if (mark != null) UnityEngine.Object.DestroyImmediate(mark.gameObject);
    }
}
