using System;
using System.Collections.Generic;
using BeyondStorage.Data;
using BeyondStorage.Entities;
using BeyondStorage.Infrastructure;

namespace BeyondStorage.Storage;

/// <summary>
/// Holds and manages collections of storage sources and their associated ItemStacks.
/// Each source type exposes two funcs: one that returns all raw slots (no filtering),
/// and one that returns the packed lock state (null for sources without slot lock support).
/// Classification of consumable, pushable, and empty slots is the responsibility of
/// <see cref="StorageSourceItemDataStore"/>, not the funcs defined here.
/// </summary>
public class StorageDataManager
{
    internal readonly StorageSourceItemDataStore _dataStore;
    internal StorageSourceItemDataStore DataStore => _dataStore;

    // ── Collector ────────────────────────────────────────────────────────────
    public readonly Func<TileEntityCollector, TileEntityCollector, bool> EqualsCollectorFunc = (a, b) => ReferenceEquals(a, b);
    public readonly Func<TileEntityCollector, ItemStack[]> GetCollectorAllItemsFunc = col => col.Items;
    public readonly Func<TileEntityCollector, PackedBoolArray> GetCollectorLockedSlotsFunc = _ => null; // Collectors have no slot lock support
    public readonly Action<TileEntityCollector> MarkCollectorModifiedFunc = col => CollectorHandler.MarkCollectorStorageModified(col);
    public readonly Func<TileEntityCollector, string> GetCollectorNameFunc = col => CollectorHandler.GetCollectorName(col);
    public readonly Action<TileEntityCollector> BulkChangeFinaliserFunc = col => { }; // NOP

    // ── Drone ────────────────────────────────────────────────────────────────
    public readonly Func<EntityDrone, EntityDrone, bool> EqualsDroneEntityFunc = (a, b) => ReferenceEquals(a, b);
    public readonly Func<EntityDrone, ItemStack[]> GetDroneEntityAllItemsFunc = drone => EntityHandler.GetAllSlotItems(drone);
    public readonly Func<EntityDrone, PackedBoolArray> GetDroneEntityLockedSlotsFunc = (drone) => drone.bag?.LockedSlots;
    // Drone bag sync is now handled by EntityHandler.FinaliseDroneBulkChange via the
    // custom NetPackageBeyondStorageDroneBagUpdate broadcast, which carries the final
    // bag state to every peer at the end of the batch. The per-target MarkDroneModified
    // call from ItemTransferEngine.PushToTarget would otherwise send N redundant
    // NetPackageBag packets per push (one per successful push to a target) — all
    // overwritten by the broadcast anyway. Lambda is intentionally a NOP.
    public readonly Action<EntityDrone> MarkDroneEntityModifiedFunc = _ => { };
    public readonly Func<EntityDrone, string> GetDroneEntityNameFunc = drone => EntityHandler.GetEntityName(drone);
    public readonly Action<EntityDrone> BulkChangeFinaliserDroneEntityFunc = drone => EntityHandler.FinaliseDroneBulkChange(drone);

    // ── Dropped Loot ─────────────────────────────────────────────────────────
    public readonly Func<EntityLootContainer, EntityLootContainer, bool> EqualsLootContainerFunc = (a, b) => ReferenceEquals(a, b);
    public readonly Func<EntityLootContainer, ItemStack[]> GetLootContainerAllItemsFunc = container => EntityHandler.GetAllSlotItems(container);
    public readonly Func<EntityLootContainer, PackedBoolArray> GetLootContainerLockedSlotsFunc = container => null;  // Dropped Loot containers have no locked slots
    public Action<EntityLootContainer> MarkLootContainerModifiedFunc = container => EntityHandler.MarkDroppedLootModified(container);
    public readonly Func<EntityLootContainer, string> GetLootContainerNameFunc = container => EntityHandler.GetEntityName(container);
    public readonly Action<EntityLootContainer> BulkChangeFinaliserDroppedLootFunc = _ => { }; // NOP

    // ── Lootable ─────────────────────────────────────────────────────────────
    public readonly Func<TEFeatureStorage, TEFeatureStorage, bool> EqualsLootableFunc = (a, b) => ReferenceEquals(a, b);
    public readonly Func<TEFeatureStorage, ItemStack[]> GetLootableAllItemsFunc = lootable => LootableHandler.GetAllSlotItems(lootable);
    public readonly Func<TEFeatureStorage, PackedBoolArray> GetLootableLockedSlotsFunc = lootable => LootableHandler.GetLootableLockedSlots(lootable);
    public Action<TEFeatureStorage> MarkLootableModifiedFunc = lootable => LootableHandler.MarkLootableModified(lootable);
    public readonly Func<TEFeatureStorage, string> GetLootableNameFunc = lootable => LootableHandler.GetLootableName(lootable);
    public readonly Action<TEFeatureStorage> BulkChangeFinaliserLootableFunc = _ => { }; // NOP

