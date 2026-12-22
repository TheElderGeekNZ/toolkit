namespace Toolkit.Core;

public interface IConnectionSource
{
    CoreResult<IReadOnlyList<ConnectionEntry>> List();
}