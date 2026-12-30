using BepInEx.Configuration;

namespace MultiSelect;

/// <summary>The switches shown by the F12 menu. They take effect at once.</summary>
internal static class Settings
{
    public static ConfigEntry<bool> MultiSelect { get; private set; } = null!;
    public static ConfigEntry<bool> GroupPinLock { get; private set; } = null!;
    public static ConfigEntry<bool> GroupUnload { get; private set; } = null!;
    public static ConfigEntry<bool> GroupUnpack { get; private set; } = null!;
    public static ConfigEntry<bool> GroupSell { get; private set; } = null!;
    public static ConfigEntry<bool> Swap { get; private set; } = null!;

    public static void Bind(ConfigFile config)
    {
        MultiSelect = config.Bind("Selection", "Multi-select", true, "Select several items with Shift+click or a selection box, and move them together. The group options below need it.");
        GroupPinLock = config.Bind("Selection", "Pin and lock the group", true, "Pinning or locking a selected item applies to every selected item.");
        GroupUnload = config.Bind("Selection", "Unload all magazines", true, "Unloading a selected magazine unloads every selected magazine.");
        GroupUnpack = config.Bind("Selection", "Open all ammo boxes", true, "Unloading a selected ammo box opens every selected ammo box.");
        GroupSell = config.Bind("Selection", "Sell the group to traders", true, "Ctrl+click or drag a selected item in the trader screen to put every selected item on the table.");
        Swap = config.Bind("Swap", "Swap items", true, "Dropping an item onto another swaps them, armor plates included.");
        MultiSelect.SettingChanged += (_, _) => Selection.Clear();
    }
}
