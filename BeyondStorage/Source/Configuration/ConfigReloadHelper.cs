using System;
using BeyondStorage.Infrastructure;
using BeyondStorage.Multiplayer;
using BeyondStorage.Storage;
using BeyondStorage.UI;

namespace BeyondStorage.Configuration;

/// <summary>
/// Helper class for reloading configuration from disk.
/// Provides centralized config reload functionality across multiple commands.
/// </summary>
public static class ConfigReloadHelper
{
    /// <summary>
    /// Reloads configuration from disk.
    /// </summary>
    public static void ReloadConfig()
    {
        try
        {
            ModConfig.LoadConfig();
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to reload config: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Propagates configuration changes to connected clients (if server/host), invalidates caches,
    /// and refreshes in-game UI windows when a world is active.
    /// </summary>
    public static void NotifyConfigChanged()
    {
        ServerUtils.BroadcastConfigToClientsIfServer();
        StorageContextFactory.InvalidateAllCaches();

        if (WorldTools.IsWorldHasPrimaryPlayer())
        {
            UIRefreshHelper.RefreshAllWindows(nameof(NotifyConfigChanged), isStackOperation: false);
        }
    }
}