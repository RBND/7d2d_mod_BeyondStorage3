using Platform;

namespace BeyondStorage.Infrastructure;

public static class WorldTools
{
    public static bool IsServer()
    {
        return SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer;
    }

    public static bool IsClient()
    {
        return SingletonMonoBehaviour<ConnectionManager>.Instance.IsClient;
    }

    public static bool IsSinglePlayer()
    {
        return SingletonMonoBehaviour<ConnectionManager>.Instance.IsSinglePlayer;
    }

    public static bool IsWorldExists()
    {
        return GameManager.Instance?.World != null;
    }

    public static bool IsWorldHasPrimaryPlayer()
    {
        return GameManager.Instance?.World?.GetPrimaryPlayer() != null;
    }

    /// <summary>
    /// Gets comprehensive diagnostic information about the current world and connection state.
    /// This includes connection type, world existence, game state, and drone manager status.
    /// </summary>
    /// <returns>Formatted string containing all diagnostic information</returns>
    public static string GetWorldDiagnosticState()
    {
        var connectionState = GetConnectionStateInfo();
        var worldState = GetWorldStateInfo();
        var droneState = GetDroneManagerStateInfo();

        return $"Connection: [{connectionState}], World: [{worldState}], Drones: [{droneState}]";
    }

    /// <summary>
    /// Gets connection state information for diagnostic logging.
    /// </summary>
    /// <returns>String containing connection state details</returns>
    private static string GetConnectionStateInfo()
    {
        var isServer = IsServer();
        var isClient = IsClient();
        var isSinglePlayer = IsSinglePlayer();

        return $"IsServer: {isServer}, IsClient: {isClient}, IsSinglePlayer: {isSinglePlayer}";
    }

    /// <summary>
    /// Gets world state information for diagnostic logging.
    /// </summary>
    /// <returns>String containing world state details</returns>
    private static string GetWorldStateInfo()
    {
        var worldExists = IsWorldExists();
        var gameManager = GameManager.Instance;
        var world = gameManager?.World;
        var gameStarted = gameManager?.gameStateManager?.IsGameStarted() ?? false;

        return $"WorldExists: {worldExists}, GameManagerExists: {gameManager != null}, WorldInstance: {world != null}, GameStarted: {gameStarted}";
    }

    /// <summary>
    /// Gets drone manager state information for diagnostic logging.
    /// </summary>
    /// <returns>String containing drone manager state details</returns>
    private static string GetDroneManagerStateInfo()
    {
        var droneManagerExists = DroneManager.Instance != null;
        var serverDroneCount = DroneManager.GetServerDroneCount();
        var dronesActiveExists = droneManagerExists && DroneManager.Instance.dronesActive != null;

        return $"ManagerExists: {droneManagerExists}, ServerDroneCount: {serverDroneCount}, ActiveListExists: {dronesActiveExists}";
    }

    public static Block GetBlockFromEntity(ITileEntity tileEntity)
    {
        if (tileEntity == null)
        {
            return null;
        }

        World world = GameManager.Instance?.World;
        if (world == null)
        {
            return null;
        }

        var blockValue = world.GetBlock(tileEntity.ToWorldPos());
        return blockValue.Block;
    }

    /// <summary>
    /// Returns true if <paramref name="tileEntity"/> is a player-placed storage container whose recorded
    /// owner differs from <paramref name="localUser"/>. Unowned, legacy, workstation, and collector
    /// tile entities return false.
    /// </summary>
    public static bool IsTileEntityOwnedByOtherPlayer(TileEntity tileEntity, PlatformUserIdentifierAbs localUser = null)
    {
        if (tileEntity == null)
        {
            return false;
        }

        // Scope this check to storage containers (crates, safes, etc.). The TEFeatureStorage filter
        // is what excludes everything else, not the owner comparison below: doors, land claims,
        // workstations and dew collectors are separate tile entity features and never reach it.
        // Workstations and dew collectors also carry no owner of their own - TileEntityWorkstation
        // and TileEntityCollector derive from TileEntity, and only TileEntityComposite records an
        // Owner for player-placed blocks.
        if (!tileEntity.TryGetSelfOrFeature(out TEFeatureStorage storage) || storage == null)
        {
            return false;
        }

        PlatformUserIdentifierAbs owner = ResolveTileEntityOwner(tileEntity);
        if (owner == null)
        {
            // Preserve access for legacy or third-party containers that do not record an owner.
            return false;
        }

        localUser ??= PlatformManager.InternalLocalUserIdentifier;
        return localUser == null || !owner.Equals(localUser);
    }

    /// <summary>
    /// Returns true if the loot window's target tile entity or feature is owned by a different player.
    /// </summary>
    public static bool IsLootableOwnedByOtherPlayer(object lootable, PlatformUserIdentifierAbs localUser = null)
    {
        if (lootable == null)
        {
            return false;
        }

        TileEntity tileEntity = lootable as TileEntity ?? (lootable as TEFeatureAbs)?.Parent;
        if (tileEntity != null)
        {
            return IsTileEntityOwnedByOtherPlayer(tileEntity, localUser);
        }

        if (lootable is ILockable lockable)
        {
            PlatformUserIdentifierAbs owner = lockable.GetOwner();
            if (owner != null)
            {
                localUser ??= PlatformManager.InternalLocalUserIdentifier;
                return localUser == null || !owner.Equals(localUser);
            }
        }

        return false;
    }

    /// <summary>
    /// Returns true if <paramref name="entity"/> is a vehicle or drone not owned by the local player.
    /// </summary>
    public static bool IsEntityOwnedByOtherPlayer(Entity entity)
    {
        return entity switch
        {
            EntityVehicle vehicle => !vehicle.LocalPlayerIsOwner(),
            EntityDrone drone => !drone.LocalPlayerIsOwner(),
            _ => false,
        };
    }

    private static PlatformUserIdentifierAbs ResolveTileEntityOwner(TileEntity tileEntity)
    {
        if (tileEntity.TryGetSelfOrFeature(out ILockable lockable) && lockable != null)
        {
            PlatformUserIdentifierAbs lockOwner = lockable.GetOwner();
            if (lockOwner != null)
            {
                return lockOwner;
            }
        }

        if (tileEntity is TileEntityComposite composite)
        {
            return composite.Owner;
        }

        return null;
    }
}
