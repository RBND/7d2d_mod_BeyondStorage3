using System;
using System.Reflection;
using BeyondStorage.Configuration;
using BeyondStorage.Diagnostics;

namespace BeyondStorage.Infrastructure;

public static class ModLogger
{
    private static string s_prefix = "";
    private static bool s_hasLegacyErrorOverload;
    private static bool s_errorFallbackWarned;
    private static readonly Action<string> s_logError = ResolveLogError();

    internal static bool HasLegacyErrorOverload => s_hasLegacyErrorOverload;

    private static Action<string> ResolveLogError()
    {
        try
        {
            Type logType = typeof(Log);

            // 3.4.x and 3.5.0 client expose Log.Error(string); 3.5.0 server build 27073400 removed it
            // in favour of Log.Error(string _txt, string _context = null, SdtdErrorCodes? _errorCode = null).
            MethodInfo legacy = logType.GetMethod(
                nameof(Log.Error),
                BindingFlags.Public | BindingFlags.Static,
                null,
                [typeof(string)],
                null);
            if (legacy != null)
            {
                s_hasLegacyErrorOverload = true;
                return (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), legacy);
            }

            s_hasLegacyErrorOverload = false;

            foreach (MethodInfo method in logType.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (!string.Equals(method.Name, nameof(Log.Error), StringComparison.Ordinal))
                {
                    continue;
                }

                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == 3
                    && parameters[0].ParameterType == typeof(string)
                    && parameters[1].ParameterType == typeof(string)
                    && !parameters[2].ParameterType.IsByRef)
                {
                    return msg => method.Invoke(null, [msg, null, null]);
                }
            }
        }
        catch (Exception)
        {
            s_hasLegacyErrorOverload = false;
            return null;
        }

        return null;
    }

    private static void InvokeLogError(string message)
    {
        if (s_logError != null)
        {
            try
            {
                s_logError(message);
                return;
            }
            catch (Exception e)
            {
                WarnErrorFallbackOnce(e.InnerException?.Message ?? e.Message);
            }
        }
        else
        {
            WarnErrorFallbackOnce("no compatible Log.Error overload found");
        }

        try
        {
            Log.Warning(message);
        }
        catch (Exception)
        {
            return;
        }
    }

    private static void WarnErrorFallbackOnce(string reason)
    {
        if (s_errorFallbackWarned)
        {
            return;
        }

        s_errorFallbackWarned = true;
        try
        {
            Log.Warning($"{Prefix}(Warn) Log.Error unavailable, logging errors as warnings ({reason}).");
        }
        catch (Exception)
        {
            return;
        }
    }

    private static string Prefix
    {
        get
        {
            if (string.IsNullOrEmpty(s_prefix))
            {
                try
                {
                    s_prefix = $"{ModInfo.ModName}(v{ModInfo.Version})";
                }
                catch (Exception)
                {
                    // Fallback to just ModName if version retrieval fails
                    s_prefix = ModInfo.ModName;
                }
            }
            return s_prefix;
        }
    }

    public static void Info(string text)
    {
        Log.Out($"{Prefix}(Info) {text}");
    }

    public static void Error(string error, Exception e = null)
    {
        // Do NOT call this if you don't absolutely have to.
        // It will cause Red log message in the game console, which will also open because of that.
        // This disrupts players, server admins, and everyone else. Don't do it.
#if DEBUG
        error = StackTraceProvider.AppendStackTrace(error, e);
#endif
        InvokeLogError($"{Prefix}(Error) {error}");
    }

    /// <summary>
    /// Call to put debug information into the log that you might want users to send you when they report issues.
    /// </summary>
    public static void DebugLog(string text, Exception e = null)
    {
        if (ModConfig.IsDebug())
        {
#if DEBUG
            if (e != null)
            {
                text = StackTraceProvider.AppendStackTrace(text, e);
            }
#endif
            Log.Out($"{Prefix}(Debug) {text}");
        }
    }

    public static void Warning(string text)
    {
        Log.Warning($"{Prefix}(Warn) {text}");
    }
}