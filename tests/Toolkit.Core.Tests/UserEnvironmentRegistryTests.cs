using System.Runtime.Versioning;
using Microsoft.Win32;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

[SupportedOSPlatform("windows")]
public class UserEnvironmentRegistryTests
{
    [Fact]
    public void Read_returns_expand_string_text_without_expanding_it()
    {
        WithTestKey(key =>
        {
            key.SetValue("Path", @"%SystemRoot%\system32", RegistryValueKind.ExpandString);
            key.SetValue("Count", 1, RegistryValueKind.DWord);

            IReadOnlyDictionary<string, string> values = UserEnvironmentRegistry.Read(key);

            Assert.Equal(@"%SystemRoot%\system32", Assert.Single(values).Value);
            Assert.Equal("Path", Assert.Single(values).Key);
        });
    }

    [Fact]
    public void Write_keeps_expand_string_kind_and_stored_spelling()
    {
        WithTestKey(key =>
        {
            key.SetValue("Path", @"%SystemRoot%\system32", RegistryValueKind.ExpandString);

            UserEnvironmentRegistry.Set(key, "PATH", @"%SystemRoot%\SysWOW64");

            Assert.Equal("Path", Assert.Single(key.GetValueNames()));
            Assert.Equal(RegistryValueKind.ExpandString, key.GetValueKind("Path"));
            Assert.Equal(
                @"%SystemRoot%\SysWOW64",
                key.GetValue("Path", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        });
    }

    [Fact]
    public void Write_new_name_uses_string_kind()
    {
        WithTestKey(key =>
        {
            UserEnvironmentRegistry.Set(key, "NewName", "one");

            Assert.Equal("NewName", Assert.Single(key.GetValueNames()));
            Assert.Equal(RegistryValueKind.String, key.GetValueKind("NewName"));
            Assert.Equal("one", key.GetValue("NewName") as string);
        });
    }

    [Fact]
    public void Delete_removes_a_name_and_missing_name_does_not_throw()
    {
        WithTestKey(key =>
        {
            key.SetValue("Gone", "1", RegistryValueKind.String);

            UserEnvironmentRegistry.Set(key, "Gone", null);

            Assert.Empty(key.GetValueNames());
            UserEnvironmentRegistry.Set(key, "Missing", null);
            Assert.Empty(key.GetValueNames());
        });
    }

    [Fact]
    public void Name_of_255_characters_throws_and_leaves_the_key_unchanged()
    {
        WithTestKey(key =>
        {
            key.SetValue("Keep", "stay", RegistryValueKind.String);
            string[] names = key.GetValueNames();
            object? stored = key.GetValue("Keep", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            RegistryValueKind kind = key.GetValueKind("Keep");

            Assert.Throws<ArgumentException>(() =>
                UserEnvironmentRegistry.Set(key, new string('A', 255), "nope"));

            Assert.Equal(names, key.GetValueNames());
            Assert.Equal(stored, key.GetValue("Keep", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
            Assert.Equal(kind, key.GetValueKind("Keep"));
        });
    }

    [Fact]
    public void Null_empty_and_equals_names_throw_and_leave_the_key_unchanged()
    {
        WithTestKey(key =>
        {
            key.SetValue("Keep", "stay", RegistryValueKind.String);

            Assert.Throws<ArgumentNullException>(() => UserEnvironmentRegistry.Set(key, null!, "x"));
            Assert.Throws<ArgumentException>(() => UserEnvironmentRegistry.Set(key, "", "x"));
            Assert.Throws<ArgumentException>(() => UserEnvironmentRegistry.Set(key, "A=B", "x"));

            Assert.Equal("Keep", Assert.Single(key.GetValueNames()));
            Assert.Equal("stay", key.GetValue("Keep") as string);
            Assert.Equal(RegistryValueKind.String, key.GetValueKind("Keep"));
        });
    }

    private static void WithTestKey(Action<RegistryKey> check)
    {
        // Temporary key only. This does not open HKCU\Environment.
        string path = $@"Software\ToolkitEnvTests\{Guid.NewGuid():N}";
        RegistryKey? key = null;
        try
        {
            key = Registry.CurrentUser.CreateSubKey(path, writable: true);
            Assert.NotNull(key);
            check(key);
        }
        finally
        {
            key?.Dispose();
            Registry.CurrentUser.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
        }
    }
}
