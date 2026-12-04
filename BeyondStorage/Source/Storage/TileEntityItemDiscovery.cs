using BeyondStorage.Data;
using BeyondStorage.Entities;
using BeyondStorage.Infrastructure;
using BeyondStorage.Multiplayer;

namespace BeyondStorage.Storage;

/// <summary>
/// Handles finding and processing items from tile entity storage sources.
/// </summary>
internal static class TileEntityItemDiscovery
{
    public static void FindItems(StorageContext context)
    {
#if DEBUG
        //const string d_MethodName = nameof(FindItems);
#endif
        var processingState = new TileEntityProcessingState(context);
        var chunks = context.WorldPlayerContext.ChunkCacheCopy;
        var world = processingState.World;

        for (int i = 0; i < chunks.Count; i++)
        {
            var chunk = chunks[i];
            if (chunk == null)
            {
                processingState.NullChunks++;
                continue;
            }

            if (processingState.Range > 0f && !world.IsChunkWithinRangeXZ(chunk, processingState.Range, processingState.RangeSqr))
            {
                continue;
            }

            ProcessChunk(chunk, processingState);
        }

#if DEBUG
        //LogProcessingResults(d_MethodName, processingState);
#endif
    }

    private static void ProcessChunk(Chunk chunk, TileEntityProcessingState state)
    {
        state.ChunksProcessed++;

        var tileEntityList = chunk.tileEntities?.list;
        if (tileEntityList == null || tileEntityList.Count == 0)
        {
            return;
        }

        for (int i = 0; i < tileEntityList.Count; i++)
        {
            ProcessTileEntity(tileEntityList[i], state);
        }
    }

    private static void ProcessTileEntity(TileEntity tileEntity, TileEntityProcessingState state)
    {
        state.TileEntitiesProcessed++;

        if (!ShouldProcessTileEntity(tileEntity, state, out float distanceSqr))
        {
            return;
        }

        float distance = distanceSqr > 0f ? UnityEngine.Mathf.Sqrt(distanceSqr) : 0f;
        ProcessValidTileEntity(tileEntity, state, distance);
    }

    private static bool ShouldProcessTileEntity(TileEntity tileEntity, TileEntityProcessingState state, out float distanceSqr)
    {
        distanceSqr = 0f;

        if (tileEntity.IsRemoving)
        {
            return false;
        }

        // Land claim (keystone) blocks have a TEFeatureStorage internally, but there's no base-game
        // UI to access it — excluded from discovery entirely so Smart Push/Pull and consume
        // operations never target it, regardless of which other feature interfaces it also exposes.
        if (tileEntity.TryGetSelfOrFeature(out TEFeatureLandClaim keystone) && keystone != null)
        {
            return false;
        }

        var tileEntityWorldPos = tileEntity.ToWorldPos();

        // Early squared-distance range check to avoid sqrt and unnecessary processing
        if (!state.World.IsWithinRangeSqr(tileEntityWorldPos, state.Range, state.RangeSqr, out distanceSqr))
        {
            return false;
        }

        if (IsLockedOrOwnedByAnotherPlayer(tileEntity, state, tileEntityWorldPos))
        {
            return false;
        }

        // Check accessibility
        if (tileEntity.TryGetSelfOrFeature(out ILockable tileLockable))
        {
            return state.World.CanAccessLockable(tileLockable);
        }

        return true;
    }

    /// <summary>
    /// Returns true if the tile entity is excluded because another player holds a lock on it, or
    /// because it belongs to another player while the include allied storage option is off.
    /// </summary>
    /// <param name="tileEntity">The tile entity being evaluated.</param>
    /// <param name="state">The processing state for the current discovery pass.</param>
    /// <param name="worldPos">The world position of the tile entity, used for the lock lookup.</param>
    private static bool IsLockedOrOwnedByAnotherPlayer(TileEntity tileEntity, TileEntityProcessingState state, Vector3i worldPos)
    {
        // Check locks early
        if (state.HasLockedEntities)
        {
            if (TileEntityLocks.LockedTileEntities.TryGetValue(worldPos, out int entityId) && entityId != state.PlayerId)
            {
                return true;
            }
        }

        if (!state.IncludeAlliedStorage &&
            WorldTools.IsTileEntityOwnedByOtherPlayer(tileEntity, state.World.InternalLocalUserIdentifier))
        {
            return true;
        }

        return false;
    }

    private static void ProcessValidTileEntity(TileEntity tileEntity, TileEntityProcessingState state, float distance)
    {
        if (tileEntity is TileEntityCollector collector)
        {
            ProcessCollectorEntity(collector, state, distance);
            return;
        }

        if (tileEntity is TileEntityWorkstation workstation)
        {
            ProcessWorkstationEntity(workstation, distance, state);
            return;
        }

        if (tileEntity.TryGetSelfOrFeature(out TEFeatureStorage lootable))
        {
            ProcessLootableEntity(lootable, tileEntity, distance, state);
        }
    }

    #region Collector Processing

