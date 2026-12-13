using System;
using System.Collections.Generic;
using BeyondStorage.Infrastructure;

namespace BeyondStorage.Data;

internal class StorageTargetAdapter : IEquatable<StorageTargetAdapter>
{
    internal const int DEFAULT_TARGET_ADAPTER_LIST_CAPACITY = 48;

    private readonly IStorageTarget _source;

    private readonly List<ItemStack> _emptySlots;

    private readonly Dictionary<int, List<ItemStack>> _filledSlots;
    private readonly Dictionary<int, List<ItemStack>> _partialSlots;

    // True for adapters built from a scope whose slot map only ever contains empty slots
    // (e.g. ItemScope.Empty) — such adapters can never have a filled/partial entry for any
    // item type, so the "storage already stocks this item type" eligibility check in
    // GetNextEmptyStackFor must be skipped, or it would never return a slot.
    private readonly bool _anyItemTypeEligibleForEmptySlots;

    public StorageTargetAdapter(IStorageTarget source, float distance, SlotMaps maps, bool anyItemTypeEligibleForEmptySlots)
    {
        _source = source;
        Distance = distance;
        _anyItemTypeEligibleForEmptySlots = anyItemTypeEligibleForEmptySlots;

        maps.GetSlotDataLists(out _filledSlots, out _partialSlots, out _emptySlots);
    }

    internal static List<StorageTargetAdapter> CreateTargetAdapterList()
    {
        return new List<StorageTargetAdapter>(DEFAULT_TARGET_ADAPTER_LIST_CAPACITY);
    }

    public float Distance
    {
        get;
    }

