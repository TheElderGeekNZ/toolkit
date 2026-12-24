using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class RegistryServiceTests
{
    [Fact]
    public void Parse_path_accepts_short_and_full_hives_and_rejects_others()
    {
        var shortUser = RegistryService.ParsePath(@"  hkcu\Environment  ");
        var fullMachine = RegistryService.ParsePath(@"HKEY_LOCAL_MACHINE\SOFTWARE");
        var hiveOnly = RegistryService.ParsePath("HKEY_CURRENT_USER");
        var empty = RegistryService.ParsePath("   ");
        var other = RegistryService.ParsePath(@"HKEY_CLASSES_ROOT\txtfile");

        Assert.True(shortUser.Ok);
        Assert.Equal("HKEY_CURRENT_USER", shortUser.Value!.Hive);
        Assert.Equal("Environment", shortUser.Value.SubKey);
        Assert.Equal(@"HKEY_CURRENT_USER\Environment", shortUser.Value.FullPath);
        Assert.True(fullMachine.Ok);
        Assert.Equal(@"HKEY_LOCAL_MACHINE\SOFTWARE", fullMachine.Value!.FullPath);
        Assert.True(hiveOnly.Ok);
        Assert.Equal("HKEY_CURRENT_USER", hiveOnly.Value!.FullPath);
        Assert.Equal("", hiveOnly.Value.SubKey);
        Assert.False(empty.Ok);
        Assert.Equal("A registry path is required.", empty.Error);
        Assert.False(other.Ok);
        Assert.Equal("That registry hive is not supported.", other.Error);
    }

    [Fact]
    public void Format_value_covers_common_kinds_and_the_default_name()
    {
        var text = RegistryService.FormatValue("", "REG_SZ", "hello", null);
        var expand = RegistryService.FormatValue("TEMP", "REG_EXPAND_SZ", @"%TEMP%", @"C:\Temp");
        var multi = RegistryService.FormatValue("List", "REG_MULTI_SZ", new[] { "a", "b" }, null);
        var dword = RegistryService.FormatValue("Flags", "REG_DWORD", -1, null);
        var qword = RegistryService.FormatValue("Big", "REG_QWORD", -1L, null);
        var binary = RegistryService.FormatValue("Blob", "REG_BINARY", new byte[] { 0x0A, 0xFF }, null);

        Assert.Equal("(Default)", text.Name);
        Assert.Equal("REG_SZ", text.Kind);
        Assert.Equal("hello", text.Data);
        Assert.Equal("", text.Expanded);
        Assert.Equal(@"%TEMP%", expand.Data);
        Assert.Equal(@"C:\Temp", expand.Expanded);
        Assert.Equal("a b", multi.Data);
        Assert.Equal("4294967295", dword.Data);
        Assert.Equal("18446744073709551615", qword.Data);
        Assert.Equal("0A FF", binary.Data);
        Assert.Equal("", binary.Expanded);
    }

    [Fact]
    public void Search_matches_names_and_readable_text_and_skips_binary_data()
    {
        var contents = new RegistryKeyContents(
            @"HKEY_CURRENT_USER\Software\Demo",
            ["Alpha", "Beta"],
            [
                RegistryService.FormatValue("Path", "REG_SZ", @"C:\Tools", null),
                RegistryService.FormatValue("Blob", "REG_BINARY", new byte[] { 0x41, 0x42 }, null),
                RegistryService.FormatValue("TEMP", "REG_EXPAND_SZ", @"%TEMP%", @"C:\Temp")
            ]);

        var all = RegistryService.Search(contents, "");
        var child = RegistryService.Search(contents, "alp");
        var valueName = RegistryService.Search(contents, "path");
        var text = RegistryService.Search(contents, "tools");
        var expanded = RegistryService.Search(contents, @"c:\temp");
        var binaryName = RegistryService.Search(contents, "blob");
        var binaryData = RegistryService.Search(contents, "41 42");
        var spaces = RegistryService.Search(contents, " ");

        Assert.Equal(5, all.Count);
        Assert.Equal("Key", all[0].Kind);
        Assert.Equal("Alpha", all[0].Name);
        Assert.Equal("REG_SZ", all[2].Kind);
        Assert.Single(child);
        Assert.Equal("Alpha", child[0].Name);
        Assert.Single(valueName);
        Assert.Equal("Path", valueName[0].Name);
        Assert.Single(text);
        Assert.Equal(@"C:\Tools", text[0].Detail);
        Assert.Single(expanded);
        Assert.Equal(@"%TEMP% C:\Temp", expanded[0].Detail);
        Assert.Single(binaryName);
        Assert.Equal("Blob", binaryName[0].Name);
        Assert.Empty(binaryData);
        Assert.Empty(spaces);
    }
}