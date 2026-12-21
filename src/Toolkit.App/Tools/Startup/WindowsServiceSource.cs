using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Toolkit.Core;

namespace Toolkit.App.Tools.Startup;

public sealed class WindowsServiceSource : IServiceSource
{
    public CoreResult<IReadOnlyList<ServiceEntry>> List()
    {
        try
        {
            using var services = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services")
                ?? throw new InvalidOperationException("The service list could not be read.");
            var rows = new List<ServiceEntry>();
            foreach (var name in services.GetSubKeyNames())
            {
                using var key = services.OpenSubKey(name);
                if (key is null)
                    continue;
                var type = Convert.ToInt32(key.GetValue("Type") ?? 0);
                if ((type & 0x30) == 0)
                    continue;
                var start = Convert.ToInt32(key.GetValue("Start") ?? 3);
                var startType = start switch
                {
                    0 => "Boot",
                    1 => "System",
                    2 => "Automatic",
                    3 => "Manual",
                    4 => "Disabled",
                    _ => "Manual"
                };
                var display = ResolveDisplayName(key.GetValue("DisplayName")?.ToString() ?? "", name);
                var enabled = startType is "Automatic" or "Manual" or "Boot" or "System";
                rows.Add(new ServiceEntry(display, name, startType, enabled));
            }

            return CoreResult<IReadOnlyList<ServiceEntry>>.Success(rows);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<ServiceEntry>>.Fail("The service list could not be read.");
        }
    }

    public CoreResult<bool> SetStartType(string serviceName, string startType)
    {
        try
        {
            var start = startType switch
            {
                "Manual" => 3,
                "Disabled" => 4,
                _ => throw new InvalidOperationException("The service could not be changed.")
            };
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + serviceName, true)
                ?? throw new InvalidOperationException("The service could not be changed.");
            key.SetValue("Start", start, RegistryValueKind.DWord);
            return CoreResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return CoreResult<bool>.Fail(ex.Message);
        }
    }

    private static string ResolveDisplayName(string display, string serviceName)
    {
        if (display.Length == 0 || display[0] != '@')
            return display;

        var buffer = new StringBuilder(1024);
        if (SHLoadIndirectString(display, buffer, buffer.Capacity, IntPtr.Zero) == 0)
        {
            var resolved = buffer.ToString();
            if (resolved.Length > 0 && resolved[0] != '@')
                return resolved;
        }

        var separator = display.LastIndexOf(';');
        if (separator >= 0 && separator < display.Length - 1)
        {
            var fallback = display[(separator + 1)..].Trim();
            if (fallback.Length > 0 && fallback[0] != '@')
                return fallback;
        }

        return serviceName;
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int SHLoadIndirectString(
        string pszSource,
        StringBuilder pszOutBuf,
        int cchOutBuf,
        IntPtr ppvReserved);
}
