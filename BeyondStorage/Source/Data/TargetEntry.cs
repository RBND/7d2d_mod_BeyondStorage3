using BeyondStorage.Storage;

namespace BeyondStorage.Data;

/// <summary>
/// A single registered push/pull target held by <see cref="TargetDistanceStore"/>.
/// Pairs the target with its distance from the player and lazily builds slot maps on demand.
/// </summary>
internal sealed class TargetEntry
{
    internal IStorageTarget Storage { get; }
    internal float Distance { get; }
    internal SourceSlotData SlotData { get; }

    private SlotMaps _all;
    private SlotMaps _pushable;
    private SlotMaps _loadout;
    private SlotMaps _empty;

    internal TargetEntry(IStorageTarget storage, float distance, SourceSlotData slotData)
    {
        Storage = storage;
        Distance = distance;
        SlotData = slotData;
    }

    internal SlotMaps GetOrBuildSlotMaps(ItemScope scope)
    {
        return scope switch
        {
            ItemScope.All => _all ??= SlotMaps.BuildForScope(SlotData, ItemScope.All),
            ItemScope.Pushable => _pushable ??= SlotMaps.BuildForScope(SlotData, ItemScope.Pushable),
            ItemScope.Loadout => _loadout ??= SlotMaps.BuildForScope(SlotData, ItemScope.Loadout),
            ItemScope.Empty => _empty ??= SlotMaps.BuildForScope(SlotData, ItemScope.Empty),
            _ => null,
        };
    }
}
