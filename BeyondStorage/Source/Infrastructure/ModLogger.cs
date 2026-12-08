using System;
using System.Reflection;
using BeyondStorage.Configuration;
using BeyondStorage.Diagnostics;

namespace BeyondStorage.Infrastructure;

public static class ModLogger
{
    private const int LegacyErrorParamCount = 1;
    private const int ExtendedErrorParamCount = 3;
    private const int ExtendedErrorThirdParamIndex = 2;

    private static string s_prefix = "";
    private static readonly MethodInfo s_logErrorMethod;
    private static readonly int s_logErrorParamCount;
    private static readonly Type s_logErrorThirdParamType;

    static ModLogger()
    {
        s_logErrorMethod = ResolveLogErrorMethod(out s_logErrorParamCount, out s_logErrorThirdParamType);
    }

    private static MethodInfo ResolveLogErrorMethod(out int paramCount, out Type thirdParamType)
    {
        Type logType = typeof(Log);

        // v3.4 and v3.5.0 client expose Log.Error(string); v3.5.0 server build 27073400 replaced it with
        // Log.Error(string _txt, string _context = null, Nullable<SdtdErrorCodes> _errorCode = null).
        MethodInfo legacy = logType.GetMethod(
            nameof(Log.Error),
            BindingFlags.Public | BindingFlags.Static,
            null,
            [typeof(string)],
            null);
        if (legacy != null)
        {
            paramCount = LegacyErrorParamCount;
            thirdParamType = null;
            return legacy;
        }

        MethodInfo[] methods = logType.GetMethods(BindingFlags.Public | BindingFlags.Static);
        foreach (MethodInfo method in methods)
        {
            if (!string.Equals(method.Name, nameof(Log.Error), StringComparison.Ordinal))
            {
                continue;
            }

            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length != ExtendedErrorParamCount)
            {
                continue;
            }

            Type p0 = parameters[0].ParameterType;
            Type p1 = parameters[1].ParameterType;
            Type p2 = parameters[ExtendedErrorThirdParamIndex].ParameterType;
            if (p0 == typeof(string) && p1 == typeof(string) && !p2.IsByRef)
            {
                paramCount = ExtendedErrorParamCount;
                thirdParamType = p2;
                return method;
            }
        }

        paramCount = 0;
        thirdParamType = null;
        return null;
    }

    private static void InvokeLogError(string message)
    {
        if (s_logErrorMethod == null)
        {
            Log.Warning(message);
            return;
        }

        try
        {
            if (s_logErrorParamCount == LegacyErrorParamCount)
            {
                s_logErrorMethod.Invoke(null, [message]);
                return;
            }

            if (s_logErrorParamCount == ExtendedErrorParamCount)
            {
                bool isNonNullableValueType = s_logErrorThirdParamType != null
                    && s_logErrorThirdParamType.IsValueType
                    && Nullable.GetUnderlyingType(s_logErrorThirdParamType) == null;
                object thirdArg = isNonNullableValueType ? Activator.CreateInstance(s_logErrorThirdParamType) : null;
                s_logErrorMethod.Invoke(null, [message, null, thirdArg]);
                return;
            }
        }
        catch (Exception)
        {
            // Fall back to Log.Warning so logging never throws back into callers or HarmonyLogBridge.
        }

        Log.Warning(message);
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