    private static void ProcessCollectorEntity(TileEntityCollector collector, TileEntityProcessingState state, float distance)
    {
        state.CollectorsProcessed++;

        if (!ShouldProcessCollector(collector))
        {
            return;
        }

        if (BlockInventoryNetworkStates.IsDisabledForInventoryNetwork(collector.ToWorldPos()))
        {
            return;
        }

        ProcessCollectorItems(collector, state, distance);
    }

    private static bool ShouldProcessCollector(TileEntityCollector collector)
    {
        if (collector.bUserAccessing)
        {
            return false;
        }

        return true;
    }

    private static void ProcessCollectorItems(TileEntityCollector collector, TileEntityProcessingState state, float distance)
    {
#if DEBUG
        //const string d_MethodName = nameof(ProcessCollectorItems);
#endif
        var context = state.Context;
        var sourceAdapter = StorageSourceAdapterFactory.CreateCollectorStorageSourceAdapter(context, collector);

        context.Sources.DataStore.RegisterSource(sourceAdapter, distance, out int consumableStacksRegistered);
        state.ValidCollectorsFound++;

#if DEBUG
        if (consumableStacksRegistered > 0)
        {
            //ModLogger.DebugLog($"{d_MethodName}: {consumableStacksRegistered} item stacks pulled from {collector}");
        }
#endif
    }

    #endregion

    #region Workstation Processing

    private static void ProcessWorkstationEntity(TileEntityWorkstation workstation, float distance, TileEntityProcessingState state)
    {
        state.WorkstationsProcessed++;

        if (!ShouldProcessWorkstation(workstation))
        {
            return;
        }

        if (BlockInventoryNetworkStates.IsDisabledForInventoryNetwork(workstation.ToWorldPos()))
        {
            return;
        }

        ProcessWorkstationItems(workstation, distance, state);
    }

    private static bool ShouldProcessWorkstation(TileEntityWorkstation workstation)
    {
        // This code block is uncommented, which means that working workstations found in the wild will also be included in the storage network.
        //if (!workstation.IsPlayerPlaced)
        //{
        //    return false;
        //}

        return workstation != null;
    }

    private static void ProcessWorkstationItems(TileEntityWorkstation workstation, float distance, TileEntityProcessingState state)
    {
#if DEBUG
        //const string d_MethodName = nameof(ProcessWorkstationItems);
#endif
        var context = state.Context;
        var sourceAdapter = StorageSourceAdapterFactory.CreateWorkstationStorageSourceAdapter(context, workstation);

        context.Sources.DataStore.RegisterSource(sourceAdapter, distance, out int consumableStacksRegistered);
        state.ValidWorkstationsFound++;

#if DEBUG
        if (consumableStacksRegistered > 0)
        {
            //ModLogger.DebugLog($"{d_MethodName}: {consumableStacksRegistered} item stacks pulled from {workstation}");
        }
#endif
    }

    #endregion

    #region Lootable Processing

    private static void ProcessLootableEntity(TEFeatureStorage lootable, TileEntity tileEntity, float distance, TileEntityProcessingState state)
    {
        state.LootablesProcessed++;

        if (!ShouldProcessLootable(lootable))
        {
            return;
        }

        if (BlockInventoryNetworkStates.IsDisabledForInventoryNetwork(tileEntity.ToWorldPos()))
        {
            return;
        }

        ProcessLootableItems(lootable, tileEntity, distance, state);
    }

    private static bool ShouldProcessLootable(TEFeatureStorage lootable)
    {
        return lootable.ItemGrid.PlayerOwned;
    }

    private static void ProcessLootableItems(TEFeatureStorage lootable, TileEntity tileEntity, float distance, TileEntityProcessingState state)
    {
#if DEBUG
        //const string d_MethodName = nameof(ProcessLootableItems);
#endif
        var context = state.Context;
        var sourceAdapter = StorageSourceAdapterFactory.CreateLootableStorageSourceAdapter(context, lootable);

        context.Sources.DataStore.RegisterSource(sourceAdapter, distance, out int consumableStacksRegistered);

        state.ValidLootablesFound++;
        state.ValidContainersFound++;

#if DEBUG
        if (consumableStacksRegistered > 0)
        {
            //ModLogger.DebugLog($"{d_MethodName}: {consumableStacksRegistered} item stacks pulled from {tileEntity}");
        }
#endif
    }

    #endregion

    #region Logging and Diagnostics

    private static void LogProcessingResults(string methodName, TileEntityProcessingState state)
    {
        ModLogger.DebugLog($"{methodName}: Processed {state.ChunksProcessed} chunks ({state.NullChunks} null), " +
                          $"{state.TileEntitiesProcessed} tile entities - " +
                          $"Collectors: {state.ValidCollectorsFound}/{state.CollectorsProcessed}, " +
                          $"Workstations: {state.ValidWorkstationsFound}/{state.WorkstationsProcessed}, " +
                          $"Lootables: {state.ValidLootablesFound}/{state.LootablesProcessed}");
    }

    #endregion
}