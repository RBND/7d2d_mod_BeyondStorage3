using System;
using System.Collections.Generic;
using System.Reflection;
using BeyondStorage.Caching;
using BeyondStorage.Configuration;
using BeyondStorage.Data;
using BeyondStorage.Game.Functions;
using BeyondStorage.Game.Item;
using BeyondStorage.Game.Ranged;
using BeyondStorage.Game.Recipe;
using BeyondStorage.Game.UI;
using BeyondStorage.Harmony;
using BeyondStorage.Harmony.Components;
using BeyondStorage.Infrastructure;
using BeyondStorage.Multiplayer;
using BeyondStorage.Storage;
using BeyondStorage.Storage.SmartSorting;
using HarmonyLib.Tools;


namespace BeyondStorage;

public class BeyondStorageMod : IModApi
{
    public static BeyondStorageMod Context
    {
        get; set;
    }

    internal static Mod s_modInstance;
    private static string s_mod_assembly_path = "";

    internal static string GetModAssemblyPath()
    {
        return s_mod_assembly_path;
    }

    public void InitMod(Mod modInstance)
    {
        Context = this;
        s_mod_assembly_path = modInstance.Path;
        ModConfig.LoadConfig();
        s_modInstance = modInstance;

        // 7 Days To Die 3.5.0 reworked the game Log API and the Harmony wrapper shipped with the
        // game still calls the removed Log.Error(string) overload. That turns every Harmony error
        // into a MissingMethodException which aborts mod init and hides the real error.
        // Take over Harmony's log channel first so the real error survives. (see HarmonyLogBridge)
        HarmonyLogBridge.Install();

        var harmony = new HarmonyLib.Harmony(GetType().ToString());
#if DEBUG
        HarmonyFileLog.Enabled = true;
#endif
        ApplyPatches(harmony, Assembly.GetExecutingAssembly());

        ExcludeCacheLoggers();

        ModEvents.PlayerSpawnedInWorld.RegisterHandler(ServerUtils.PlayerSpawnedInWorld);

        // Game Start Done Called when:
        //      - Loading into singleplayer world
        //      - Starting client hosted multiplayer world
        //      - Loading into dedicated world
        // Not Called during connecting TO client server
        ModEvents.GameStartDone.RegisterHandler(ModLifecycleManager.GameStartDone);

        // Game Shutdown Called when:
        //      - Leaving the world
        ModEvents.GameShutdown.RegisterHandler(ModLifecycleManager.GameShutdown);

        // Player Disconnected Called When:
        //      - Player disconnects from server YOU'RE hosting
        // NOT called when YOU disconnect
        // ModEvents.PlayerDisconnected.RegisterHandler(EventsUtil.PlayerDisconnected);
    }

    /// <summary>
    /// Applies every Harmony patch class found in the given assembly.
    /// <para>
    /// Harmony's <c>PatchAll(Assembly)</c> aborts the whole batch as soon as a single patch class
    /// fails, so one patch that no longer matches the game disables the entire mod. Applying the
    /// classes one by one keeps the rest of the mod alive and reports exactly which class failed.
    /// </para>
    /// </summary>
    private static void ApplyPatches(HarmonyLib.Harmony harmony, Assembly assembly)
    {
        foreach (var patchClass in GetPatchClasses(assembly))
        {
            try
            {
                harmony.PatchAll(patchClass);
            }
            catch (Exception e)
            {
                var detail = e is HarmonyLib.HarmonyException harmonyException && harmonyException.InnerException != null
                    ? $"{harmonyException.InnerException.GetType().Name}: {harmonyException.InnerException.Message}"
                    : e.Message;

                ModLogger.Error($"Harmony patch failed for {patchClass.FullName}: {detail}", e);
            }
        }
    }