    public bool Equals(StorageTargetAdapter other)
    {
        if (other == null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return _source.Equals(other._source);
    }

    public override bool Equals(object obj)
    {
        return Equals(obj as StorageTargetAdapter);
    }

    public override int GetHashCode()
    {
        return _source?.GetHashCode() ?? 0;
    }

    private void ClassifySlot(ItemStack slot)
    {
        var itemType = ItemX.ItemTypeOf(slot);
        if (itemType == UniqueItemTypes.EMPTY || ItemX.IsEmpty(slot))
        {
            _emptySlots.Add(slot);
        }
        else if (ItemX.IsFull(slot))
        {
            RegisterSlot(_filledSlots, itemType, slot);
        }
        else
        {
            RegisterSlot(_partialSlots, itemType, slot);
        }
    }

    internal void ReclassifySlot(ItemStack slot)
    {
        const string d_MethodName = nameof(ReclassifySlot);

        if (slot == null)
        {
            ModLogger.DebugLog($"{d_MethodName}: Attempted to reclassify a null slot, ignoring");
            return;
        }

        var itemType = ItemX.ItemTypeOf(slot);
        if (itemType == UniqueItemTypes.EMPTY)
        {
            ModLogger.DebugLog($"{d_MethodName}: Slot has empty item type, cannot determine source list");
            return;
        }

        // Check filled slots first
        if (_filledSlots.TryGetValue(itemType, out var filledList))
        {
            var slotIndex = filledList.LastIndexOfReference(slot);
            if (slotIndex >= 0)
            {
                ReclassifySlot(filledList, slot, slotIndex);
                return;
            }
        }

        // Check partial slots independently
        if (_partialSlots.TryGetValue(itemType, out var partialList))
        {
            var slotIndex = partialList.LastIndexOfReference(slot);
            if (slotIndex >= 0)
            {
                ReclassifySlot(partialList, slot, slotIndex);
                return;
            }
        }

        // Check empty slots from the tail — the slot returned by GetNextEmptyStackFor is always at Count-1
        var emptySlotIndex = _emptySlots.LastIndexOfReference(slot);
        if (emptySlotIndex >= 0)
        {
            _emptySlots.RemoveAt(emptySlotIndex);
            ClassifySlot(slot);
            return;
        }

        // Only log if not found anywhere
        ModLogger.DebugLog($"{d_MethodName}: Slot not found in any list for item type {ItemX.NameOf(itemType)}");
    }

    private void ReclassifySlot(IList<ItemStack> currentList, ItemStack slot, int slotIndex)
    {
        currentList.RemoveAt(slotIndex);
        ClassifySlot(slot);
    }

    private void RegisterSlot(Dictionary<int, List<ItemStack>> registry, int itemType, ItemStack slot)
    {
        if (!registry.TryGetValue(itemType, out var slots))
        {
            slots = new List<ItemStack>(CollectionFactory.DEFAULT_ITEMTYPE_LIST_CAPACITY);
            registry[itemType] = slots;
        }

        slots.Add(slot);
    }

    /// <summary>
    /// Returns the next empty slot eligible to receive <paramref name="itemType"/>, or null if none qualify.
    /// Unless this adapter was built with unrestricted empty-slot eligibility, an empty slot only
    /// qualifies if this storage already holds the item type in a filled or partial slot — this keeps
    /// items consolidated into storages that already stock them rather than spreading a single item
    /// type across every storage with free space.
    /// </summary>
    internal ItemStack GetNextEmptyStackFor(int itemType)
    {
        if (_emptySlots.Count == 0)
        {
            return null;
        }

        if (_anyItemTypeEligibleForEmptySlots)
        {
            // This will be the "first available" slot in the storage, starting from top to bottom, left to right
            return _emptySlots[_emptySlots.Count - 1];
        }

        // Only eligible to fill an empty slot if the storage already holds this item type
        if ((_filledSlots.TryGetValue(itemType, out var filledList) && filledList.Count > 0)
            || (_partialSlots.TryGetValue(itemType, out var partialList) && partialList.Count > 0))
        {
            // This will be the "first available" slot in the storage, starting from top to bottom, left to right
            return _emptySlots[_emptySlots.Count - 1];
        }

        return null;
    }

    /// <summary>
    /// Returns a fully-stacked slot already holding <paramref name="itemType"/>, or null if none exist.
    /// </summary>
    internal ItemStack GetNextFilledStackFor(int itemType)
    {
        if (_filledSlots.TryGetValue(itemType, out var slots))
        {
            var count = slots.Count;
            if (count > 0)
            {
                return slots[count - 1];
            }
        }

        return null;
    }

    /// <summary>
    /// Used by push: returns the partial slot holding <paramref name="itemType"/> with the most items
    /// (closest to full), so pushes complete existing stacks before starting new ones.
    /// </summary>
    internal ItemStack GetNextPartialStackFor(int itemType)
    {
        if (!_partialSlots.TryGetValue(itemType, out var slots) || slots.Count == 0)
        {
            return null;
        }

        var best = slots[0];
        for (int i = 1; i < slots.Count; i++)
        {
            if (slots[i].count > best.count)
            {
                best = slots[i];
            }
        }

        return best;
    }

    /// <summary>
    /// Used by pull: returns the partial slot holding <paramref name="itemType"/> with the fewest items
    /// first so it empties completely, then falls back to a filled slot. This consolidates storage over time.
    /// </summary>
    internal ItemStack GetNextPopulatedStackFor(int itemType)
    {
        if (_partialSlots.TryGetValue(itemType, out var partialSlots) && partialSlots.Count > 0)
        {
            var best = partialSlots[0];
            for (int i = 1; i < partialSlots.Count; i++)
            {
                if (partialSlots[i].count < best.count)
                {
                    best = partialSlots[i];
                }
            }
            return best;
        }

        return GetNextFilledStackFor(itemType);
    }

    internal string GetName()
    {
        if (_source == null)
        {
            return "null source in target has no name";
        }

        return _source.GetName();
    }

    public void MarkModified()
    {
        _source?.MarkModified();
    }

    /// <summary>
    /// Invokes the bulk change finaliser of the underlying storage source. Called once at the end
    /// of a batch for every storage that actually changed, so a vehicle or drone can push its
    /// final bag state to the server and to the other clients.
    /// </summary>
    public void FinaliseBulkChange()
    {
        _source?.FinaliseBulkChange();
    }

    internal bool IsSameSource(IStorageSource other)
    {
        var result = _source.Equals(other);

        return result;
    }

    /// <summary>
    /// Returns the vehicle backing this target, or null when the target is not a vehicle.
    /// </summary>
    internal EntityVehicle GetVehicle()
    {
        return _source is StorageSourceAdapter<EntityVehicle> vehicleSource ? vehicleSource.StorageSource : null;
    }
}
