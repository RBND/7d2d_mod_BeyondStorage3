using System.Threading;
using BeyondStorage.Data;
using BeyondStorage.Infrastructure;
using BeyondStorage.Storage;
using BeyondStorage.UI;
using HarmonyLib;

namespace BeyondStorage.Harmony.Extends;

[HarmonyPatch(typeof(XUiC_ItemStack))]
internal static class XUiC_ItemStack_Ext
{
    private static long s_callCounter = 0;
    private static SlotSnapshot s_currentSnapshot = null;
    private static readonly object s_lockObject = new();

    private static void SingleDropEvent(XUiC_ItemStack __instance)
    {
        if (__instance == null)
        {
            return;
        }

        // Fast pre-check before allocating SlotSnapshot/DragDropAnalyzer
        var stack = __instance.ItemStack;
        if (stack == null || stack.IsEmpty())
        {
            if (!__instance.lastClicked)
            {
                return;
            }
        }
        else
        {
            if (__instance.IsDragAndDrop)
            {
                return;
            }

            var dragStack = __instance.xui?.DragAndDropWindow?.CurrentStack;
            bool isDragEmpty = dragStack == null || dragStack.IsEmpty();
            if (isDragEmpty)
            {
                return;
            }

            if (!__instance.CanSwap(dragStack))
            {
                return;
            }
        }

        Interlocked.Increment(ref s_callCounter);
        UIRefreshHelper.LogAndRefreshUI(StackOps.ItemStack_DropSingleItem_Operation, __instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_ItemStack.HandleSlotChangeEvent))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_DropSingle_Event_Prefix(XUiC_ItemStack __instance)
    {
        SingleDropEvent(__instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_ItemStack.HandleDropOne))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static bool Handle_DropOne_Prefix(XUiC_ItemStack __instance)
    {
        SingleDropEvent(__instance);

        return true; // Still continue with the original method
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_ItemStack.UserLockedSlot), MethodType.Setter)]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_UserLockedSlot_Setter_Prefix(XUiC_ItemStack __instance, bool value)
    {
        const string d_MethodName = nameof(Handle_UserLockedSlot_Setter_Prefix);

        lock (s_lockObject)
        {
            s_callCounter++;
        }

        if (__instance == null)
        {
            // Can this really happen? Just in case, log it and return.
            ModLogger.DebugLog($"{d_MethodName}: __instance is null, call count: {s_callCounter}");
            return;
        }

        if (value == __instance.UserLockedSlot)
        {
            return;
        }

        var stack = __instance.ItemStack;
        if (stack == null || stack.count == 0)
        {
            return;
        }

        // A locked slot change affects which slots are pushable — invalidate the cached context
        // so the next operation rebuilds slot maps with the updated lock state
        StorageContextFactory.InvalidateContext();
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_ItemStack.HandlePartialStackPickup))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_PartialStackPickup_Event_Prefix(XUiC_ItemStack __instance, ref SlotSnapshot __state)
    {
#if DEBUG
        const string d_MethodName = nameof(Handle_PartialStackPickup_Event_Prefix);
#endif

        if (__instance?.xui?.DragAndDropWindow == null)
        {
#if DEBUG
            ModLogger.DebugLog($"{d_MethodName}: call skipped for null instance or drag and drop system");
#endif
            return;
        }

        ItemStack currentStack = __instance.xui.DragAndDropWindow.CurrentStack;
        if (currentStack == null)
        {
#if DEBUG
            //ModLogger.DebugLog($"{d_MethodName}: call skipped for null current stack");
#endif
            return;
        }

        if (__instance.itemStack == null)
        {
#if DEBUG
            //ModLogger.DebugLog($"{d_MethodName}: call skipped for null item stack");
#endif
            return;
        }

        bool validPartialPickup = currentStack.IsEmpty() && !__instance.itemStack.IsEmpty();
        if (!validPartialPickup)
        {
#if DEBUG
            //ModLogger.DebugLog($"{d_MethodName}: call skipped for invalid partial pickup (current stack empty, item stack not empty)");
#endif
            return;
        }

        // Capture slot state snapshot
        var preSnapshot = new SlotSnapshot(__instance);

        long callCount;

        // Thread-safe update of call counter
        lock (s_lockObject)
        {
            callCount = Interlocked.Increment(ref s_callCounter);
        }

        preSnapshot.OriginalCallCount = callCount;

        // Store snapshot in per-call state for the postfix
        __state = preSnapshot;

        if (preSnapshot.IsStorageInventory)
        {
            // Need to refresh UI if this is a storage inventory. The game already does this for player inventory.                
            UIRefreshHelper.LogAndRefreshUI(StackOps.ItemStack_Pickup_Half_Stack_Operation, __instance);
        }

        //ModLogger.DebugLog($"{d_MethodName}: END call #{callCount} for {preSnapshot}");
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(XUiC_ItemStack.HandlePartialStackPickup))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_PartialStackPickup_Event_Postfix(XUiC_ItemStack __instance, SlotSnapshot __state)
    {
        // UI refresh for storage partial pickups already ran in prefix when valid.
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_ItemStack.HandleMoveToPreferredLocation))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_StackShift_Event_Prefix(XUiC_ItemStack __instance)
    {
#if DEBUG
        //const string d_MethodName = nameof(Handle_StackShift_Event_Prefix);
#endif
        var stack = __instance?.ItemStack;
        if (stack == null || stack.IsEmpty())
        {
            lock (s_lockObject)
            {
                s_currentSnapshot = null;
            }
            return;
        }

        // Capture slot state snapshot
        var preSnapshot = new SlotSnapshot(__instance);
        long callCount = Interlocked.Increment(ref s_callCounter);
        preSnapshot.OriginalCallCount = callCount;

        // Thread-safe update of snapshot
        lock (s_lockObject)
        {
            s_currentSnapshot = preSnapshot;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(XUiC_ItemStack.HandleMoveToPreferredLocation))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_StackShift_Event_Postfix(XUiC_ItemStack __instance)
    {
#if DEBUG
        //const string d_MethodName = nameof(Handle_StackShift_Event_Postfix);
#endif
        SlotSnapshot preSnapshot;

        // Thread-safe retrieval of prefix snapshot
        lock (s_lockObject)
        {
            preSnapshot = s_currentSnapshot;
            s_currentSnapshot = null; // Clear current snapshot after use
        }

        // Handle Shift+Click logic (move stack between inventories)
        if (preSnapshot != null && preSnapshot.IsValid && preSnapshot.IsStackPresent)
        {
            // Because stacks will be merged using this method, and any overspill will be moved to the next available slot,
            // we can't reliably determine the exact slot where the stack ended up, so whether it's locked or not is not relevant.
            // All we know is that either the source or destination was maybe a locked storage slot, so we have to assume that
            // a locked storage slot was involved in this operation.
            UIRefreshHelper.LogAndRefreshUI(StackOps.ItemStack_Shift_Operation, __instance);
        }
    }

    public static bool StackMatchesCurrentOp(ItemStack stack)
    {
        lock (s_lockObject)
        {
            var currentSnapshot = s_currentSnapshot;
            if (currentSnapshot == null)
            {
                return false; // No valid snapshot to compare against
            }

            return currentSnapshot.EqualContents(stack);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_ItemStack.HandleStackSwap))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_StackSwap_Event_Prefix(XUiC_ItemStack __instance, ref SlotSnapshot __state)
    {
        // Capture slot state snapshot
        var preSnapshot = new SlotSnapshot(__instance);

        long callCount;

        // Thread-safe update of call counter
        lock (s_lockObject)
        {
            callCount = Interlocked.Increment(ref s_callCounter);
        }

        preSnapshot.OriginalCallCount = callCount;

        // Store snapshot in per-call state for the postfix
        __state = preSnapshot;

#if DEBUG
        //ModLogger.DebugLog($"{d_MethodName}: call #{callCount} for {preSnapshot.ToCompactString()}, loc={preSnapshot.SlotLocation}");
#endif
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(XUiC_ItemStack.HandleStackSwap))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_StackSwap_Event_Postfix(XUiC_ItemStack __instance, SlotSnapshot __state)
    {
        const string d_MethodName = nameof(Handle_StackSwap_Event_Postfix);

        // Capture post-execution snapshot
        var postSnapshot = new SlotSnapshot(__instance);

        // Retrieve prefix snapshot for comparison
        SlotSnapshot preSnapshot = __state;

        // Analyze location and item type consistency when AllowDropping is true
        if (preSnapshot != null && postSnapshot != null)
        {
            AnalyzeDropConditions(d_MethodName, s_callCounter, preSnapshot, postSnapshot, __instance);
        }
    }

    /// <summary>
    /// Analyzes drop conditions, location consistency, and item type matching when AllowDropping is true
    /// </summary>
    private static void AnalyzeDropConditions(string methodName, long callCount, SlotSnapshot preSnapshot, SlotSnapshot postSnapshot, XUiC_ItemStack instance)
    {
        // Check if AllowDropping is true for either snapshot
        bool allowDropPre = preSnapshot.AllowDropping;
        bool allowDropPost = postSnapshot.AllowDropping;

        bool isMerge = false;
        if (allowDropPre && allowDropPost)
        {
            // Check location consistency
            var locationPre = preSnapshot.SlotLocation;
            var locationPost = postSnapshot.SlotLocation;

            if (locationPre == locationPost)
            {
                isMerge = true; // Same location, can merge stacks

                // Add future conditions here if needed
            }
        }

        if (isMerge)
        {
#if DEBUG
            //var operation = SwapAction.SwapOrMergeOperation;
            //ModLogger.DebugLog($"{methodName}: call #{callCount} - {operation} for {preSnapshot.ToCompactString()} ➡️ {postSnapshot.ToCompactString()}");
#endif
            // Because stacks will be merged using this method, and any overspill will be moved to the next available slot,
            // we can't reliably determine the exact slot where the stack ended up, so whether is's locked or not is not relevant.
            // All we know is that either the source or destination was maybe a locked storage slot, so we have assume that
            // a locked storage slot was involved in this operation.
            UIRefreshHelper.LogAndRefreshUI(StackOps.ItemStack_DropMerge_Operation, instance);
        }
        else
        {
#if DEBUG
            // Log inconsistent drop conditions
            //ModLogger.DebugLog($"{methodName}: call #{callCount} - isMerge={isMerge}. Inconsistent drop conditions for {preSnapshot.ToCompactString()} ➡️ {postSnapshot.ToCompactString()}");
#endif
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(XUiC_ItemStack.SwapItem))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_Pickup_DropStack_Event_Prefix(XUiC_ItemStack __instance, ref SlotSnapshot __state)
    {
        if (__instance == null)
        {
            return;
        }

        // Fast exit before allocating SlotSnapshot when not a storage inventory slot
        if (ItemX.IsPlayerInventory(__instance.StackLocation))
        {
            return;
        }

        long callCount = Interlocked.Increment(ref s_callCounter);
        var preSnapshot = new SlotSnapshot(__instance);
        preSnapshot.OriginalCallCount = callCount;

        if (!preSnapshot.IsStackPresent)
        {
            return;
        }

        var dragDropAnalyzer = new DragDropAnalyzer(preSnapshot, __instance);
        preSnapshot.PredictedOperation = SwapOperationStateMachine.GetPredictedSwapAction(preSnapshot, dragDropAnalyzer.IsDragEmpty, null, dragDropAnalyzer.DragPickupLocation);

        // Store snapshot in per-call state for the postfix
        __state = preSnapshot;
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(XUiC_ItemStack.SwapItem))]
#if DEBUG
    [HarmonyDebug]
#endif
    private static void Handle_Pickup_DropStack_Event_Postfix(XUiC_ItemStack __instance, SlotSnapshot __state)
    {
        SlotSnapshot preSnapshot = __state;
        if (preSnapshot == null || !preSnapshot.IsValid)
        {
            return;
        }

        var postSnapshot = new SlotSnapshot(__instance);
        SwapAction operation = SwapOperationStateMachine.GetActualSwapAction(preSnapshot, postSnapshot);

        if (postSnapshot.IsStorageInventory && (operation == SwapAction.SwapSameItem || operation == SwapAction.SwapDifferentItems || preSnapshot.PredictedOperation == SwapAction.PickupFromSource))
        {
            // Need to refresh UI if this is a storage inventory. The game already does this for player inventory.
            var stackOp = preSnapshot.PredictedOperation == SwapAction.PickupFromSource
                ? StackOps.ItemStack_Pickup_Operation
                : StackOps.ItemStack_Drop_Operation;
            UIRefreshHelper.LogAndRefreshUI(stackOp, __instance);
        }
    }
}
