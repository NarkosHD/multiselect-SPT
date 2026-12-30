using BepInEx;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;

namespace MultiSelect;

[BepInPlugin("com.narkoshd.multiselect", "NarkosHD-MultiSelect", "1.4.0")]
[BepInIncompatibility("com.tyfon.uifixes")] // has its own multi-select on the same methods
public class Plugin : BasePlugin
{
    public override void Load()
    {
        Settings.Bind(Config);
        ClassInjector.RegisterTypeInIl2Cpp<SelectionBox>();

        // Moving first: if a patch fails to apply, nothing can be selected.
        new GridCanAcceptPatch().Enable();
        new GridAcceptItemPatch().Enable();
        new SlotCanAcceptPatch().Enable();
        new SlotAcceptItemPatch().Enable();
        new AcceptHighlightPatch().Enable();
        new SwapUnbindPatch().Enable();
        new TradingTableCanAcceptPatch().Enable();
        new TradingTableAcceptItemPatch().Enable();
        new TradingTableHighlightPatch().Enable();
        new TradingItemClickPatch().Enable();
        new PinLockPatch().Enable();
        new UnloadAmmoPatch().Enable();
        new ItemClickPatch().Enable();
        new BeginDragPatch().Enable();
        new ItemViewInitPatch().Enable();
        new ItemViewKillPatch().Enable();
        new PointerDownPatch().Enable();
        new CommonUIPatch().Enable();
        new MenuUIPatch().Enable();
        Log.LogInfo("MultiSelect ready");
    }
}
