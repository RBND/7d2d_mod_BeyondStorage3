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

        // Cache configuration values
        var allowPushToAlliedVehicles = processingState.Config.AllowPushToAlliedVehicles;
        var includeVehicles = processingState.Config.IncludeVehicles;
        var includeDrones = processingState.Config.IncludeDrones;
        var configRange = processingState.Config.Range;

        if (!includeVehicles && !includeDrones)
        {
            return;
        }

        var configRangeSqr = configRange > 0f ? configRange * configRange : 0f;

        for (int i = 0; i < entities.Count; i++)
        {
            ProcessEntity(entities[i], processingState, allowPushToAlliedVehicles, includeVehicles, includeDrones, configRange, configRangeSqr);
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

    private static void ProcessEntity(Entity entity, EntityProcessingState state, bool allowPushToAlliedVehicles, bool includeVehicles, bool includeDrones, float configRange, float configRangeSqr)
    {
        //const string d_MethodName = nameof(ProcessEntity);

        if (entity == null)
        {
            state.NullEntities++;
            return;
        }

        state.EntitiesProcessed++;

        if (includeVehicles && entity is EntityVehicle vehicle)
        {
            if (state.World.IsWithinRangeSqr(vehicle.position, configRange, configRangeSqr, out float distanceSqr))
            {
                ProcessVehicleEntity(vehicle, UnityEngine.Mathf.Sqrt(distanceSqr), state, allowPushToAlliedVehicles);
            }
            return;
        }

        if (includeDrones && entity is EntityDrone drone)
        {
            if (state.World.IsWithinRangeSqr(drone.position, configRange, configRangeSqr, out float distanceSqr))
            {
                ProcessDroneEntity(drone, UnityEngine.Mathf.Sqrt(distanceSqr), state);
            }
        }
    }

    #region Vehicle Processing

    private static void ProcessVehicleEntity(EntityVehicle vehicle, float distance, EntityProcessingState state, bool allowPushToAlliedVehicles)
    {
        state.VehiclesProcessed++;

        if (!ShouldProcessVehicle(vehicle, state, allowPushToAlliedVehicles))
        {
            return;
        }

        ProcessVehicleItems(vehicle, distance, state);
    }

    private static bool ShouldProcessVehicle(EntityVehicle vehicle, EntityProcessingState state, bool allowPushToAlliedVehicles)
    {
        // Check if vehicle has storage
        if (vehicle.bag == null || !vehicle.hasStorage())
        {
            return false;
        }

        if (!state.Config.IncludeAlliedStorage)
        {
            return vehicle.LocalPlayerIsOwner();
        }

        var isLocalPlayerAllowed = vehicle.IsUserAllowed(state.World.InternalLocalUserIdentifier);

        if (WorldTools.IsSinglePlayer() || !allowPushToAlliedVehicles)
        {
            return isLocalPlayerAllowed;
        }

        // allowPushToAlliedVehicles == true; multi-player-game == true;
        var isAlliedVehicle = state.World.IsAlliedOwner(vehicle.GetOwner());

        return isLocalPlayerAllowed || isAlliedVehicle;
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