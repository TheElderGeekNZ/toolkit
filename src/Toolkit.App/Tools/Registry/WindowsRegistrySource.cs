using System.Security;
using Microsoft.Win32;
using Toolkit.Core;

namespace Toolkit.App.Tools.Registry;

public sealed class WindowsRegistrySource : IRegistrySource
{
    public CoreResult<IReadOnlyList<string>> ListChildren(string path)
    {
        var opened = Open(path);
        if (!opened.Ok)
            return CoreResult<IReadOnlyList<string>>.Fail(opened.Error!);
        var key = opened.Value.Key;
        try
        {
            var names = key.GetSubKeyNames();
            Array.Sort(names, StringComparer.OrdinalIgnoreCase);
            return CoreResult<IReadOnlyList<string>>.Success(names);
        }
        catch (SecurityException)
        {
            return CoreResult<IReadOnlyList<string>>.Fail("Access to that registry key was denied.");
        }
        catch (UnauthorizedAccessException)
        {
            return CoreResult<IReadOnlyList<string>>.Fail("Access to that registry key was denied.");
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<string>>.Fail("The registry key could not be read.");
        }
        finally
        {
            if (opened.Value.Owned)
                key.Dispose();
        }
    }

    public CoreResult<RegistryKeyContents> Read(string path)
    {
        var parsed = RegistryService.ParsePath(path);
        if (!parsed.Ok)
            return CoreResult<RegistryKeyContents>.Fail(parsed.Error!);
        var opened = Open(parsed.Value!.FullPath);
        if (!opened.Ok)
            return CoreResult<RegistryKeyContents>.Fail(opened.Error!);
        var key = opened.Value.Key;
        try
        {
            var children = key.GetSubKeyNames();
            Array.Sort(children, StringComparer.OrdinalIgnoreCase);
            var values = new List<RegistryValueRow>();
            foreach (var name in key.GetValueNames())
            {
                try
                {
                    var kind = KindName(key.GetValueKind(name));
                    object? value;
                    string? expanded = null;
                    if (kind == "REG_EXPAND_SZ")
                    {
                        value = key.GetValue(name, "", RegistryValueOptions.DoNotExpandEnvironmentNames);
                        var stored = value as string ?? "";
                        expanded = System.Environment.ExpandEnvironmentVariables(stored);
                    }
                    else
                    {
                        value = key.GetValue(name);
                    }

                    values.Add(RegistryService.FormatValue(name, kind, value, expanded));
                }
                catch (Exception)
                {
                }
            }

            values.Sort(CompareValues);
            return CoreResult<RegistryKeyContents>.Success(
                new RegistryKeyContents(parsed.Value.FullPath, children, values));
        }
        catch (SecurityException)
        {
            return CoreResult<RegistryKeyContents>.Fail("Access to that registry key was denied.");
        }
        catch (UnauthorizedAccessException)
        {
            return CoreResult<RegistryKeyContents>.Fail("Access to that registry key was denied.");
        }
        catch (Exception)
        {
            return CoreResult<RegistryKeyContents>.Fail("The registry key could not be read.");
        }
        finally
        {
            if (opened.Value.Owned)
                key.Dispose();
        }
    }

    private static CoreResult<(RegistryKey Key, bool Owned)> Open(string path)
    {
        var parsed = RegistryService.ParsePath(path);
        if (!parsed.Ok)
            return CoreResult<(RegistryKey Key, bool Owned)>.Fail(parsed.Error!);
        try
        {
            var root = parsed.Value!.Hive == "HKEY_CURRENT_USER" ? Microsoft.Win32.Registry.CurrentUser : Microsoft.Win32.Registry.LocalMachine;
            if (parsed.Value.SubKey.Length == 0)
                return CoreResult<(RegistryKey Key, bool Owned)>.Success((root, false));
            var key = root.OpenSubKey(parsed.Value.SubKey, false);
            if (key is null)
                return CoreResult<(RegistryKey Key, bool Owned)>.Fail("That registry key was not found.");
            return CoreResult<(RegistryKey Key, bool Owned)>.Success((key, true));
        }
        catch (SecurityException)
        {
            return CoreResult<(RegistryKey Key, bool Owned)>.Fail("Access to that registry key was denied.");
        }
        catch (UnauthorizedAccessException)
        {
            return CoreResult<(RegistryKey Key, bool Owned)>.Fail("Access to that registry key was denied.");
        }
        catch (Exception)
        {
            return CoreResult<(RegistryKey Key, bool Owned)>.Fail("The registry key could not be read.");
        }
    }

    private static string KindName(RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.String => "REG_SZ",
        RegistryValueKind.ExpandString => "REG_EXPAND_SZ",
        RegistryValueKind.MultiString => "REG_MULTI_SZ",
        RegistryValueKind.DWord => "REG_DWORD",
        RegistryValueKind.QWord => "REG_QWORD",
        RegistryValueKind.Binary => "REG_BINARY",
        RegistryValueKind.None => "REG_NONE",
        _ => "REG_UNKNOWN"
    };

    private static int CompareValues(RegistryValueRow left, RegistryValueRow right)
    {
        if (left.Name == "(Default)" && right.Name != "(Default)")
            return -1;
        if (right.Name == "(Default)" && left.Name != "(Default)")
            return 1;
        return StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
    }
}
