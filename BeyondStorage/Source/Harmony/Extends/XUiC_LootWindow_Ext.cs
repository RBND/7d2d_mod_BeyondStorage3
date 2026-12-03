using System.Linq;
using BeyondStorage.Configuration;
using BeyondStorage.Data;
using BeyondStorage.Game.UI;
using BeyondStorage.Infrastructure;
using BeyondStorage.UI;
using HarmonyLib;

namespace BeyondStorage.Harmony.Extends;

[HarmonyPatch(typeof(XUiC_LootWindow))]
internal static class XUiC_LootWindow_Ext
{
    // Store the previous LockedSlots state for comparison
    private static PackedBoolArray s_previousLockedSlots = null;

    [HarmonyPostfix]
    [HarmonyPatch(nameof(XUiC_LootWindow.Init))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void XUiC_LootWindow_Init_Postfix(XUiC_LootWindow __instance)
    {
#if DEBUG
        //const string d_MethodName = nameof(XUiC_LootWindow_Init_Postfix);
#endif
        var btnBeyondSmartLootWindowPush = UIControlHelpers.GetSmartLootWindowPushButton(__instance);
        if (btnBeyondSmartLootWindowPush != null)
        {
            btnBeyondSmartLootWindowPush.OnPress += SmartSortingCommon.SmartPushFromLootable_EventHandler;
#if DEBUG
            //ModLogger.DebugLog($"{d_MethodName}: Smart loot window push button initialized");
#endif
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_LootWindow.UpdateLockedSlots))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void XUiC_LootWindow_UpdateLockedSlots_Prefix(XUiC_LootWindow __instance, XUiC_ContainerStandardControls _csc)
    {
#if DEBUG
        const string d_MethodName = nameof(XUiC_LootWindow_UpdateLockedSlots_Prefix);
#endif
        if (_csc == null)
        {
#if DEBUG
            ModLogger.DebugLog($"{d_MethodName}: _csc parameter is null");
#endif
            s_previousLockedSlots = null;
            return;
        }

        // Save the current LockedSlots state before the update
        s_previousLockedSlots = _csc.LockedSlots;

#if DEBUG
        //ModLogger.DebugLog($"{d_MethodName}: Saved LockedSlots state: {(s_previousLockedSlots != null ? $"Count={s_previousLockedSlots.Length}" : "null")}");
#endif
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(XUiC_LootWindow.UpdateLockedSlots))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void XUiC_LootWindow_UpdateLockedSlots_Postfix(XUiC_LootWindow __instance, XUiC_ContainerStandardControls _csc)
    {
        if (_csc != null)
        {
            var currentLockedSlots = _csc.LockedSlots;
            if (currentLockedSlots == null)
            {
                return;
            }

            ItemStack itemStack = null;

            var itemGrid = __instance?.te?.ItemGrid;
            if (itemGrid != null)
            {
                // Check if any of the slots contain currency items
                bool containsCurrency = false;
                for (int i = 0; i < itemGrid.Length; i++)
                {
                    if (CurrencyCache.IsCurrencyItem(itemGrid[i]))
                    {
                        containsCurrency = true;
                        break;
                    }
                }
                if (containsCurrency)
                {
                    // Trigger a currency refresh after slot lock changes when currency is present
                    itemStack = CurrencyCache.GetEmptyCurrencyStack();
                }
            }

            UIRefreshHelper.LogAndRefreshUI(StackOps.Stack_LockStateChange_Operation, itemStack: itemStack);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(XUiC_LootWindow.OnOpen))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void XUiC_LootWindow_OnOpen_Postfix(XUiC_LootWindow __instance)
    {
        const string d_MethodName = nameof(XUiC_LootWindow_OnOpen_Postfix);

        // Check for duplicate window open (should not happen)
        if (WindowStateManager.IsAnyLootWindowOpen())
        {
            var kind = WindowStateManager.IsPlayerStorageOpen() ? "player storage" : "world loot";
            ModLogger.DebugLog($"{d_MethodName}: A loot window ({kind}) is already open. This should not happen!");
        }

        var tileEntity = __instance?.te;
        if (tileEntity == null)
        {
#if DEBUG
            ModLogger.DebugLog($"{d_MethodName}: TileEntity is null, cannot determine if this is a storage container.");
#endif
            return;
        }

        bool isPlayerStorage = false;

        // Land claim (keystone) blocks have a TEFeatureStorage internally, but there's no base-game
        // UI to access it — it must never be treated as player storage regardless of which check
        // below would otherwise report it as such, or Smart Push could shove items into it with no
        // way for the player to get them back.
        bool isLandClaim = tileEntity.TryGetSelfOrFeature(out TEFeatureLandClaim keystone) && keystone != null;

        if (!isLandClaim)
        {
            // Check for TEFeatureStorage using comprehensive feature detection
            if (tileEntity.TryGetSelfOrFeature(out TEFeatureStorage storage) && storage != null)
            {
                isPlayerStorage = storage.ItemGrid.PlayerOwned;
#if DEBUG
                //ModLogger.DebugLog($"{d_MethodName}: LootWindow opened for TEFeatureStorage. storage/isPlayerStorage: {storage}/{isPlayerStorage}");
#endif
            }

            // Check for player owned/created storage, for example player crafted desk safes, refrigerators, lockers, etc.
            if (!isPlayerStorage)
            {
                isPlayerStorage = tileEntity.ItemGrid.PlayerOwned;
#if DEBUG
                //ModLogger.DebugLog($"{d_MethodName}: LootWindow opened for Player owned/created. storage/isPlayerStorage: {isPlayerStorage}");
#endif
            }
        }

        WindowStateManager.OnStorageWindowOpening(__instance, isPlayerStorage);

#if DEBUG
        //ModLogger.DebugLog($"{d_MethodName}: Refreshing bindings");
#endif
        __instance?.RefreshBindings();
        WindowStateManager.GetActiveBackpackWindow()?.RefreshBindings();
#if DEBUG
        //ModLogger.DebugLog($"{d_MethodName}: Bindings refreshed");
#endif
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(XUiC_LootWindow.OnClose))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void XUiC_LootWindow_OnClose_Postfix(XUiC_LootWindow __instance)
    {
#if DEBUG
        //const string d_MethodName = nameof(XUiC_LootWindow_OnClose_Postfix);
#endif
        WindowStateManager.OnStorageWindowClosing(__instance);

        // Clear the saved locked slots state when the window closes
        s_previousLockedSlots = null;

#if DEBUG
        //ModLogger.DebugLog($"{d_MethodName}: Refreshing bindings");
#endif
        __instance?.RefreshBindings();
        WindowStateManager.GetActiveBackpackWindow()?.RefreshBindings();
#if DEBUG
        //ModLogger.DebugLog($"{d_MethodName}: Bindings refreshed");
#endif
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_LootWindow.GetBindingValueInternal))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static bool XUiC_LootWindow_GetBindingValueInternal_Prefix(XUiC_LootWindow __instance, ref string _value, string _bindingName, ref bool __result)
    {
        switch (_bindingName)
        {
            case "bs_is_player_storage_open":
                _value = WindowStateManager.IsPlayerStorageOpen() ? "true" : "false";
                __result = true;  // This means that the binding name was a known one and we've set the value to whatever the binding resolves to
                return false; // Skip original method

            case "bs_is_any_loot_window_open":
                bool showLootPush = WindowStateManager.IsAnyLootWindowOpen()
                    && (ModConfig.IncludeAlliedStorage() || !WorldTools.IsLootableOwnedByOtherPlayer(__instance?.te));
                _value = showLootPush ? "true" : "false";
                __result = true;  // This means that the binding name was a known one and we've set the value to whatever the binding resolves to
                return false; // Skip original method
        }

        return true; // Run original method for other bindings
    }
}
