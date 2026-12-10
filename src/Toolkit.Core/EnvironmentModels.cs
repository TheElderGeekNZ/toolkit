namespace Toolkit.Core;

public interface IEnvironmentStore
{
    IReadOnlyDictionary<string, string> Read(EnvironmentVariableTarget target);
    void SetUser(string name, string? value);
}

public sealed record EnvVariable(string Name, string Value);

public sealed record EnvSnapshot(IReadOnlyList<EnvVariable> User, IReadOnlyList<EnvVariable> Process);
