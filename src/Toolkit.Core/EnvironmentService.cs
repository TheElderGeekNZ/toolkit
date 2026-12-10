namespace Toolkit.Core;

public sealed class EnvironmentService
{
    private readonly IEnvironmentStore _store;

    public EnvironmentService(IEnvironmentStore store) => _store = store;

    public CoreResult<EnvSnapshot> Load()
    {
        try
        {
            return CoreResult<EnvSnapshot>.Success(Snapshot());
        }
        catch (Exception ex)
        {
            return CoreResult<EnvSnapshot>.Fail(ex.Message);
        }
    }

    public CoreResult<EnvSnapshot> SaveUser(string name, string value, string? previousName)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            return CoreResult<EnvSnapshot>.Fail("Enter a name.");
        if (trimmed.Contains('='))
            return CoreResult<EnvSnapshot>.Fail("A variable name cannot contain '='.");
        if (value.Length == 0)
            return CoreResult<EnvSnapshot>.Fail("Enter a value.");

        try
        {
            var user = _store.Read(EnvironmentVariableTarget.User);
            var writeKey = StoredKey(user, trimmed) ?? trimmed;
            _store.SetUser(writeKey, value);

            if (!string.IsNullOrEmpty(previousName)
                && !string.Equals(previousName, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                var current = _store.Read(EnvironmentVariableTarget.User);
                var oldKey = StoredKey(current, previousName);
                var newKey = StoredKey(current, trimmed) ?? writeKey;
                if (oldKey is not null && !string.Equals(oldKey, newKey, StringComparison.Ordinal))
                    _store.SetUser(oldKey, null);
            }

            return CoreResult<EnvSnapshot>.Success(Snapshot());
        }
        catch (Exception ex)
        {
            return CoreResult<EnvSnapshot>.Fail(ex.Message);
        }
    }

    public CoreResult<EnvSnapshot> DeleteUser(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            return CoreResult<EnvSnapshot>.Fail("Enter a name.");

        try
        {
            var user = _store.Read(EnvironmentVariableTarget.User);
            var key = StoredKey(user, trimmed);
            if (key is not null)
                _store.SetUser(key, null);
            return CoreResult<EnvSnapshot>.Success(Snapshot());
        }
        catch (Exception ex)
        {
            return CoreResult<EnvSnapshot>.Fail(ex.Message);
        }
    }

    public static IReadOnlyList<EnvVariable> Filter(IReadOnlyList<EnvVariable> variables, string query)
    {
        if (query.Length == 0)
            return variables;

        return variables.Where(variable =>
            variable.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || variable.Value.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private EnvSnapshot Snapshot()
    {
        return new EnvSnapshot(
            ToList(_store.Read(EnvironmentVariableTarget.User)),
            ToList(_store.Read(EnvironmentVariableTarget.Process)));
    }

    private static List<EnvVariable> ToList(IReadOnlyDictionary<string, string> source)
    {
        return source
            .Select(pair => new EnvVariable(pair.Key, pair.Value))
            .OrderBy(variable => variable.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string? StoredKey(IReadOnlyDictionary<string, string> source, string name)
    {
        foreach (var key in source.Keys)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                return key;
        }

        return null;
    }
}
