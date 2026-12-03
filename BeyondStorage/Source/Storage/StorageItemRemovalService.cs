using System;
using System.Collections.Generic;
using BeyondStorage.Caching;
using BeyondStorage.Data;
using BeyondStorage.Diagnostics;
using BeyondStorage.Infrastructure;

namespace BeyondStorage.Storage;

/// <summary>
/// Service responsible for removing items from various storage sources.
/// Handles the complex logic of item removal across different storage types.
/// </summary>
public static class StorageItemRemovalService
{
    /// <summary>
    /// Removes the specified amount of items from available storage sources.
    /// </summary>
    /// <param name="sources">The storage sources to remove items from</param>
    /// <param name="config">Configuration for which storage types to use</param>
    /// <param name="itemValue">The item type to remove</param>
    /// <param name="stillNeeded">The amount still needed to remove</param>
    /// <param name="ignoreModdedItems">Whether to ignore modded items during removal</param>
    /// <param name="gameTrackedRemovedItems">Optional list to track removed items</param>
    /// <returns>The actual amount removed</returns>
    public static int RemoveItems(StorageContext context, ItemValue itemValue, int stillNeeded, bool ignoreModdedItems = false, IList<ItemStack> gameTrackedRemovedItems = null)
    {
        const string d_MethodName = nameof(RemoveItems);

        if (stillNeeded <= 0)
        {
            return 0;
        }

        var itemName = itemValue?.ItemClass?.GetItemName();
#if DEBUG
        //ModLogger.DebugLog($"{d_MethodName}: trying to remove {stillNeeded} {itemName}");
#endif
        int originalNeeded = stillNeeded;
        var itemFilter = UniqueItemTypes.FromItemValue(itemValue);
        bool itemCanStack = ItemPropertiesCache.GetCanStack(itemValue);

        var allowedSourceTypes = context.GetAllowedSourceTypes();
        foreach (var sourceType in allowedSourceTypes)
        {
            if (stillNeeded <= 0)
            {
                break;
            }

            if (sourceType == null)
            {
                continue;
            }

            var nameInfo = TypeNames.GetNameInfo(sourceType);
            var fullSourceTypeName = TypeNames.GetFullName(nameInfo);

            var sourcesByType = context?.Sources?.DataStore?.GetSourcesByType(sourceType);
            var sourceCount = sourcesByType?.Count;
#if DEBUG
            //ModLogger.DebugLog($"{d_MethodName}: Processing {sourceCount} of {fullSourceTypeName}, stillNeeded {stillNeeded}");
#endif
            for (var iSource = 0; iSource < sourceCount; iSource++)
            {
                if (stillNeeded <= 0)
                {
                    break;
                }

                var source = sourcesByType[iSource];
                if (source == null)
                {
                    continue;
                }

                RemoveFromSource(d_MethodName, context, source, nameInfo, itemName, itemFilter, itemCanStack, ref stillNeeded, ignoreModdedItems, gameTrackedRemovedItems);
            }
        }

        return originalNeeded - stillNeeded;
    }

    private static void RemoveFromSource(string methodName, StorageContext context, IStorageSource source, TypeNames.TypeNameInfo nameInfo, string itemName,
        UniqueItemTypes filter, bool itemCanStack, ref int stillNeeded, bool ignoreModdedItems, IList<ItemStack> gameTrackedRemovedItems)
    {
        int originalNeeded = stillNeeded;

        // Use the pre-classified consumable stacks from the data store — these are live references
        // to the original ItemStack objects, so count mutations apply directly to the underlying storage.
        var itemStacks = context.Sources.DataStore.GetItemStacksBySource(source);
        if (itemStacks.Count == 0)
        {
            return;
        }

        var matchingStacks = GetMatchingStacks(itemStacks, filter);
        if (matchingStacks == null)
        {
            return;
        }

        DrainMatchingStacks(matchingStacks, itemCanStack, ref stillNeeded, ignoreModdedItems, gameTrackedRemovedItems, methodName);

        int removed = originalNeeded - stillNeeded;
        //ModLogger.DebugLog($"{methodName}: {nameInfo.Abbrev} | Removed {removed} {itemName}, stillNeeded {stillNeeded}");

        if (removed != 0)
        {
            context.Sources.DataStore.MarkStacksMutated();
            source.MarkModified();
        }

#if DEBUG
        if (stillNeeded < 0)
        {
            ModLogger.DebugLog($"{methodName}: stillNeeded after {nameInfo.Abbrev} should not be negative, but is {stillNeeded}");
            stillNeeded = 0;
        }
#endif
    }

    /// <summary>
    /// Collects the stacks in the source that match the filter, sorted ascending by count so the
    /// smallest stacks are consumed first.
    /// </summary>
    /// <param name="itemStacks">All stacks held by the source.</param>
    /// <param name="filter">The item filter the stacks have to match.</param>
    /// <returns>The matching stacks, or null when the source holds nothing that matches.</returns>
    private static List<ItemStack> GetMatchingStacks(List<ItemStack> itemStacks, UniqueItemTypes filter)
    {
        List<ItemStack> matchingStacks = null;
        for (int i = 0; i < itemStacks.Count; i++)
        {
            var stack = itemStacks[i];
            if (stack?.count > 0 && filter.Contains(stack))
            {
                matchingStacks ??= new List<ItemStack>(4);
                matchingStacks.Add(stack);
            }
        }

        if (matchingStacks == null)
        {
            return null;
        }

        if (matchingStacks.Count > 1)
        {
            matchingStacks.Sort(static (a, b) => a.count.CompareTo(b.count));
        }

        return matchingStacks;
    }

    /// <summary>
    /// Drains the matching stacks from the source until nothing more is needed or the stacks run out.
    /// </summary>
    /// <param name="matchingStacks">The stacks matching the requested item, smallest count first.</param>
    /// <param name="itemCanStack">Whether the item stacks, which decides how much is tracked per removal.</param>
    /// <param name="stillNeeded">How many items are still needed; reduced by what was removed.</param>
    /// <param name="ignoreModdedItems">Whether modded items are skipped.</param>
    /// <param name="gameTrackedRemovedItems">The list removed items are reported to, if any.</param>
    /// <param name="methodName">The calling method name for logging.</param>
    private static void DrainMatchingStacks(List<ItemStack> matchingStacks, bool itemCanStack, ref int stillNeeded, bool ignoreModdedItems, IList<ItemStack> gameTrackedRemovedItems, string methodName)
    {
        var stackLength = matchingStacks.Count;
        for (var iStack = 0; iStack < stackLength; iStack++)
        {
            if (stillNeeded <= 0)
            {
                break;
            }

            var stack = matchingStacks[iStack];
            if (stack.count <= 0)
            {
                continue;
            }

            var itemValue = stack.itemValue;
            if (ItemPropertiesCache.ShouldIgnoreModdedItem(itemValue, ignoreModdedItems))
            {
                continue;
            }

            var countToRemove = Math.Min(stack.count, stillNeeded);
            if (countToRemove <= 0)
            {
                ModLogger.DebugLog($"{methodName}: calculated countToRemove {countToRemove} is not positive for stack {ItemX.Info(stack)} and stillNeeded {stillNeeded}, stopping removal");
                break;
            }

            // Snapshot itemValue before mutation — Drain may clear the slot.
            int trackedCount = itemCanStack ? countToRemove : 1;
            gameTrackedRemovedItems?.Add(new ItemStack(itemValue.Clone(), trackedCount));

            int drained = SlotMutation.Drain(stack, countToRemove, itemCanStack);
            stillNeeded -= drained;
        }
    }
}