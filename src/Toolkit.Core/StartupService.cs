namespace Toolkit.Core;

public static class StartupService
{
    public static CoreResult<IReadOnlyList<StartupEntry>> ListStartup(IStartupSource source)
    {
        var listed = source.List();
        if (!listed.Ok)
            return CoreResult<IReadOnlyList<StartupEntry>>.Fail("The startup list could not be read.");

        var rows = (listed.Value ?? []).ToList();
        rows.Sort(CompareStartup);
        return CoreResult<IReadOnlyList<StartupEntry>>.Success(rows);
    }

    public static CoreResult<IReadOnlyList<ServiceEntry>> ListServices(IServiceSource source)
    {
        var listed = source.List();
        if (!listed.Ok)
            return CoreResult<IReadOnlyList<ServiceEntry>>.Fail("The service list could not be read.");

        var rows = new List<ServiceEntry>();
        foreach (var item in listed.Value ?? [])
        {
            var display = string.IsNullOrWhiteSpace(item.DisplayName) ? item.ServiceName : item.DisplayName;
            var enabled = item.StartType is "Automatic" or "Manual" or "Boot" or "System";
            rows.Add(item with { DisplayName = display, Enabled = enabled });
        }

        rows.Sort(CompareServices);
        return CoreResult<IReadOnlyList<ServiceEntry>>.Success(rows);
    }

    public static IReadOnlyList<StartupEntry> FilterStartup(IReadOnlyList<StartupEntry> items, string filter)
    {
        if (filter.Length == 0)
            return items;
        return items.Where(item => item.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static IReadOnlyList<ServiceEntry> FilterServices(IReadOnlyList<ServiceEntry> items, string filter)
    {
        if (filter.Length == 0)
            return items;
        return items.Where(item => item.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static CoreResult<bool> EnableStartup(IStartupSource source, StartupEntry entry)
    {
        if (entry.Enabled)
            return CoreResult<bool>.Fail("Already enabled.");
        return source.SetEnabled(entry, true);
    }

    public static CoreResult<bool> DisableStartup(IStartupSource source, StartupEntry entry)
    {
        if (!entry.Enabled)
            return CoreResult<bool>.Fail("Already disabled.");
        return source.SetEnabled(entry, false);
    }

    public static CoreResult<bool> EnableService(IServiceSource source, ServiceEntry entry)
    {
        if (entry.Enabled)
            return CoreResult<bool>.Fail("Already enabled.");
        return source.SetStartType(entry.ServiceName, "Manual");
    }

    public static CoreResult<bool> DisableService(IServiceSource source, ServiceEntry entry)
    {
        if (!entry.Enabled)
            return CoreResult<bool>.Fail("Already disabled.");
        return source.SetStartType(entry.ServiceName, "Disabled");
    }

    private static int CompareStartup(StartupEntry left, StartupEntry right)
    {
        var name = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
        if (name != 0)
            return name;
        var place = PlaceRank(left.Place).CompareTo(PlaceRank(right.Place));
        if (place != 0)
            return place;
        return string.Compare(left.Name, right.Name, StringComparison.Ordinal);
    }

    private static int CompareServices(ServiceEntry left, ServiceEntry right)
    {
        var display = string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase);
        if (display != 0)
            return display;
        return string.Compare(left.ServiceName, right.ServiceName, StringComparison.Ordinal);
    }

    private static int PlaceRank(string place) => place switch
    {
        "User Run" => 0,
        "Machine Run" => 1,
        "User Startup" => 2,
        "Machine Startup" => 3,
        _ => 4
    };
}