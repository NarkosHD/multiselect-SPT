using EFT.InventoryLogic;
using EFT.UI;
using Il2CppTask = Il2CppSystem.Threading.Tasks.Task;

namespace MultiSelect;

/// <summary>
/// Unloads the other selected magazines after the clicked one, or opens the other ammo boxes, one at a time:
/// in raid a magazine takes a while, and the game handles a single one.
/// </summary>
internal static class GroupUnload
{
    private static readonly Queue<ItemContext> Waiting = [];
    private static ItemUiContext _ui = null!;
    private static Il2CppTask? _task;
    private static Item _item = null!;
    private static bool _starting;

    /// <summary>Asks the game which items can be unloaded, before the clicked one makes the player busy.</summary>
    public static void Prepare(ItemUiContext ui, ItemContext clicked)
    {
        if (_starting) return;
        Stop();
        if (!Selection.IsGroup(clicked.Item)) return;
        Func<Item, bool>? wanted = clicked.Item switch
        {
            Magazine when Settings.GroupUnload.Value => i => i is Magazine,
            AmmoBox when Settings.GroupUnpack.Value => i => i is AmmoBox,
            _ => null,
        };
        if (wanted == null) return;
        _ui = ui;
        foreach (var item in Selection.Items)
        {
            if (!wanted(item) || item.Id == clicked.Item.Id) continue;
            var context = clicked.CreateChild(item);
            if (ui.GetItemContextInteractions(context).IsInteractionAvailable(EItemInfoButton.UnloadAmmo).Succeed) Waiting.Enqueue(context);
            else context.Dispose();
        }
    }

    public static void Started(Item item, Il2CppTask task) => (_item, _task) = (item, task);

    public static void Update()
    {
        if (Waiting.Count == 0 || _task is not { IsCompleted: true }) return;

        // Rounds left inside: interrupted by the player, or no space for them.
        if (_item is Magazine { Count: > 0 } or AmmoBox { Count: > 0 })
        {
            Stop();
            return;
        }

        using var next = Waiting.Dequeue();
        _starting = true;
        try
        {
            _ui.UnloadAmmo(next);
        }
        finally
        {
            _starting = false;
        }
    }

    public static void Stop()
    {
        while (Waiting.TryDequeue(out var context)) context.Dispose();
    }
}
