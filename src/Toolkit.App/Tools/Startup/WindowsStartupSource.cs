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
            ReadRun(Microsoft.Win32.Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "User Run", rows);
            ReadRun(Microsoft.Win32.Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", "Machine Run", rows);
            ReadRun(Microsoft.Win32.Registry.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Machine Run", rows);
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
            var root = entry.Place is "User Run" or "User Startup" ? Microsoft.Win32.Registry.CurrentUser : Microsoft.Win32.Registry.LocalMachine;
            var path = entry.ApprovedPath.Length > 0 ? entry.ApprovedPath : ApprovedPath(entry.Place, "");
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
            var approved = ApprovedPath(place, path);
            rows.Add(new StartupEntry(name, place, command, IsEnabled(root, approved, name), approved));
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
            var root = place == "User Startup" ? Microsoft.Win32.Registry.CurrentUser : Microsoft.Win32.Registry.LocalMachine;
            var approved = ApprovedPath(place, "");
            rows.Add(new StartupEntry(name, place, file, IsEnabled(root, approved, name), approved));
        }
    }

    private static bool IsEnabled(RegistryKey root, string path, string name)
    {
        using var key = root.OpenSubKey(path);
        if (key?.GetValue(name) is not byte[] bytes || bytes.Length == 0)
            return true;
        return bytes[0] != 0x03;
    }

    private static string ApprovedPath(string place, string runPath) => place switch
    {
        "User Run" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
        "Machine Run" when runPath.Contains("WOW6432Node", StringComparison.OrdinalIgnoreCase) => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32",
        "Machine Run" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
        "User Startup" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder",
        _ => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"
    };
}
