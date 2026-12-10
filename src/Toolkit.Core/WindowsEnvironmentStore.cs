using System.Collections;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Toolkit.Core;

[SupportedOSPlatform("windows")]
public sealed class WindowsEnvironmentStore : IEnvironmentStore
{
    private const int HWND_BROADCAST = 0xffff;
    private const int WM_SETTINGCHANGE = 0x001A;
    private const int SMTO_ABORTIFHUNG = 0x0002;

    public IReadOnlyDictionary<string, string> Read(EnvironmentVariableTarget target)
    {
        if (target == EnvironmentVariableTarget.User)
            return ReadUser();

        if (target == EnvironmentVariableTarget.Process)
            return ReadProcess();

        throw new ArgumentOutOfRangeException(nameof(target), target, "Only process and user targets are supported.");
    }

    public void SetUser(string name, string? value)
    {
        using RegistryKey key = OpenUserEnvironmentKey(writable: true);
        UserEnvironmentRegistry.Set(key, name, value);
        BroadcastEnvironmentChange();
    }

    private static IReadOnlyDictionary<string, string> ReadUser()
    {
        using RegistryKey key = OpenUserEnvironmentKey(writable: false);
        return UserEnvironmentRegistry.Read(key);
    }

    private static IReadOnlyDictionary<string, string> ReadProcess()
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables(EnvironmentVariableTarget.Process))
        {
            if (entry.Key is string key && entry.Value is string value)
                copy[key] = value;
        }

        return copy;
    }

    private static RegistryKey OpenUserEnvironmentKey(bool writable)
    {
        return Registry.CurrentUser.OpenSubKey("Environment", writable)
            ?? throw new InvalidOperationException("The user environment registry key is missing.");
    }

    private static void BroadcastEnvironmentChange()
    {
        SendMessageTimeout(
            new IntPtr(HWND_BROADCAST),
            WM_SETTINGCHANGE,
            IntPtr.Zero,
            "Environment",
            SMTO_ABORTIFHUNG,
            1000,
            out _);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        int msg,
        IntPtr wParam,
        string lParam,
        int fuFlags,
        int uTimeout,
        out IntPtr lpdwResult);
}

[SupportedOSPlatform("windows")]
internal static class UserEnvironmentRegistry
{
    internal static IReadOnlyDictionary<string, string> Read(RegistryKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in key.GetValueNames())
        {
            object? raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw is string value)
                copy[name] = value;
        }

        return copy;
    }

    internal static void Set(RegistryKey key, string name, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name.Contains('='))
            throw new ArgumentException("Environment variable name cannot contain '='.", nameof(name));
        if (name.Length >= 255)
            throw new ArgumentException("Environment variable name or value is too long.", nameof(name));

        string? storedName = FindStoredName(key, name);
        if (value is null)
        {
            if (storedName is not null)
                key.DeleteValue(storedName, throwOnMissingValue: false);
            return;
        }

        if (storedName is null)
        {
            key.SetValue(name, value, RegistryValueKind.String);
            return;
        }

        RegistryValueKind kind = key.GetValueKind(storedName);
        key.SetValue(storedName, value, kind);
    }

    private static string? FindStoredName(RegistryKey key, string name)
    {
        foreach (string existing in key.GetValueNames())
        {
            if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase))
                return existing;
        }

        return null;
    }
}
