using System.Collections.Generic;
using System.Linq;
using BeyondStorage.Storage;

namespace BeyondStorage.Data;

/// <summary>
/// Utility class providing helper methods for ItemStack operations, validation, and formatting.
/// Contains methods for analyzing, comparing, and displaying ItemStack information.
/// </summary>
public static class ItemX
{
    #region ItemStack Information and Display

    /// <summary>
    /// Generates a formatted string representation of a collection of ItemStacks.
    /// </summary>
    /// <param name="stacks">The collection of ItemStacks to describe</param>
    /// <returns>A descriptive string showing count and details of all stacks</returns>
    public static string Info(IEnumerable<ItemStack> stacks)
    {
        if (stacks == null)
        {
            return "null stacks";
        }

        var stackList = new List<ItemStack>(stacks);

        var numStacks = stackList.Count;
        if (numStacks == 0)
        {
            return "empty stacks";
        }

        var stackDescr = $"{numStacks} stacks of ";
        var stackInfos = string.Join(", ", stackList.Select(stack => Info(stack)));

        return stackDescr + stackInfos;
    }

    /// <summary>
    /// Generates a formatted string representation of a single ItemStack.
    /// Format: "ItemName:Count" or "null:0" for invalid stacks.
    /// </summary>
    /// <param name="stack">The ItemStack to describe</param>
    /// <returns>A string in format "ItemName:Count" or "null:0" if invalid</returns>
    public static string Info(ItemStack stack)
    {
        if (stack == null)
        {
            return "null:0";
        }

        var itemName = NameOf(stack);
        var itemCount = stack?.count;

        return $"{itemName}:{itemCount}";
    }

    #endregion

    #region ItemStack Comparison and Validation

    /// <summary>
    /// Compares two ItemStacks for content equality, including item type, name, and count.
    /// Does not compare by reference - compares actual content values.
    /// </summary>
    /// <param name="stack1">First ItemStack to compare</param>
    /// <param name="stack2">Second ItemStack to compare</param>
    /// <returns>True if both stacks have the same item type, name, and count; otherwise false</returns>
    public static bool EqualContents(ItemStack stack1, ItemStack stack2)
    {
        // Handle null cases
        if (ReferenceEquals(stack1, stack2))
        {
            return true;
        }

        if (stack1 == null || stack2 == null)
        {
            return false;
        }

        // Compare counts first (fast comparison)
        if (stack1.count != stack2.count)
        {
            return false;
        }

        // Extract item names using helper method
        var name1 = NameOf(stack1);
        var name2 = NameOf(stack2);

        // Compare names (handles all null/empty cases)
        return string.Equals(name1, name2, System.StringComparison.Ordinal);
    }

    public static string NameOf(int itemType)
    {
        return ItemClassCache.LookupItemName(itemType);
    }

    public static string NameOf(ItemValue itemValue)
    {
        return ItemClassCache.LookupItemName(itemValue);
    }

    public static string NameOf(ItemStack itemStack)
    {
        return ItemClassCache.LookupItemName(itemStack);
    }

    public static string NameLocalisedOf(int itemType)
    {
        return ItemClassCache.LookupItemLocalisedName(itemType);
    }

    public static string NameLocalisedOf(ItemValue itemValue)
    {
        return ItemClassCache.LookupItemLocalisedName(itemValue);
    }

    public static string NameLocalisedOf(ItemStack itemStack)
    {
        return ItemClassCache.LookupItemLocalisedName(itemStack);
    }

    public static bool IsUsageType(ItemValue itemValue, ItemActionEntryUse.ConsumeType usage)
    {
        return (itemValue != null) && (UseageTypeOf(itemValue) == usage);
    }

    public static bool IsUsageType(ItemStack itemStack, ItemActionEntryUse.ConsumeType usage)
    {
        return (itemStack != null) && (UseageTypeOf(itemStack) == usage);
    }

    public static ItemActionEntryUse.ConsumeType UseageTypeOf(ItemValue itemValue)
    {
        return ItemClassCache.LookupItemUseageType(itemValue);
    }

    public static ItemActionEntryUse.ConsumeType UseageTypeOf(ItemStack itemStack)
    {
        return ItemClassCache.LookupItemUseageType(itemStack);
    }

    public static int MaxStackSizeOf(int itemType)
    {
        return ItemClassCache.LookupMaxStackSize(itemType);
    }

    public static int MaxStackSizeOf(ItemValue itemValue)
    {
        return ItemClassCache.LookupMaxStackSize(itemValue);
    }

    public static bool IsQuestItem(ItemStack itemStack)
    {
        return itemStack?.itemValue?.ItemClass?.IsQuestItem ?? false;
    }

    public static int MaxStackSizeOf(ItemStack itemStack)
    {
        return ItemClassCache.LookupMaxStackSize(itemStack);
    }

