using BeyondStorage.Data;
using BeyondStorage.Infrastructure;

namespace BeyondStorage.Storage;

/// <summary>
/// Handles finding and processing items from entity storage sources (vehicles and drones).
/// This service iterates through World.Entities.list to find storage-capable entities,
/// replacing the manager-based approach used by VehicleItemDiscovery and DroneItemDiscovery.
/// </summary>
internal static class EntityItemDiscovery
{
    public static void FindItems(StorageContext context)
    {
        const string d_MethodName = nameof(FindItems);

        if (!ValidateWorldEntityList(d_MethodName))
        {
            return;
        }

        var processingState = new EntityProcessingState(context);
        var entities = GameManager.Instance.World.Entities.list;

        if (!processingState.IncludeVehicles && !processingState.IncludeDrones)
        {
            return;
        }

        for (int i = 0; i < entities.Count; i++)
        {
            ProcessEntity(entities[i], processingState);
        }

#if DEBUG
        //LogProcessingResults(d_MethodName, processingState);
#endif
    }

    private static bool ValidateWorldEntityList(string methodName)
    {
        var world = GameManager.Instance?.World;
        if (world == null)
        {
            var diagnosticState = WorldTools.GetWorldDiagnosticState();
            ModLogger.DebugLog($"{methodName}: GameManager.Instance.World is null, aborting. {diagnosticState}");
            return false;
        }

        var entities = world.Entities;
        if (entities == null)
        {
            var diagnosticState = WorldTools.GetWorldDiagnosticState();
            ModLogger.DebugLog($"{methodName}: World.Entities is null, aborting. {diagnosticState}");
            return false;
        }

        var entityList = entities.list;
        if (entityList == null)
        {
            var diagnosticState = WorldTools.GetWorldDiagnosticState();
            ModLogger.DebugLog($"{methodName}: World.Entities.list is null, aborting. {diagnosticState}");
            return false;
        }

        return true;
    }

    private static void ProcessEntity(Entity entity, EntityProcessingState state)
    {
        //const string d_MethodName = nameof(ProcessEntity);

        if (entity == null)
        {
            state.NullEntities++;
            return;
        }

        state.EntitiesProcessed++;

        if (state.IncludeVehicles && entity is EntityVehicle vehicle)
        {
            if (state.World.IsWithinRangeSqr(vehicle.position, state.Range, state.RangeSqr, out float distanceSqr))
            {
                ProcessVehicleEntity(vehicle, UnityEngine.Mathf.Sqrt(distanceSqr), state);
            }
            return;
        }

        if (state.IncludeDrones && entity is EntityDrone drone)
        {
            if (state.World.IsWithinRangeSqr(drone.position, state.Range, state.RangeSqr, out float distanceSqr))
            {
                ProcessDroneEntity(drone, UnityEngine.Mathf.Sqrt(distanceSqr), state);
            }
        }
    }

    #region Vehicle Processing

    private static void ProcessVehicleEntity(EntityVehicle vehicle, float distance, EntityProcessingState state)
    {
        state.VehiclesProcessed++;

        if (!ShouldProcessVehicle(vehicle, state))
        {
            return;
        }

        ProcessVehicleItems(vehicle, distance, state);
    }

    /// <summary>
    /// Decides whether a vehicle becomes part of the local player's storage network.
    /// </summary>
    /// <remarks>
    /// The vehicle rules mirror the crate rules used by <see cref="TileEntityItemDiscovery"/>:
    /// with allied storage excluded only vehicles the local player owns are part of the network,
    /// and with it included a vehicle joins the network when the local player can open it -
    /// unlocked or PIN shared, the same access rule the crate path applies.
    /// The single player check comes first because <see cref="WorldTools.IsSinglePlayer"/> means
    /// "this is the server and no remote client is connected": it is the only point at which it is
    /// known that there are no allies to share with, so the allied storage option does not apply
    /// there and the normal access rule is used instead. The value is resolved once per pass and
    /// cached on the processing state, so it cannot change between two vehicles of the same pass.
    /// Whether Smart Push may write into an allied vehicle is decided separately, by the
    /// allowPushToAlliedVehicles option, when the push targets are resolved.
    /// </remarks>
    private static bool ShouldProcessVehicle(EntityVehicle vehicle, EntityProcessingState state)
    {
        // Check if vehicle has storage
        if (vehicle.bag == null || !vehicle.hasStorage())
        {
            return false;
        }

        // No other players are connected: there are no allies to share storage with, so the
        // normal access rules apply and the allied storage option has no meaning here.
        if (state.IsSinglePlayer)
        {
            return vehicle.IsUserAllowed(state.World.InternalLocalUserIdentifier);
        }

        // Allied storage excluded: only vehicles owned by the local player are part of the
        // network, even when they are unlocked or PIN shared.
        if (!state.IncludeAlliedStorage)
        {
            return vehicle.LocalPlayerIsOwner();
        }

        // Allied storage included: same access rule the crate path uses - unlocked or PIN shared.
        return state.World.CanAccessLockable(vehicle);
    }