    /// <summary>
    /// Returns every type of the assembly that carries a Harmony patch.
    /// </summary>
    private static IEnumerable<Type> GetPatchClasses(Assembly assembly)
    {
        foreach (var type in HarmonyLib.AccessTools.GetTypesFromAssembly(assembly))
        {
            if (HasHarmonyPatchAttribute(type))
            {
                yield return type;
            }
        }
    }

    private static bool HasHarmonyPatchAttribute(Type type)
    {
        if (type.GetCustomAttributes(typeof(HarmonyLib.HarmonyPatch), false).Length > 0)
        {
            return true;
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (method.GetCustomAttributes(typeof(HarmonyLib.HarmonyPatch), false).Length > 0)
            {
                return true;
            }
        }

        return false;
    }

    private void ExcludeCacheLoggers()
    {
        // Comment out the lines below to enable cache logging for these methods if you're debugging.
        ExpiringCache<StorageContext>.AddSuppressLoggingMethodNames([
            // All StackOps operations
            $"{StackOps.ItemStack_DropMerge_Operation}",
            $"{StackOps.ItemStack_Drop_Operation}",
            $"{StackOps.ItemStack_DropSingleItem_Operation}",
            $"{StackOps.ItemStack_Pickup_Operation}",
            $"{StackOps.ItemStack_Pickup_Half_Stack_Operation}",
            $"{StackOps.ItemStack_Shift_Operation}",
            $"{StackOps.MoveAll_Operation}",
            $"{StackOps.Stack_LockStateChange_Operation}",
            
            // Method-specific suppressions
            //nameof(XUiM_PlayerInventory_Patch.SomeMethod) // e.g.

            nameof(ItemCommon.HasItemInStorage),
            nameof(ItemCommon.ItemCommon_GetStorageItemCount),
            nameof(ItemCommon.ItemCommon_GetTotalAvailableItemCount),
            nameof(ItemCommon.ItemRemoveRemaining),
            nameof(ItemRepair.ItemRepairRefreshGetItemCount),

            nameof(ItemCraft.EntryBinding_AddPullableSourceStorageItemCount),
            nameof(ItemCraft.ItemCraft_AddPullableSourceStorageStacks),
            nameof(ItemCraft.ItemCraft_MaxGetAllStorageStacks),

            nameof(ItemRepair.ItemRepairOnActivatedGetItemCount),

            nameof(PurchasingCommon.GetAvailableSpaceWithStorage),
            nameof(PurchasingCommon.GetEnhancedAvailableSpace),
            nameof(PurchasingCommon.GetRemovableCountWithStorage),

            nameof(Ranged.GetAmmoCount),
            nameof(Ranged.RemoveAmmoForReload),

            $"{nameof(WorkstationRecipe.BackgroundWorkstation_CraftCompleted)}.{nameof(WorkstationRecipe.Update_OpenWorkstations)}",
            $"{nameof(WorkstationRecipe.ForegroundWorkstation_CraftCompleted)}.{nameof(WorkstationRecipe.Update_OpenWorkstations)}",

            // Useables
            nameof(XUiC_BeyondStorage_UseablesGrid.RefreshGridItems),
            nameof(XUiC_BeyondStorage_UseablesGrid.TryUseSlot),
            nameof(WindowStateManager.ShowUseablesWindowInternal),

            // Smart sorting functions
            nameof(SmartPullOperations.SmartPullToPlayerLoadout),
            nameof(SmartPullOperations.SmartPullToVehicleOrDroneLoadout),
            nameof(SmartPushOperations.SmartPushFromCollector),
            nameof(SmartPushOperations.SmartPushFromDroppedLoot),
            nameof(SmartPushOperations.SmartPushFromLootable),
            nameof(SmartPushOperations.SmartPushFromPlayerBackpack),
            nameof(SmartPushOperations.SmartPushFromVehicleOrDrone),
            nameof(SmartPushOperations.SmartPushFromWorkstation),

            // General cache related suppression
            nameof(StorageContextFactory.InvalidateContext),
       ]);
    }
}