    public static int CurrentStackSizeOf(ItemStack itemStack)
    {
        return itemStack?.count ?? 0;
    }

    public static bool IsEmpty(ItemStack itemStack)
    {
        return (CurrentStackSizeOf(itemStack) == 0);
    }

    public static bool IsFull(ItemStack itemStack)
    {
        var maxSize = MaxStackSizeOf(itemStack);
        var currentSize = CurrentStackSizeOf(itemStack);

        // maxSize of 0 means the slot is empty or invalid, so we consider it not full
        return (maxSize > 0) && (currentSize >= maxSize);
    }

    public static bool IsPopulated(ItemStack itemStack)
    {
        return !IsEmpty(itemStack);
    }

    public static int ItemTypeOf(ItemStack itemStack)
    {
        return itemStack?.itemValue?.type ?? UniqueItemTypes.EMPTY;
    }

    /// <summary>
    /// Determines if an ItemStack contains valid item data and has a positive count.
    /// </summary>
    /// <param name="itemStack">The ItemStack to check for presence</param>
    /// <returns>True if the itemStack is not null, not empty, and has valid item data; otherwise false</returns>
    internal static bool IsStackPresent(ItemStack itemStack)
    {
        return itemStack != null && !itemStack.IsEmpty();
    }

    #endregion

    #region ItemStack Collection Management

    /// <summary>
    /// Removes invalid ItemStacks from the provided list in-place.
    /// Invalid stacks are those with zero/negative count, null itemValue, or missing ItemClass.
    /// </summary>
    /// <param name="stacks">The list of ItemStacks to purge (modified in-place)</param>
    public static void PurgeInvalidItemStacks(List<ItemStack> stacks)
    {
        if (stacks == null || stacks.Count == 0)
        {
            return;
        }

        stacks.RemoveAll(stack => !IsValidItemStack(stack));
    }

    /// <summary>
    /// Determines if an ItemStack is valid for operations.
    /// </summary>
    /// <param name="itemStack">The ItemStack to validate</param>
    /// <returns>True if the itemStack is valid; otherwise false</returns>
    public static bool IsValidItemStack(ItemStack itemStack)
    {
        return itemStack?.count > 0 &&
               itemStack.itemValue?.ItemClass != null &&
               !itemStack.itemValue.IsEmpty() &&
               !string.IsNullOrEmpty(NameOf(itemStack));
    }

    /// <summary>
    /// Extracts valid item types from ItemStacks, normalizing empty types to -1.
    /// </summary>
    /// <param name="stacks">List of ItemStacks to process</param>
    /// <returns>HashSet of valid item types</returns>
    private static HashSet<int> ExtractValidItemTypes(List<ItemStack> stacks)
    {
        var uniqueTypes = new HashSet<int>();

        foreach (var stack in stacks)
        {
            if (stack?.count <= 0 || stack.itemValue?.ItemClass == null)
            {
                continue;
            }

            int itemType = stack.itemValue.type <= 0 ? UniqueItemTypes.WILDCARD : stack.itemValue.type;
            uniqueTypes.Add(itemType);
        }

        return uniqueTypes;
    }

    #endregion

    #region Slot Location and Type Utilities

    /// <summary>
    /// Determines if the specified slot location represents a player inventory slot.
    /// Player inventory includes both backpack and toolbelt slots.
    /// </summary>
    /// <param name="location">The slot location type to check</param>
    /// <returns>True if the location is Backpack or ToolBelt; otherwise false</returns>
    internal static bool IsPlayerInventory(XUiC_ItemStack.StackLocationTypes location)
    {
        return location is XUiC_ItemStack.StackLocationTypes.Backpack or XUiC_ItemStack.StackLocationTypes.ToolBelt;
    }

    /// <summary>
    /// Determines if the specified slot location represents a storage container slot.
    /// This is the inverse of IsPlayerInventory - any slot that is not player inventory.
    /// </summary>
    /// <param name="location">The slot location type to check</param>
    /// <returns>True if the location is not a player inventory slot; otherwise false</returns>
    internal static bool IsStorageInventory(XUiC_ItemStack.StackLocationTypes location)
    {
        return !IsPlayerInventory(location);
    }

    /// <summary>
    /// Determines if the specified slot has any type of lock applied to it.
    /// Checks all possible lock types including user locks, quest locks, assembly locks, etc.
    /// </summary>
    /// <param name="slot">The XUiC_ItemStack slot to check for locks</param>
    /// <returns>True if any lock type is active on the slot; otherwise false</returns>
    internal static bool IsSlotLocked(XUiC_ItemStack slot)
    {
        if (slot == null)
        {
            return false;
        }

        return slot.IsLocked ||
               slot.StackLock ||
               slot.AssembleLock ||
               slot.QuestLock ||
               slot.ToolLock ||
               slot.HiddenLock ||
               slot.AttributeLock ||
               slot.UserLockedSlot;
    }