    private static int ProcessVehicleItems(EntityVehicle vehicle, float distance, EntityProcessingState state)
    {
#if DEBUG
        //const string d_MethodName = nameof(ProcessVehicleItems);
#endif
        var context = state.Context;
        var sourceAdapter = StorageSourceAdapterFactory.CreateVehicleStorageSourceAdapter(context, vehicle);

        context.Sources.DataStore.RegisterSource(sourceAdapter, distance, out int consumableStacksRegistered);
        state.ValidVehiclesFound++;
#if DEBUG
        if (consumableStacksRegistered > 0)
        {
            //ModLogger.DebugLog($"{d_MethodName}: {consumableStacksRegistered} item stacks pulled from {vehicle}");
        }
#endif
        return consumableStacksRegistered;
    }

    #endregion

    #region Drone Processing

    private static void ProcessDroneEntity(EntityDrone drone, float distance, EntityProcessingState state)
    {
        state.DronesProcessed++;

        if (!ShouldProcessDrone(drone, state))
        {
            return;
        }

        ProcessDroneItems(drone, distance, state);
    }

    private static bool ShouldProcessDrone(EntityDrone drone, EntityProcessingState state)
    {
#if DEBUG
        const string d_MethodName = nameof(ShouldProcessDrone);
#endif
        // Check ownership
        if (!drone.LocalPlayerIsOwner())
        {
            return false;
        }

        // Check if drone has items
        if (drone.bag == null)
        {
            return false;
        }

        // HAS to be done right after sanity checks, otherwise we might try to access a network synced drone
        if (drone.isOwnerSyncPending)
        {
#if DEBUG
            ModLogger.DebugLog($"{d_MethodName}: Drone {drone} is currently pending sync, skipping.");
#endif
            return false;
        }

        if (drone.isShutdownPending || drone.isShutdown)
        {
            return false;
        }

        if (!drone.IsUserAllowed(state.World.InternalLocalUserIdentifier))
        {
#if DEBUG
            ModLogger.DebugLog($"{d_MethodName}: Drone {drone} is not accessible by the local user, skipping.");
#endif
            return false;
        }

        return true;
    }

    private static int ProcessDroneItems(EntityDrone drone, float distance, EntityProcessingState state)
    {
#if DEBUG
        //const string d_MethodName = nameof(ProcessDroneItems);
#endif
        var context = state.Context;
        var sourceAdapter = StorageSourceAdapterFactory.CreateDroneStorageSourceAdapter(context, drone);

        context.Sources.DataStore.RegisterSource(sourceAdapter, distance, out int consumableStacksRegistered);
        state.ValidDronesFound++;

#if DEBUG
        if (consumableStacksRegistered > 0)
        {
            //ModLogger.DebugLog($"{d_MethodName}: {consumableStacksRegistered} item stacks pulled from {drone}");
        }
#endif
        return consumableStacksRegistered;
    }

    #endregion

    #region Logging and Diagnostics

    private static void LogProcessingResults(string methodName, EntityProcessingState state)
    {
        ModLogger.DebugLog($"{methodName}: Processed {state.EntitiesProcessed} entities " +
                          $"({state.NullEntities} null), " +
                          $"Vehicles: {state.ValidVehiclesFound}/{state.VehiclesProcessed}, " +
                          $"Drones: {state.ValidDronesFound}/{state.DronesProcessed}");
    }

    #endregion
}