# MultiSelect

Select several inventory items and move them together, like files in Windows Explorer, or drop an item onto another to swap them. For **SPT 5.0**, client only.

## Features

| Action | Result |
|---|---|
| **Shift + click** | Adds an item to the selection, or removes it |
| **Drag from an empty space** | Draws a selection box. Hold Shift to add to the current selection |
| **Drag a selected item** | Moves the whole group into a grid or a container |
| **Ctrl + click a selected item** | Quick-moves the whole group |
| **Pin or lock a selected item** | Pins or locks the whole group. Unpinning and unlocking work the same way |
| **Unload ammo from a selected magazine** | Unloads every selected magazine, one after the other |
| **Unload ammo from a selected ammo box** | Opens every selected ammo box, whatever the caliber |
| **At a trader: Ctrl + click a selected item, or drag it onto the table** | Puts the whole group up for sale |
| **Drag an item onto another** | The two items swap places |
| **Drag a plate onto a body armor or armored rig** | Swaps it with the first compatible plate inside |
| **Click elsewhere, or close the screen** | Clears the selection |

- In a grid, the group keeps its layout if it fits. Otherwise the items settle in the free space closest to the drop point, turning when needed.
- If there is not enough space, what fits is moved. The rest stays where it was, still selected.
- The number of selected items is shown next to the cursor while dragging.
- Works in the stash, in raid, in the item transfer screens, and at traders.
- Uses the game's own inventory operations, so the server validates every move.

Swapping works between grids, equipped gear, and the plate slots of the inspect window:

- An item turns if that is what it takes to fit. If the two items cannot take each other's place, nothing happens.
- The game's own actions come first: merging stacks, installing parts, storing items in containers. An item swaps with a container only if it could never go inside.
- A plate goes into an empty plate slot first. To store one in the pockets of an armored rig, open the rig.
- Locked items do not swap. Pinned items do, and are unpinned.
- Hold Ctrl to split a stack as usual, without swapping.

Unloading and selling:

- Other items in the selection are ignored, and so are locked ones.
- In raid, magazines are unloaded one at a time, at the game's pace. Interrupting one, or closing the inventory, also stops the rest. Unloading stops when there is no space left for the ammo.
- Sales are completed with the game's Deal button, as usual. What the trader does not buy, or does not fit on the table, stays selected.

## Options

Press **F12** and open `NarkosHD-MultiSelect` to turn each feature on or off: multi-select, group pin and lock, magazines, ammo boxes, selling, and swapping. Changes apply at once.

## Preview

**Swap items and armor plates**

![Two items swap places, then a plate is swapped with the one inside a body armor](images/swap.gif)

**Select and move a group**

![A selection box picks seven items, which are dragged elsewhere and keep their layout](images/move.gif)

**The group adapts to the free space**

![The group is dropped where its layout does not fit, and the items fill the free cells nearby](images/adapt.gif)

**Pin and lock the whole group**

![Six selected items are pinned, then locked, from the context menu of one of them](images/pin-lock.gif)

## Requirements

- SPT 5.0.x

## Installation

1. Close the game.
2. Download `MultiSelect-1.4.0.zip` from the [Releases page](https://github.com/NarkosHD/multiselect-SPT/releases).
3. Extract it into the SPT folder, the one with `EscapeFromTarkov.exe`.
4. Start the game from the SPT launcher.

To uninstall, delete `BepInEx/plugins/MultiSelect`.

## Limitations

- Only items inside grids can be selected, not equipped ones.
- Swapping works between two items, not with a selected group.
- Weapon parts cannot be swapped in raid.
- Items cannot be swapped in the trader screen.
- Groups cannot be discarded or equipped.
- A group cannot be dropped on the sorting table or merged into a stack.
- Shift + click no longer sends items to the sorting table.
- While dragging a group, there is no preview of where each item will land.

## Compatibility

**UI Fixes** already includes its own multi-select. MultiSelect does not load when UI Fixes is installed.

## Troubleshooting

Messages are in `BepInEx/LogOutput.log`. When the mod is loaded, the log contains `MultiSelect ready`. Attach that file when you report a problem.

## Building

Requires PowerShell 7, the .NET 10 SDK and an SPT 5.0 installation that has been started at least once.

```powershell
pwsh -File build.ps1 -SptDir "D:\SPT"
```

This runs the tests, builds the mod and creates the zip in `dist`. Add `-Install` to also copy the mod into that SPT folder.

## Credits

Based on the multi-select of [UI Fixes](https://github.com/tyfon7/UIFixes) by Tyfon, and on its [SPT 5.0 port](https://github.com/Avehulian/UIFixes) by Avehulian, both under the MIT License.

Made with the help of [Claude](https://claude.com/claude-code), Anthropic's AI assistant.

Released under the [MIT License](LICENSE).
