using System;
using System.Reflection;
using BeyondStorage.Infrastructure;
using HarmonyLib.Tools;

namespace BeyondStorage.Harmony;

/// <summary>
/// Works around a breaking change in the 7 Days To Die 3.5.0 log API.
/// <para>
/// 3.5.0 removed <c>Log.Error(string)</c> and replaced it with
/// <c>Log.Error(string, string, SdtdErrorCodes?)</c> and <c>Log.Error(string, LoggerData&amp;)</c>.
/// The Harmony wrapper that ships with the game (<c>Mods/0_TFP_Harmony</c>, TfpHarmony v1.1.0.4)
/// was not rebuilt for that change and still calls the removed <c>Log.Error(string)</c> overload
/// when it forwards a Harmony log message to the game log.
/// </para>
/// <para>
/// The consequence is severe: the moment Harmony reports <em>any</em> patching problem, the
/// wrapper throws <c>MissingMethodException: Method not found: void .Log.Error(string)</c>.
/// That exception escapes <c>Harmony.PatchAll</c>, aborts mod initialisation and - because
/// Harmony reports the problem by logging it - the original, actually useful error message is
/// destroyed along the way.
/// </para>
/// <para>
/// This bridge detects the new Log API and takes over Harmony's log channel, forwarding the
/// messages ourselves through the current API, so the real patching error survives.
/// </para>
/// </summary>
public static class HarmonyLogBridge
{
    private const string MessageReceivedFieldName = "MessageReceived";

    /// <summary>
    /// True when this bridge replaced the game supplied Harmony log wrapper.
    /// </summary>
    public static bool Installed { get; private set; }

    /// <summary>
    /// Installs the bridge when the running game uses the reworked Log API.
    /// Does nothing on game versions where the stock Harmony wrapper still works.
    /// </summary>
    public static void Install()
    {
        if (Installed)
        {
            return;
        }

        try
        {
            if (!GameLogApiChanged())
            {
                // 3.4.0 and older: Log.Error(string) still exists, the stock wrapper works fine.
                return;
            }

            var field = typeof(Logger).GetField(MessageReceivedFieldName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null)
            {
                ModLogger.Warning("Harmony log bridge not installed: Harmony does not expose a MessageReceived field.");
                return;
            }

            // The stock wrapper calls the removed Log.Error(string) overload, so it has to go.
            field.SetValue(null, null);

            // ... and we forward the messages ourselves, using the current Log API.
            Logger.MessageReceived += OnHarmonyMessageReceived;

            Installed = true;
        }
        catch (Exception e)
        {
            ModLogger.Warning($"Could not install the Harmony log bridge: {e.Message}");
        }
    }

    /// <summary>
    /// True when the running game no longer exposes <c>Log.Error(string)</c> (7 Days To Die 3.5.0+).
    /// </summary>
    private static bool GameLogApiChanged()
    {
        var legacyOverload = typeof(Log).GetMethod(
            "Error",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(string) },
            null);

        return legacyOverload == null;
    }

    private static void OnHarmonyMessageReceived(object sender, Logger.LogEventArgs args)
    {
        try
        {
            var message = args?.Message;
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            switch (args.LogChannel)
            {
                case Logger.LogChannel.Error:
                    ModLogger.Error(message);
                    break;

                case Logger.LogChannel.Warn:
                    ModLogger.Warning(message);
                    break;

                default:
                    ModLogger.Info(message);
                    break;
            }
        }
        catch (Exception e)
        {
            // Logging must never be the reason a mod fails to load, so report and carry on.
            ModLogger.Warning($"Harmony log bridge could not forward a Harmony message: {e.Message}");
        }
    }
}
