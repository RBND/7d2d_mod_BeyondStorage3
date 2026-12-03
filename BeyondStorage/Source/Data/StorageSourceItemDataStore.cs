using System;
using System.Collections.Generic;
using System.Linq;
using BeyondStorage.Caching;
using BeyondStorage.Diagnostics;
using BeyondStorage.Infrastructure;
using BeyondStorage.Storage;

namespace BeyondStorage.Data;

internal class StorageSourceItemDataStore
{
    private readonly Dictionary<IStorageSource, List<ItemStack>> _itemStacksBySource = [];
    private readonly Dictionary<ItemStack, IStorageSource> _sourcesByItemStack = new(ItemStackReferenceComparer.Instance);

    // Consume-eligible sources only.
    private readonly Dictionary<Type, List<IStorageSource>> _sourcesByType = [];
    private readonly FilterStacksStore _collectionStore = new();
    private readonly TargetDistanceStore _distanceStore = new();
    private readonly HashSet<IStorageSource> _registeredSources = [];

    private List<ItemStack> _coalescedCraftingStacks;
    private bool _coalescedCraftingStacksDirty = true;

    internal AllowedAdapterTypeList AllowedSourcesSnapshot
    {
        get;
    }

    internal StorageSourceItemDataStore(AllowedAdapterTypeList allowedSourcesSnapshot)
    {
        if (allowedSourcesSnapshot == null)
        {
            var error = $"{nameof(StorageSourceItemDataStore)}: {nameof(allowedSourcesSnapshot)} cannot be null.";
            ModLogger.DebugLog(error);
            throw new ArgumentNullException(nameof(allowedSourcesSnapshot), error);
        }

        AllowedSourcesSnapshot = allowedSourcesSnapshot;
    }

    /// <summary>
    /// Gets the list of allowed source types from configuration.
    /// </summary>
    /// <returns>Read-only list of allowed source types</returns>
    internal IReadOnlyList<Type> GetAllowedSourceTypes()
    {
        return AllowedSourcesSnapshot.GetAllowedSourceTypes();
    }

    /// <summary>
    /// Checks if a source type is allowed based on current configuration.
    /// </summary>
    /// <param name="sourceType">The source type to check</param>
    /// <returns>True if the source type is allowed</returns>
    internal bool IsAllowedSource(Type sourceType)
    {
        return AllowedSourcesSnapshot.IsAllowedSource(sourceType);
    }

    internal void MarkStacksMutated()
    {
        _coalescedCraftingStacksDirty = true;
    }

    /// <summary>
    /// Clears all relationships from the data store, removing all storage sources and item stacks.
    /// </summary>
    public void Clear()
    {
        _itemStacksBySource.Clear();
        _sourcesByItemStack.Clear();
        _sourcesByType.Clear();
        _registeredSources.Clear();
        _collectionStore.Clear();
        _distanceStore.Clear();
        _coalescedCraftingStacks = null;
        _coalescedCraftingStacksDirty = true;
    }

    /// <summary>
    /// Registers a storage source with the data store.
    /// Validates the source, classifies its consumable stacks, and if the source also
    /// implements <see cref="IStorageTarget"/>, registers it as a push target.
    /// </summary>
    /// <param name="source">The storage source to register</param>
    /// <param name="distance">Distance from the player, used for push target sorting</param>
    /// <param name="consumableStacksRegistered">Number of non-empty stacks successfully registered for pull operations</param>
    public void RegisterSource(IStorageSource source, float distance, out int consumableStacksRegistered)
    {
#if DEBUG
        const string d_MethodName = nameof(RegisterSource);
#endif
        consumableStacksRegistered = 0;

        if (!ValidateSource(source))
        {
            return;
        }

        if (!_registeredSources.Add(source))
        {
#if DEBUG
            ModLogger.DebugLog($"{d_MethodName}: Source '{TypeNames.GetName(source.GetSourceType())}' already registered, skipping");
#endif
            return;
        }

        int countBefore = _sourcesByItemStack.Count;

        if (source is IStorageTarget target)
        {
            // Single read of the underlying storage — single pass classifies consumable stacks
            // and builds both slot maps simultaneously
            var slotData = target.GetSlotData();
            RegisterTargetableSource(source, target, distance, slotData);
        }
        else
        {
            // Pull-only source (e.g. collector, vehicle, drone) — implements IStorageSource but not IStorageTarget.
            // These sources are never push targets, so no slot maps are needed.
            // A separate GetAllItemStacks() call is required here because there is no slotData
            // from which to reuse AllSlots — unlike the IStorageTarget path above which shares
            // a single read between consumable classification and slot map building.
            RegisterConsumableStacks(source, source.GetAllItemStacks());
        }

        consumableStacksRegistered = _sourcesByItemStack.Count - countBefore;
        if (consumableStacksRegistered > 0)
        {
            _coalescedCraftingStacksDirty = true;
        }
    }

