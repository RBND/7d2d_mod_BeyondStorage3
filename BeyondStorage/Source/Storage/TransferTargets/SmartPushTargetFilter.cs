using System.Collections.Generic;
using BeyondStorage.Data;

namespace BeyondStorage.Storage.TransferTargets;

/// <summary>
/// Filters the storage sources Smart Push is allowed to write into.
/// </summary>
internal static class SmartPushTargetFilter
{
    /// <summary>
    /// Removes vehicles owned by an ally from the push targets when the
    /// allowPushToAlliedVehicles option is off.
    /// </summary>
    /// <remarks>
    /// Whether allied vehicles are part of the network at all is decided by the
    /// includeAlliedStorage option during discovery; this option only decides whether Smart Push
    /// may write into them. Crates and safes are not affected - the option is about vehicles.
    /// </remarks>
    /// <param name="context">The storage context holding the current configuration.</param>
    /// <param name="adapters">The resolved push targets.</param>
    /// <returns>The push targets, without allied vehicles when the option is off.</returns>
    internal static IReadOnlyList<StorageTargetAdapter> ExcludeAlliedVehicles(StorageContext context, IReadOnlyList<StorageTargetAdapter> adapters)
    {
        if (adapters == null || adapters.Count == 0 || context.Config.AllowPushToAlliedVehicles)
        {
            return adapters;
        }

        var world = context.WorldPlayerContext;
        List<StorageTargetAdapter> filtered = new(adapters.Count);
        bool removedAny = false;

        for (int i = 0; i < adapters.Count; i++)
        {
            var adapter = adapters[i];

            // A null owner means the vehicle is unowned, and an unowned vehicle is not an
            // allied one - IsAlliedOwner resolves that to false.
            var owner = adapter.GetVehicle()?.GetOwner();

            if (world.IsAlliedOwner(owner))
            {
                removedAny = true;
                continue;
            }

            filtered.Add(adapter);
        }

        return removedAny ? filtered : adapters;
    }
}
