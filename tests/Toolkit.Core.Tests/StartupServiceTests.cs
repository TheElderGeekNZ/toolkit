using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class StartupServiceTests
{
    private sealed class FakeStartup : IStartupSource
    {
        public List<(string Name, bool Enabled)> Changes { get; } = [];
        public CoreResult<IReadOnlyList<StartupEntry>> ListResult { get; set; } =
            CoreResult<IReadOnlyList<StartupEntry>>.Success([]);
        public CoreResult<bool> SetResult { get; set; } = CoreResult<bool>.Success(true);

        public CoreResult<IReadOnlyList<StartupEntry>> List() => ListResult;

        public CoreResult<bool> SetEnabled(StartupEntry entry, bool enabled)
        {
            Changes.Add((entry.Name, enabled));
            return SetResult;
        }
    }

    private sealed class FakeServices : IServiceSource
    {
        public List<(string Name, string StartType)> Changes { get; } = [];
        public CoreResult<IReadOnlyList<ServiceEntry>> ListResult { get; set; } =
            CoreResult<IReadOnlyList<ServiceEntry>>.Success([]);
        public CoreResult<bool> SetResult { get; set; } = CoreResult<bool>.Success(true);

        public CoreResult<IReadOnlyList<ServiceEntry>> List() => ListResult;

        public CoreResult<bool> SetStartType(string serviceName, string startType)
        {
            Changes.Add((serviceName, startType));
            return SetResult;
        }
    }

    private static StartupEntry Start(string name, string place, bool enabled = true) =>
        new(name, place, name + ".exe", enabled);

    private static ServiceEntry Service(string display, string name, string startType) =>
        new(display, name, startType, startType is "Automatic" or "Manual" or "Boot" or "System");

    [Fact]
    public void Startup_rows_sort_by_name_then_place()
    {
        var source = new FakeStartup
        {
            ListResult = CoreResult<IReadOnlyList<StartupEntry>>.Success(
            [
                Start("beta", "User Startup"),
                Start("Alpha", "Machine Startup"),
                Start("Alpha", "User Run"),
                Start("Alpha", "Machine Run")
            ])
        };

        var listed = StartupService.ListStartup(source);

        Assert.True(listed.Ok);
        Assert.Equal(
            ["User Run", "Machine Run", "Machine Startup", "User Startup"],
            listed.Value!.Select(item => item.Place));
        Assert.Equal(["Alpha", "Alpha", "Alpha", "beta"], listed.Value.Select(item => item.Name));
    }

    [Fact]
    public void Service_rows_sort_by_display_name_then_service_name()
    {
        var source = new FakeServices
        {
            ListResult = CoreResult<IReadOnlyList<ServiceEntry>>.Success(
            [
                Service("beta", "BetaSvc", "Manual"),
                Service("Alpha", "Zulu", "Automatic"),
                Service("Alpha", "AlphaSvc", "Disabled")
            ])
        };

        var listed = StartupService.ListServices(source);

        Assert.True(listed.Ok);
        Assert.Equal(["AlphaSvc", "Zulu", "BetaSvc"], listed.Value!.Select(item => item.ServiceName));
    }

    [Fact]
    public void Blank_service_display_name_loads_as_the_service_name()
    {
        var source = new FakeServices
        {
            ListResult = CoreResult<IReadOnlyList<ServiceEntry>>.Success(
            [
                new ServiceEntry("", "PlainSvc", "Manual", true),
                new ServiceEntry("   ", "SpaceSvc", "Disabled", false)
            ])
        };

        var listed = StartupService.ListServices(source);

        Assert.True(listed.Ok);
        Assert.Equal(["PlainSvc", "SpaceSvc"], listed.Value!.Select(item => item.DisplayName));
        Assert.True(listed.Value[0].Enabled);
        Assert.False(listed.Value[1].Enabled);
    }

    [Fact]
    public void Filter_matches_startup_name_and_service_display_name()
    {
        var startup = StartupService.FilterStartup(
        [
            Start("Toolkit Helper", "User Run"),
            Start("notepad", "User Run")
        ], "tool");
        var services = StartupService.FilterServices(
        [
            Service("Toolkit Service", "ToolkitSvc", "Manual"),
            Service("notepad", "NoteSvc", "Manual")
        ], "tool");

        Assert.Equal(["Toolkit Helper"], startup.Select(item => item.Name));
        Assert.Equal(["Toolkit Service"], services.Select(item => item.DisplayName));
        Assert.Equal(2, StartupService.FilterStartup(
        [
            Start("Toolkit Helper", "User Run"),
            Start("notepad", "User Run")
        ], "").Count);
        Assert.Equal(2, StartupService.FilterServices(
        [
            Service("Toolkit Service", "ToolkitSvc", "Manual"),
            Service("notepad", "NoteSvc", "Manual")
        ], "").Count);
    }

    [Fact]
    public void Failed_lists_surface_the_read_error()
    {
        var startup = new FakeStartup
        {
            ListResult = CoreResult<IReadOnlyList<StartupEntry>>.Fail("The startup list could not be read.")
        };
        var services = new FakeServices
        {
            ListResult = CoreResult<IReadOnlyList<ServiceEntry>>.Fail("The service list could not be read.")
        };

        Assert.Equal("The startup list could not be read.", StartupService.ListStartup(startup).Error);
        Assert.Equal("The service list could not be read.", StartupService.ListServices(services).Error);
    }

    [Fact]
    public void Enable_and_disable_skip_an_item_already_in_that_state()
    {
        var startup = new FakeStartup();
        var services = new FakeServices();

        Assert.Equal("Already enabled.", StartupService.EnableStartup(startup, Start("One", "User Run")).Error);
        Assert.Equal("Already disabled.", StartupService.DisableService(services, Service("Off", "OffSvc", "Disabled")).Error);
        Assert.Empty(startup.Changes);
        Assert.Empty(services.Changes);
    }

    [Fact]
    public void Enable_and_disable_call_the_source()
    {
        var startup = new FakeStartup();
        var services = new FakeServices();

        Assert.True(StartupService.DisableStartup(startup, Start("One", "User Run")).Ok);
        Assert.True(StartupService.EnableService(services, Service("Off", "OffSvc", "Disabled")).Ok);
        Assert.Equal([("One", false)], startup.Changes);
        Assert.Equal([("OffSvc", "Manual")], services.Changes);
    }

    [Fact]
    public void Failed_change_surfaces_the_source_error()
    {
        var startup = new FakeStartup { SetResult = CoreResult<bool>.Fail("Access denied.") };

        var result = StartupService.DisableStartup(startup, Start("One", "User Run"));

        Assert.False(result.Ok);
        Assert.Equal("Access denied.", result.Error);
    }
}