    /// <summary>
    /// Registers consumable stacks in a single pass through <see cref="SourceSlotData.AllSlots"/>
    /// and defers <see cref="SlotMaps"/> construction to <see cref="TargetDistanceStore"/> when
    /// Smart Push/Pull actually runs.
    /// </summary>
    private void RegisterTargetableSource(IStorageSource source, IStorageTarget target, float distance, SourceSlotData slotData)
    {
        var items = slotData.AllSlots;
        for (int i = 0; i < items.Length; i++)
        {
            var stack = items[i];
            if (ItemX.IsPopulated(stack))
            {
                RegisterConsumableStack(source, stack);
            }
        }

        _distanceStore.Add(target, distance, slotData);
    }

    /// <summary>
    /// Returns true if the source is non-null and its type is allowed by the current configuration.
    /// </summary>
    private bool ValidateSource(IStorageSource source)
    {
        const string d_MethodName = nameof(ValidateSource);

        if (source == null)
        {
            ModLogger.DebugLog($"{d_MethodName}(NULL): Null storage source supplied");
            return false;
        }

        var sourceType = source.GetSourceType();
        if (!IsAllowedSource(sourceType))
        {
            var sourceTypeAbbrev = TypeNames.GetAbbrev(sourceType);
            ModLogger.DebugLog($"{d_MethodName}({sourceTypeAbbrev}): Source type {sourceType.Name} not allowed, skipping");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Iterates <paramref name="stacks"/>, registering each non-empty slot as a consumable stack.
    /// Classification — non-empty = consumable — is applied here, not in the source.
    /// </summary>
    private void RegisterConsumableStacks(IStorageSource source, ItemStack[] stacks)
    {
        for (int i = 0; i < stacks.Length; i++)
        {
            var stack = stacks[i];
            if (ItemX.IsPopulated(stack))
            {
                RegisterConsumableStack(source, stack);
            }
        }
    }

    /// <summary>
    /// Registers a single validated consumable stack against its source.
    /// Logs and silently skips duplicate registrations.
    /// </summary>
    private void RegisterConsumableStack(IStorageSource source, ItemStack stack)
    {
#if DEBUG
        const string d_MethodName = nameof(RegisterConsumableStack);
#endif
        // All stack validation is done in the caller, so we assume stack is valid here

        // Check if this stack is already in the data store
        if (_sourcesByItemStack.ContainsKey(stack))
        {
#if DEBUG
            if (_sourcesByItemStack.TryGetValue(stack, out var existingStorageSource))
            {
                var sourceTypeName = TypeNames.GetName(source.GetSourceType());
                var itemName = stack?.itemValue?.ItemClass?.Name ?? "Unknown";
                if (existingStorageSource.Equals(source))
                {
                    ModLogger.DebugLog($"{d_MethodName}: ItemStack '{itemName}' is already associated with this {sourceTypeName} source");
                }
                else
                {
                    ModLogger.DebugLog($"{d_MethodName}: ItemStack '{itemName}' is already associated with a different source");
                }
            }
#endif
            return;
        }

        // Associate the stack with the source
        if (!_itemStacksBySource.TryGetValue(source, out var itemStacks))
        {
            // Add to source tracking
            itemStacks = CollectionFactory.CreateItemStackList(CollectionFactory.DEFAULT_PER_SOURCE_LIST_CAPACITY);
            _itemStacksBySource[source] = itemStacks;

            // Add to type tracking
            var sourceType = source.GetSourceType();
            if (!_sourcesByType.TryGetValue(sourceType, out var sourcesOfType))
            {
                sourcesOfType = CollectionFactory.CreateStorageSourceList();
                _sourcesByType[sourceType] = sourcesOfType;
            }

            sourcesOfType.Add(source);
        }

        itemStacks.Add(stack);
        _sourcesByItemStack[stack] = source;

        // Prebuild TWO filter lists for each stack:
        // 1. Add to master unfiltered cache (contains ALL items)
        _collectionStore.AddStackForFilter(UniqueItemTypes.Unfiltered, stack);

        // 2. Add to specific item type filter (contains only items of this type)
        _collectionStore.AddStackForItemType(stack);
    }

    /// <summary>
    /// Returns all consume-eligible sources of type <typeparamref name="T"/>.
    /// </summary>
    public IReadOnlyList<IStorageSource> GetSourcesByType<T>() where T : class, IStorageSource
    {
        return GetSourcesByType(typeof(T));
    }

    /// <inheritdoc cref="GetSourcesByType{T}"/>
    public IReadOnlyList<IStorageSource> GetSourcesByType(Type sourceType)
    {
        const string d_MethodName = nameof(GetSourcesByType);

        if (sourceType == null)
        {
            ModLogger.DebugLog($"{d_MethodName}(NULL) | Null source type supplied, returning empty list");
            return [];
        }

        // Use the generic helper to find all matching source lists
        var matchingSourceLists = TypeMatchingHelper.FindAllAssignableMatches(sourceType, _sourcesByType);

        // Flatten all the source lists into a single result
        var result = new List<IStorageSource>(matchingSourceLists.Count == 1 ? matchingSourceLists[0].Count : 16);
        foreach (var sourceList in matchingSourceLists)
        {
            result.AddRange(sourceList);
        }

        return result.AsReadOnly();
    }

    public List<ItemStack> GetItemStacksBySource(IStorageSource source)
    {
        if (_itemStacksBySource.TryGetValue(source, out List<ItemStack> result))
        {
            return result;
        }

        return [];
    }

    internal bool IsItemsSeenBefore(UniqueItemTypes filter)
    {
        if (filter == null)
        {
            return false; // No filter means no items can have been discovered
        }

        // We just test if this filter has been found before
        var result = _collectionStore.IsFilterKnown(filter);
        return result;  // If the actual itemcount is 0, that's fine.
    }

    internal bool AnyItemsLeft(int itemType)
    {
        if (!_collectionStore.TryGetStacksForItemType(itemType, out var itemList))
        {
            return false;
        }

        for (int i = 0; i < itemList.Count; i++)
        {
            var stack = itemList[i];
            if (stack?.count > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines if any items matching the specified filter are currently available (count > 0).
    /// This method first checks the cache for efficiency, then examines actual stack counts.
    /// </summary>
    /// <param name="filter">The filter to check for available items</param>
    /// <returns>True if any stacks matching the filter have count > 0; false otherwise</returns>
    internal bool AnyItemsLeft(UniqueItemTypes filter)
    {
        if (filter == null)
        {
            return false; // No filter means no items can be found
        }

        if (filter.Count == 1 && !filter.IsUnfiltered)
        {
            return AnyItemsLeft(filter.GetSingleType());
        }

        // Fast path: check cache first to avoid expensive list iteration
        // If we've never seen items of this type, we can return false immediately
        if (!IsItemsSeenBefore(filter))
        {
            return false; // No items of this type have been seen before, so none can be left
        }

        // Get the prebuilt list and check if any valid stacks exist
        var itemList = GetItemStacksForFilter(filter);

        for (int i = 0; i < itemList.Count; i++)
        {
            var stack = itemList[i];
            if (stack?.count > 0)
            {
                return true; // Found at least one valid stack
            }
        }

        return false; // No valid stacks found
    }

    /// <summary>
    /// Gets all item stacks for the specified filter.
    /// Since we prebuild all filter lists during registration, this returns the prebuilt lists.
    /// </summary>
    /// <param name="filter">The filter to apply (null means unfiltered)</param>
    /// <returns>Prebuilt list of item stacks for the specified filter</returns>
    internal IList<ItemStack> GetItemStacksForFilter(UniqueItemTypes filter)
    {
        filter ??= UniqueItemTypes.Unfiltered;

        // Since we prebuild all filters during registration, the list should exist
        if (_collectionStore.ContainsStacksForFilter(filter, out var itemList))
        {
            return itemList;
        }

        // If we reach here, it means the filter wasn't prebuilt (no items of this type exist)
        // It's not an error, just return an empty list, because there are no items matching this filter
        return CollectionFactory.EmptyItemStackList;
    }

    /// <summary>
    /// Returns a coalesced list of valid storage stacks (one stack per distinct stackable item type,
    /// and individual stacks for mod-slot items) for crafting list/count checks.
    /// Reduces thousands of duplicate chest stacks to ~100-200 entries.
    /// </summary>
    internal List<ItemStack> GetCoalescedCraftingStacks()
    {
        if (!_coalescedCraftingStacksDirty && _coalescedCraftingStacks != null)
        {
            return _coalescedCraftingStacks;
        }

        var byType = _collectionStore.StacksByItemType;
        var coalesced = new List<ItemStack>(byType.Count);

        foreach (var kvp in byType)
        {
            CoalesceStacksForItemType(kvp.Value, coalesced);
        }

        _coalescedCraftingStacks = coalesced;
        _coalescedCraftingStacksDirty = false;
        return coalesced;
    }

    /// <summary>
    /// Coalesces every stack registered for a single item type into the output list.
    /// A lone stack is kept as-is, stacks of a normal item are merged into one stack holding the total
    /// count, and items with mod slots keep their individual stacks so modded slots are not lost.
    /// </summary>
    /// <param name="stacks">All stacks registered for one item type.</param>
    /// <param name="coalesced">The output list the coalesced stacks are appended to.</param>
    private static void CoalesceStacksForItemType(List<ItemStack> stacks, List<ItemStack> coalesced)
    {
        int stackCount = stacks.Count;
        if (stackCount == 0)
        {
            return;
        }

        ItemStack sample = null;
        int totalCount = 0;
        for (int i = 0; i < stackCount; i++)
        {
            var stack = stacks[i];
            if (IsValidCraftingStack(stack))
            {
                sample ??= stack;
                totalCount += stack.count;
            }
        }

        if (sample == null || totalCount <= 0)
        {
            return;
        }

        if (stackCount == 1)
        {
            coalesced.Add(sample);
            return;
        }

        if (!ItemPropertiesCache.GetHasModSlots(sample.itemValue))
        {
            coalesced.Add(new ItemStack(sample.itemValue, totalCount));
            return;
        }

        AddValidCraftingStacks(stacks, coalesced);
    }

    /// <summary>
    /// Appends every valid stack of an item type to the output list, keeping mod slots intact.
    /// </summary>
    /// <param name="stacks">All stacks registered for one item type.</param>
    /// <param name="coalesced">The output list the valid stacks are appended to.</param>
    private static void AddValidCraftingStacks(List<ItemStack> stacks, List<ItemStack> coalesced)
    {
        for (int i = 0; i < stacks.Count; i++)
        {
            var stack = stacks[i];
            if (IsValidCraftingStack(stack))
            {
                coalesced.Add(stack);
            }
        }
    }

    /// <summary>
    /// Returns true if the stack can take part in crafting checks: it holds items, has a resolved item
    /// class, and is not an empty stack.
    /// </summary>
    /// <param name="stack">The stack to test.</param>
    private static bool IsValidCraftingStack(ItemStack stack)
    {
        return stack?.count > 0 && stack.itemValue?.ItemClass != null && !stack.itemValue.IsEmpty();
    }

    internal int GetFilteredItemCount(int itemType)
    {
        if (!_collectionStore.TryGetStacksForItemType(itemType, out var itemList))
        {
            return 0;
        }

        int result = 0;
        for (int i = 0; i < itemList.Count; i++)
        {
            var stack = itemList[i];
            if (stack?.count > 0)
            {
                result += stack.count;
            }
        }

        return result;
    }

    /// <summary>
    /// Counts the total number of items matching the specified filter across all cached stacks.
    /// Only counts items with stack.count > 0.
    /// </summary>
    /// <param name="filter">The filter to apply for counting items</param>
    /// <returns>Total count of items matching the filter; 0 if filter is null or no items found</returns>
    internal int GetFilteredItemCount(UniqueItemTypes filter)
    {
        if (filter == null)
        {
            return 0;
        }

        if (filter.Count == 1 && !filter.IsUnfiltered)
        {
            return GetFilteredItemCount(filter.GetSingleType());
        }

        // Fast path: check cache first
        if (!IsItemsSeenBefore(filter))
        {
            return 0;
        }

        var itemList = GetItemStacksForFilter(filter);

        // Direct iteration without intermediate variables for maximum performance
        int result = 0;
        for (int i = 0; i < itemList.Count; i++)
        {
            var count = itemList[i]?.count ?? 0;
            if (count > 0)
            {
                result += count;
            }
        }

        return result;
    }

    /// <summary>
    /// Gets diagnostic information about the current state of the data store.
    /// </summary>
    public string GetDiagnosticInfo()
    {
        var totalSources = _itemStacksBySource.Count;
        var totalStacks = _sourcesByItemStack.Count;
        var totalTypes = _sourcesByType.Count;
        var storedFilters = _collectionStore.StoredFiltersCount;

        var info = $"[DataStore] Sources: {totalSources}, Stacks: {totalStacks} (master), Types: {totalTypes}, Filters: {storedFilters}";

        if (_sourcesByType.Count > 0)
        {
            var details = string.Join(", ", _sourcesByType.Select(kvp =>
            {
                var sourceType = kvp.Key;
                var abbrev = TypeNames.GetAbbrev(sourceType);
                var count = kvp.Value.Count;
                return $"{abbrev}:{count}";
            }));
            info = $"{info} [{details}]";
        }

        return info;
    }

    /// <summary>
    /// Gets comprehensive diagnostic information including filter store state.
    /// </summary>
    public string GetComprehensiveDiagnosticInfo()
    {
        var dataStoreInfo = GetDiagnosticInfo();
        var filterStoreInfo = _collectionStore.GetDiagnosticInfo();

        return $"{dataStoreInfo} | FilterStore: {filterStoreInfo}";
    }

    internal IReadOnlyList<StorageTargetAdapter> GetClosestStorageSources(AllowedAdapterTypeList allowedAdapterTypes, ItemScope filter)
    {
        // These are already naturally in the config.range, because of the tile entity discovery process
        var storages = _distanceStore.GetClosestStorageSources(allowedAdapterTypes, filter);
        return storages;
    }

    /// <summary>
    /// Returns every distinct item type currently registered in this data store (i.e. present in at
    /// least one registered source with count > 0). Backed by the per-item-type filters that
    /// <see cref="RegisterConsumableStack"/> already builds during the single registration pass, so
    /// this does not re-walk any storage source.
    /// </summary>
    internal IReadOnlyCollection<int> GetKnownItemTypes()
    {
        return _collectionStore.StacksByItemType.Keys;
    }

    /// <summary>
    /// Ranks the currently-known item types accepted by <paramref name="isCandidate"/> by
    /// <paramref name="scoreSelector"/> (primary descending, then secondary descending, then tertiary
    /// descending, then pooled count descending as a final tiebreak), returning at most
    /// <paramref name="topN"/> entries. Count is always used as an availability filter (items with 0
    /// in storage are excluded) and reported for display; it only acts as a rank key once the score
    /// keys are tied — e.g. the Useables window ranks food by nutrition value (primary) then net
    /// health effect (secondary) then net buff/debuff count (tertiary).
    /// </summary>
    /// <param name="isCandidate">
    /// O(1) membership test for a category, e.g. <see cref="UseableItemStore.IsHealItem"/>. Passed as
    /// a predicate rather than a collection so this store never needs to know the concrete set type.
    /// </param>
    internal IReadOnlyList<(int ItemType, int Count)> GetTopItemsByScore(Func<int, bool> isCandidate, Func<int, (float Primary, float Secondary, float Tertiary)> scoreSelector, int topN)
    {
        if (isCandidate == null || scoreSelector == null || topN <= 0)
        {
            return [];
        }

        var candidates = CollectScoreCandidates(isCandidate, scoreSelector);
        candidates.Sort(CompareScoreCandidates);

        var top = new List<(int ItemType, int Count)>(topN);
        for (int i = 0; i < candidates.Count && i < topN; i++)
        {
            top.Add((candidates[i].ItemType, candidates[i].Count));
        }

        return top;
    }

    private List<(int ItemType, int Count, float Primary, float Secondary, float Tertiary)> CollectScoreCandidates(Func<int, bool> isCandidate, Func<int, (float Primary, float Secondary, float Tertiary)> scoreSelector)
    {
        var byType = _collectionStore.StacksByItemType;
        var candidates = new List<(int ItemType, int Count, float Primary, float Secondary, float Tertiary)>();

        foreach (var kvp in byType)
        {
            int itemType = kvp.Key;
            if (!isCandidate(itemType))
            {
                continue;
            }

            var stacks = kvp.Value;
            int count = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                var stack = stacks[i];
                if (stack?.count > 0)
                {
                    count += stack.count;
                }
            }

            if (count <= 0)
            {
                continue;
            }

            var (primary, secondary, tertiary) = scoreSelector(itemType);
            candidates.Add((itemType, count, primary, secondary, tertiary));
        }

        return candidates;
    }

    /// <summary>
    /// Orders candidates by primary descending, then secondary descending, then tertiary descending,
    /// then count descending, with item type as the final tiebreak so the order is fully deterministic
    /// even when scores and counts are identical (List.Sort is not stable). Candidate count is bounded
    /// by distinct item types actually in storage, so a full sort is simpler than bounded insertion.
    /// </summary>
    private static int CompareScoreCandidates(
        (int ItemType, int Count, float Primary, float Secondary, float Tertiary) a,
        (int ItemType, int Count, float Primary, float Secondary, float Tertiary) b)
    {
        int cmp = b.Primary.CompareTo(a.Primary);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = b.Secondary.CompareTo(a.Secondary);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = b.Tertiary.CompareTo(a.Tertiary);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = b.Count.CompareTo(a.Count);
        return cmp != 0 ? cmp : a.ItemType.CompareTo(b.ItemType);
    }
}
