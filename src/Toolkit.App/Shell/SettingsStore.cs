using System.IO;
using Toolkit.Core;

namespace Toolkit.App.Shell;

public sealed class SettingsStore : ISettingsStore
{
    private readonly string _path;
    public SettingsDocument Current { get; private set; }
    public string? StartupStatus { get; private set; }

    private SettingsStore(string path, SettingsDocument current, string? startupStatus)
    {
        _path = path;
        Current = current;
        StartupStatus = startupStatus;
    }

    public static SettingsStore Load()
    {
        var directory = Path.GetDirectoryName(Environment.ProcessPath)!;
        var path = Path.Combine(directory, "toolkit-settings.json");
        if (!File.Exists(path))
            return new SettingsStore(path, new SettingsDocument(), null);

        try
        {
            var json = File.ReadAllText(path);
            var loaded = SettingsDocument.FromJson(json);
            if (loaded.Ok)
                return new SettingsStore(path, loaded.Value!, null);
        }
        catch (Exception)
        {
        }

        try
        {
            File.Copy(path, path + ".bak", overwrite: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return new SettingsStore(path, new SettingsDocument(), "Settings file was unreadable and was reset.");
    }

    public bool Save()
    {
        try
        {
            File.WriteAllText(_path, Current.ToJson());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