    // ── Player ───────────────────────────────────────────────────────────────
    public readonly Func<EntityPlayerLocal, EntityPlayerLocal, bool> EqualsPlayerLootableFunc = (a, b) => ReferenceEquals(a, b);

    public readonly Func<EntityPlayerLocal, ItemStack[]> GetPlayerBackpackAllItemsFunc = player => EntityHandler.GetAllSlotItems(player);
    public readonly Func<EntityPlayerLocal, PackedBoolArray> GetPlayerBackpackLockedSlotsFunc = player => player.bag?.LockedSlots;

    public readonly Func<EntityPlayerLocal, ItemStack[]> GetPlayerToolbeltAllItemsFunc = player => EntityHandler.GetPlayerToolbeltAllSlotItems(player);
    public readonly Func<EntityPlayerLocal, PackedBoolArray> GetPlayerToolbeltLockedSlotsFunc = _ => null; // Toolbelt has no lock slots

    public Action<EntityPlayerLocal> MarkPlayerInventoryModifiedFunc = player => EntityHandler.MarkPlayerInventoryModified(player);
    public readonly Func<EntityPlayerLocal, string> GetPlayerNameFunc = player => EntityHandler.GetPlayerBackpackName();
    public readonly Action<EntityPlayerLocal> BulkChangeFinaliserPlayerFunc = _ => { }; // NOP

    // ── Vehicle ──────────────────────────────────────────────────────────────
    public readonly Func<EntityVehicle, EntityVehicle, bool> EqualsVehicleFunc = (a, b) => ReferenceEquals(a, b);
    public readonly Func<EntityVehicle, ItemStack[]> GetVehicleAllItemsFunc = vehicle => EntityHandler.GetAllSlotItems(vehicle);
    public readonly Func<EntityVehicle, PackedBoolArray> GetVehicleLockedSlotsFunc = vehicle => vehicle.bag?.LockedSlots;

    /* Vehicle bag sync is now handled by EntityHandler.FinaliseVehicleBulkChange via the
     * custom NetPackageBeyondStorageVehicleBagUpdate broadcast, which carries the final
     * bag state to every peer at the end of the batch. The per-target MarkVehicleModified
     * call from ItemTransferEngine.PushToTarget would otherwise send N redundant
     * NetPackageVehicleDataSync(flag8) packets per push (one per successful push to a
     * target) — all overwritten by the broadcast anyway. Kept as an Action<T> for type
     * uniformity with the other Mark*Func fields, but the lambda is intentionally a NOP.
     */
    public readonly Action<EntityVehicle> MarkVehicleModifiedFunc = _ => { };

    public readonly Func<EntityVehicle, string> GetVehicleNameFunc = vehicle => EntityHandler.GetEntityName(vehicle);
    public readonly Action<EntityVehicle> BulkChangeFinaliserVehicleFunc = vehicle => EntityHandler.FinaliseVehicleBulkChange(vehicle);

    // ── Workstation ──────────────────────────────────────────────────────────
    public readonly Func<TileEntityWorkstation, TileEntityWorkstation, bool> EqualsWorkstationFunc = (a, b) => ReferenceEquals(a, b);
    public readonly Func<TileEntityWorkstation, ItemStack[]> GetWorkstationAllItemsFunc = workstation => WorkstationHandler.GetAllSlotItems(workstation);
    public readonly Func<TileEntityWorkstation, PackedBoolArray> GetWorkstationLockedSlotsFunc = _ => null; // Workstations have no slot lock support
    public Action<TileEntityWorkstation> MarkWorkstationModifiedFunc = workstation => WorkstationHandler.MarkWorkstationStorageModified(workstation);
    public readonly Func<TileEntityWorkstation, string> GetWorkstationNameFunc = workstation => WorkstationHandler.GetWorkstationName(workstation);
    public readonly Action<TileEntityWorkstation> BulkChangeFinaliserWorkstationFunc = _ => { }; // NOP

    internal StorageDataManager(StorageSourceItemDataStore dataStore)
    {
        if (dataStore == null)
        {
            var error = $"{nameof(StorageDataManager)}: {nameof(dataStore)} cannot be null.";
            ModLogger.DebugLog(error);
            throw new ArgumentException(error, nameof(dataStore));
        }

        _dataStore = dataStore;
    }

    public void Clear()
    {
        DataStore.Clear();
    }

    public string GetSourceSummary()
    {
        return DataStore.GetDiagnosticInfo();
    }

    internal int CountCachedItems(UniqueItemTypes filter)
    {
        return DataStore.GetFilteredItemCount(filter);
    }

    internal int CountCachedItems(int itemType)
    {
        return DataStore.GetFilteredItemCount(itemType);
    }

    internal List<ItemStack> GetCoalescedCraftingStacks()
    {
        return DataStore.GetCoalescedCraftingStacks();
    }

    internal IReadOnlyList<StorageTargetAdapter> GetClosestStorageSources(AllowedAdapterTypeList allowedAdapterTypes, ItemScope filter)
    {
        var storages = DataStore.GetClosestStorageSources(allowedAdapterTypes, filter);
        return storages;
    }
}