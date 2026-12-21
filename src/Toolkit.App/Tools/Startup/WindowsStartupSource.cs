using System.IO;
using Microsoft.Win32;
using Toolkit.Core;

namespace Toolkit.App.Tools.Startup;

public sealed class WindowsStartupSource : IStartupSource
{
    public CoreResult<IReadOnlyList<StartupEntry>> List()
    {
        try
        {
            var rows = new List<StartupEntry>();
            ReadRun(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "User Run", rows);
            ReadRun(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", "Machine Run", rows);
            ReadRun(Registry.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Machine Run", rows);
            ReadFolder(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Startup), "User Startup", rows);
            ReadFolder(System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonStartup), "Machine Startup", rows);
            return CoreResult<IReadOnlyList<StartupEntry>>.Success(rows);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<StartupEntry>>.Fail("The startup list could not be read.");
        }
    }

    public CoreResult<bool> SetEnabled(StartupEntry entry, bool enabled)
    {
        try
        {
            var (root, path) = ApprovedKey(entry);
            using var key = root.CreateSubKey(path, true) ?? throw new InvalidOperationException("The startup item could not be changed.");
            var bytes = new byte[12];
            bytes[0] = enabled ? (byte)0x02 : (byte)0x03;
            key.SetValue(entry.Name, bytes, RegistryValueKind.Binary);
            return CoreResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return CoreResult<bool>.Fail(ex.Message);
        }
    }

    private static void ReadRun(RegistryKey root, string path, string place, List<StartupEntry> rows)
    {
        using var key = root.OpenSubKey(path);
        if (key is null)
            return;
        foreach (var name in key.GetValueNames())
        {
            var command = key.GetValue(name)?.ToString() ?? "";
            rows.Add(new StartupEntry(name, place, command, IsEnabled(root, ApprovedPath(place, path), name)));
        }
    }

    private static void ReadFolder(string folder, string place, List<StartupEntry> rows)
    {
        if (!Directory.Exists(folder))
            return;
        foreach (var file in Directory.GetFiles(folder))
        {
            var name = Path.GetFileName(file);
            if (string.Equals(name, "desktop.ini", StringComparison.OrdinalIgnoreCase))
                continue;
            var root = place == "User Startup" ? Registry.CurrentUser : Registry.LocalMachine;
            rows.Add(new StartupEntry(name, place, file, IsEnabled(root, ApprovedPath(place, ""), name)));
        }
    }

    private static bool IsEnabled(RegistryKey root, string path, string name)
    {
        using var key = root.OpenSubKey(path);
        if (key?.GetValue(name) is not byte[] bytes || bytes.Length == 0)
            return true;
        return bytes[0] != 0x03;
    }

    private static (RegistryKey Root, string Path) ApprovedKey(StartupEntry entry) =>
        entry.Place switch
        {
            "User Run" => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"),
            "Machine Run" when IsWow(entry) => (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32"),
            "Machine Run" => (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"),
            "User Startup" => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"),
            "Machine Startup" => (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"),
            _ => throw new InvalidOperationException("The startup item could not be changed.")
        };

    private static string ApprovedPath(string place, string runPath) => place switch
    {
        "User Run" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
        "Machine Run" when runPath.Contains("WOW6432Node", StringComparison.OrdinalIgnoreCase) => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32",
        "Machine Run" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
        "User Startup" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder",
        _ => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"
    };

    private static bool IsWow(StartupEntry entry)
    {
        using var wow = Registry.LocalMachine.OpenSubKey(@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run");
        using var native = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        var wowCommand = wow?.GetValue(entry.Name)?.ToString();
        var nativeCommand = native?.GetValue(entry.Name)?.ToString();
        if (wowCommand is null)
            return false;
        if (nativeCommand is null)
            return true;
        return string.Equals(wowCommand, entry.Command, StringComparison.Ordinal)
            && !string.Equals(nativeCommand, entry.Command, StringComparison.Ordinal);
    }
}
