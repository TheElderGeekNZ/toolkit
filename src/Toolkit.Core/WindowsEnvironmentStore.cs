using System.Collections;

namespace Toolkit.Core;

public sealed class WindowsEnvironmentStore : IEnvironmentStore
{
    public IReadOnlyDictionary<string, string> Read(EnvironmentVariableTarget target)
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables(target))
        {
            if (entry.Key is string key && entry.Value is string value)
                copy[key] = value;
        }

        return copy;
    }

    public void SetUser(string name, string? value)
    {
        Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.User);
    }
}
