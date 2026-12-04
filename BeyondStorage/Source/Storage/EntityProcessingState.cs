using BeyondStorage.Configuration;
using BeyondStorage.Game;
using BeyondStorage.Infrastructure;

namespace BeyondStorage.Storage;

/// <summary>
/// Helper class to encapsulate entity processing state and reduce parameter passing.
/// Tracks statistics for both vehicles and drones processed from the entity list.
/// </summary>
internal class EntityProcessingState
{
    public readonly StorageContext Context;
    public readonly ConfigSnapshot Config;
    public readonly WorldPlayerContext World;
    public readonly int PlayerId;

    /// <summary>
    /// Whether the game currently runs without any other player connected.
    /// </summary>
    /// <remarks>
    /// Resolved once per discovery pass instead of per vehicle: the answer is derived from the
    /// connected client count, so evaluating it per vehicle would let a client connecting or
    /// disconnecting mid-pass split the pass across two different rules.
    /// </remarks>
    public readonly bool IsSinglePlayer;

    // Discovery configuration, resolved once per pass
    public readonly bool IncludeAlliedStorage;
    public readonly bool IncludeVehicles;
    public readonly bool IncludeDrones;
    public readonly float Range;
    public readonly float RangeSqr;

    // Overall entity processing stats
    public int EntitiesProcessed = 0;
    public int NullEntities = 0;

    // Vehicle-specific stats
    public int VehiclesProcessed = 0;
    public int ValidVehiclesFound = 0;

    // Drone-specific stats
    public int DronesProcessed = 0;
    public int ValidDronesFound = 0;

    public EntityProcessingState(StorageContext context)
    {
        Context = context;
        Config = context.Config;
        World = context.WorldPlayerContext;
        PlayerId = World.PlayerEntityId;
        IsSinglePlayer = WorldTools.IsSinglePlayer();

        IncludeAlliedStorage = Config.IncludeAlliedStorage;
        IncludeVehicles = Config.IncludeVehicles;
        IncludeDrones = Config.IncludeDrones;
        Range = Config.Range;
        RangeSqr = Range > 0f ? Range * Range : 0f;
    }
}