    #endregion

    #region Display and Formatting Helpers

    /// <summary>
    /// Converts a boolean presence value to a single character display format.
    /// Used for compact logging and debugging output.
    /// </summary>
    /// <param name="isPresent">Whether the item/itemStack is present</param>
    /// <returns>"1" if present, "0" if not present</returns>
    internal static string E(bool isPresent) => P(!isPresent);

    internal static string P(bool isPresent) => isPresent ? "1" : "0";

    /// <summary>
    /// Converts a boolean lock state to an emoji display format.
    /// Used for visual indication of lock status in logs and debugging.
    /// </summary>
    /// <param name="isLocked">Whether the slot/item is locked</param>
    /// <returns>🔒 if locked, 📂 if not locked</returns>
    internal static string L(bool isLocked) => isLocked ? "🔒" : "📂";

    /// <summary>
    /// Gets a human-readable inventory name based on whether the slot is in player inventory.
    /// Used for consistent naming in logs and user interface elements.
    /// </summary>
    /// <param name="isCurrentSlotPlayerInventory">True if the slot is in player inventory</param>
    /// <returns>"PLAYER" for player inventory slots, "STORAGE" for container slots</returns>
    internal static string GetInventoryName(bool isCurrentSlotPlayerInventory) =>
        isCurrentSlotPlayerInventory ? "PLAYER" : "STORAGE";

    #endregion

    #region ItemStackGrid Helpers

    /// <summary>
    /// Builds an ItemStack[] referencing the actual ItemStack objects inside the given ItemStackGrid,
    /// preserving the original Bag/Inventory GetSlots() semantics (shared references, not clones).
    /// </summary>
    /// <param name="itemGrid">The ItemStackGrid to extract slots from (Bag, Inventory, TEFeatureStorage, etc.)</param>
    /// <returns>
    /// An array whose elements are the same ItemStack instances held inside the grid,
    /// or an empty array if the grid is null or empty.
    /// </returns>
    /// <remarks>
    /// ItemStack is a reference type and the underlying ItemStackGrid stores its items internally as
    /// a single array. The old Bag.GetSlots()/Inventory.GetSlots() methods returned arrays containing
    /// those same references so callers could observe in-place mutations through them. Calling
    /// ItemStackGrid.CloneItems() would instead return deep copies, which breaks callers that rely on
    /// shared-reference semantics.
    /// </remarks>
    public static ItemStack[] GetSlotsFromGrid(ItemStackGrid itemGrid)
    {
        var items = itemGrid?.items;
        return items != null && items.Length > 0 ? items : [];
    }

    #endregion

    #region Item Filtering

    /// <summary>
    /// Core logic for filtering items based on locked slots and emptiness.
    /// Optimized with a single-pass loop to minimize allocations and improve performance.
    /// Empty slots are always filtered out.
    /// </summary>
    /// <param name="items">The item array to filter</param>
    /// <param name="filter">The inventory filter to apply (All, UnlockedOnly, or LockedOnly)</param>
    /// <param name="lockedSlots">The locked slots array, or null if slot locking is not supported</param>
    /// <returns>Array of non-empty ItemStack objects that pass the specified filter</returns>
    /// <remarks>
    /// - SmartTransferOperation.All: Returns all non-empty items regardless of lock status
    /// - SmartTransferOperation.UnlockedOnly: Returns only non-empty items from unlocked slots (or all if no lock data)
    /// - SmartTransferOperation.LockedOnly: Returns only non-empty items from locked slots (or all if no lock data)
    /// When lock data is unavailable, UnlockedOnly and LockedOnly behave identically to All.
    /// </remarks>
    public static ItemStack[] GetFilteredItems(ItemStack[] items, StorageFilter filter, PackedBoolArray lockedSlots = null)
    {
        int itemsLength = items.Length;
        int lockedSlotsLength = lockedSlots?.Length ?? 0;
        bool hasLockedSlots = lockedSlotsLength > 0;

        var result = new List<ItemStack>(itemsLength);

        for (int slotIndex = 0; slotIndex < itemsLength; slotIndex++)
        {
            var stack = items[slotIndex];

            // Always filter out empty slots
            if (stack == null || stack.count == 0)
            {
                continue;
            }

            // Apply lock-based filtering only when lock data is available
            if (hasLockedSlots)
            {
                // Slots beyond lockedSlots array length are treated as unlocked
                bool isLocked = (slotIndex < lockedSlotsLength) && lockedSlots[slotIndex];

                if (filter == StorageFilter.UnlockedOnly && isLocked)
                {
                    continue;
                }
                else if (filter == StorageFilter.LockedOnly && !isLocked)
                {
                    continue;
                }
            }

            result.Add(stack);
        }

        return [.. result];
    }

    #endregion
}