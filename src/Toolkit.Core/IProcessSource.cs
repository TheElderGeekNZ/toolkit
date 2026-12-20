namespace Toolkit.Core;

public interface IProcessSource
{
    CoreResult<IReadOnlyList<ProcessEntry>> List();
    CoreResult<bool> End(int pid);
}
