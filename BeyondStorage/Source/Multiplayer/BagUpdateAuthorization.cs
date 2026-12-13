using System;
using System.Collections.Generic;
using BeyondStorage.Configuration;
using Platform;

namespace BeyondStorage.Multiplayer;

/// <summary>
/// Server-side authorisation for the vehicle and drone bag update packages.
/// </summary>
/// <remarks>
/// The native vehicle/drone sync packages only validate the claimed sender id against the sending
/// client, and the mod's own packages used to apply any client's snapshot to any entity. Because
/// the mod's packages are also rebroadcast to every other client, an unvalidated update would
/// overwrite the authoritative bag for everyone, so the sender is checked against the storage's own
/// access rules before the snapshot is applied.
///
/// The accepted senders mirror what the game and the mod already allow on the client: unowned
/// storage, the owner, PIN-shared users, unlocked storage, and - for vehicles only, and only when
/// the server config enables it - an ally of the owner. Anything else is rejected.
/// </remarks>
internal static class BagUpdateAuthorization
{
    /// <summary>
    /// Returns true when <paramref name="sender"/> may replace the bag of <paramref name="entity"/>.
    /// </summary>
    /// <remarks>
    /// Always true on a client: whatever arrives there has already been authorised by the server.
    /// On the server a null sender, or a sender that fails every access rule, is rejected and
    /// <paramref name="denialReason"/> explains why for the log.
    /// </remarks>
    internal static bool IsSenderAllowedToModifyBag(ClientInfo sender, Entity entity, out string denialReason)
    {
        denialReason = null;

        var connectionManager = SingletonMonoBehaviour<ConnectionManager>.Instance;
        if (connectionManager == null || !connectionManager.IsServer)
        {
            return true;
        }

        if (sender == null)
        {
            denialReason = "package carries no sender";
            return false;
        }

        if (!(entity is ILockable lockable))
        {
            // Nothing to authorise against.
            return true;
        }

        if (HasStorageAccess(lockable, entity, sender))
        {
            return true;
        }

        denialReason = "sender is neither the owner, an allowed user, nor an ally of the owner";
        return false;
    }

    /// <summary>
    /// Applies the access rules of a vehicle or drone, granting access as soon as one of them holds.
    /// </summary>
    private static bool HasStorageAccess(ILockable lockable, Entity entity, ClientInfo sender)
    {
        // Covers the owner, and an unowned vehicle, for which IsOwner returns true for everyone.
        if (MatchesSender(lockable.IsOwner, sender))
        {
            return true;
        }

        if (IsSenderInAllowedUsers(entity, sender))
        {
            return true;
        }

        if (!lockable.IsLocked())
        {
            // Unlocked storage is accessible to everyone, the same rule the game's own UI applies.
            return true;
        }

        // Allied vehicles are only writable when the server config allows pushing into them. Drones
        // are never part of the allied network, so they stay owner/allowed-user/unlocked only.
        return entity is EntityVehicle
            && ServerAllowsAlliedVehiclePush()
            && IsSenderAllyOfOwner(sender, lockable.GetOwner());
    }

    /// <summary>
    /// Applies <paramref name="predicate"/> to both user identifiers the client is known by.
    /// </summary>
    private static bool MatchesSender(Func<PlatformUserIdentifierAbs, bool> predicate, ClientInfo sender)
    {
        if (sender.PlatformId != null && predicate(sender.PlatformId))
        {
            return true;
        }

        return sender.CrossplatformId != null && predicate(sender.CrossplatformId);
    }

    private static bool IsSenderInAllowedUsers(Entity entity, ClientInfo sender)
    {
        var allowedUsers = GetAllowedUsers(entity);
        if (allowedUsers == null || allowedUsers.Count == 0)
        {
            return false;
        }

        return MatchesSender(allowedUsers.Contains, sender);
    }

    /// <summary>
    /// Returns the PIN-shared users of a vehicle or drone, or null when the entity has none.
    /// </summary>
    /// <remarks>
    /// The lists are read directly instead of going through <c>ILockable.IsUserAllowed</c>, because
    /// the vehicle implementation short-circuits on <c>LocalPlayerIsOwner</c>: on a listen server
    /// that is the host, so every client would pass for a host-owned vehicle.
    /// </remarks>
    private static IList<PlatformUserIdentifierAbs> GetAllowedUsers(Entity entity)
    {
        return entity switch
        {
            EntityVehicle vehicle => vehicle.GetVehicle()?.AllowedUsers,
            EntityDrone drone => drone.allowedUsers,
            _ => null
        };
    }

    private static bool IsSenderAllyOfOwner(ClientInfo sender, PlatformUserIdentifierAbs owner)
    {
        if (owner == null)
        {
            return false;
        }

        // The server applies ally requests itself (AllyStore.ProcessAllyRequest), so its ally store
        // holds the same relationships the clients see.
        var allies = GameManager.Instance?.persistentPlayers?.Allies;
        if (allies == null)
        {
            return false;
        }

        return MatchesSender(id => allies.IsAlly(id, owner) || allies.IsAlly(owner, id), sender);
    }

    private static bool ServerAllowsAlliedVehiclePush()
    {
        // On the server ServerUtils.HasServerConfig is false, so the server's own modconfig.json
        // (ModConfig.ClientConfig) is the effective value, and the one it broadcasts to the clients.
        return ModConfig.ClientConfig?.allowPushToAlliedVehicles ?? false;
    }
}
