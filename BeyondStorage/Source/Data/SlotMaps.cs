using System;
using System.Collections.Generic;

namespace BeyondStorage.Data;

/// <summary>
/// Pre-classified slot maps built lazily on demand per scope and cloned per operation.
/// Separates the slot classification work from StorageTargetAdapter construction.
/// </summary>
internal sealed class SlotMaps
{
    internal const int DEFAULT_ITEMTYPES_CAPACITY = 16;

    private readonly int _itemListCapacity;

    private readonly Dictionary<int, List<ItemStack>> _filled;
    private readonly Dictionary<int, List<ItemStack>> _partial;
    private readonly List<ItemStack> _empty;

    internal SlotMaps() : this(DEFAULT_ITEMTYPES_CAPACITY) { }

    internal SlotMaps(int itemListCapacity)
    {
        _itemListCapacity = Math.Min(Math.Max(itemListCapacity, 4), DEFAULT_ITEMTYPES_CAPACITY);

        _filled = new Dictionary<int, List<ItemStack>>(_itemListCapacity);
        _partial = new Dictionary<int, List<ItemStack>>(_itemListCapacity);
        _empty = new List<ItemStack>(_itemListCapacity);
    }

    /// <summary>
    /// Builds a SlotMaps instance for a single <see cref="Storage.ItemScope"/> directly from
    /// <paramref name="slotData"/>. Only called on demand during Smart Push/Pull operations.
    /// </summary>
    internal static SlotMaps BuildForScope(SourceSlotData slotData, Storage.ItemScope scope)
    {
        var items = slotData.AllSlots;
        if (items == null || items.Length == 0)
        {
            return new SlotMaps(4);
        }

        var lockedSlots = slotData.LockedSlots;
        var itemsLength = items.Length;
        var lockedLength = lockedSlots?.Length ?? 0;
        var hasLocks = lockedLength > 0;

        if (scope == Storage.ItemScope.Loadout && !hasLocks)
        {
            return new SlotMaps(4);
        }

        var maps = new SlotMaps(itemsLength);

        for (int i = 0; i < itemsLength; i++)
        {
            var stack = items[i];
            bool isLocked = hasLocks && i < lockedLength && lockedSlots[i];

            switch (scope)
            {
                case Storage.ItemScope.All:
                    maps.RegisterSlot(stack);
                    break;
                case Storage.ItemScope.Pushable:
                    if (!isLocked)
                    {
                        maps.RegisterSlot(stack);
                    }
                    break;
                case Storage.ItemScope.Loadout:
                    if (isLocked && ItemX.IsPopulated(stack))
                    {
                        maps.RegisterSlot(stack);
                    }
                    break;
                case Storage.ItemScope.Empty:
                    if (!ItemX.IsPopulated(stack))
                    {
                        maps.RegisterSlot(stack);
                    }
                    break;
            }
        }

        return maps;
    }

    /// <summary>
    /// Creates a per-operation copy. The cloned maps share ItemStack references
    /// but have independent list and dictionary structures, allowing safe mutation
    /// via ReclassifySlot without affecting the cached originals.
    /// </summary>
    internal SlotMaps Clone()
    {
        var clone = new SlotMaps(_itemListCapacity);

        foreach (var kvp in _filled)
        {
            var filledList = new List<ItemStack>(kvp.Value);
            filledList.Reverse();
            clone._filled[kvp.Key] = filledList;
        }

        foreach (var kvp in _partial)
        {
            var partialList = new List<ItemStack>(kvp.Value);
            partialList.Reverse();
            clone._partial[kvp.Key] = partialList;
        }

        if (_empty.Count > 0)
        {
            clone._empty.AddRange(_empty);
            clone._empty.Reverse();
        }

        return clone;
    }

    internal void GetSlotDataLists(out Dictionary<int, List<ItemStack>> filledSlots, out Dictionary<int, List<ItemStack>> partialSlots, out List<ItemStack> emptySlots)
    {
        filledSlots = _filled;
        partialSlots = _partial;
        emptySlots = _empty;
    }

    /// <summary>
    /// Classifies and adds a single slot into the appropriate map.
    /// </summary>
    internal void RegisterSlot(ItemStack slot)
    {
        var itemType = ItemX.ItemTypeOf(slot);

        if (itemType == UniqueItemTypes.EMPTY || ItemX.IsEmpty(slot))
        {
            _empty.Add(slot);
            return;
        }

        var registry = ItemX.IsFull(slot) ? _filled : _partial;
        if (!registry.TryGetValue(itemType, out var slots))
        {
            slots = new List<ItemStack>(CollectionFactory.DEFAULT_ITEMTYPE_LIST_CAPACITY);
            registry[itemType] = slots;
        }

        slots.Add(slot);
    }
}