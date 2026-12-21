using Toolkit.Core;

namespace Toolkit.App.Tools.Process;

public sealed class WindowsProcessSource : IProcessSource
{
    public CoreResult<IReadOnlyList<ProcessEntry>> List()
    {
        System.Diagnostics.Process[] processes;
        try
        {
            processes = System.Diagnostics.Process.GetProcesses();
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<ProcessEntry>>.Fail("The process list could not be read.");
        }

        var rows = new List<ProcessEntry>();
        foreach (var process in processes)
        {
            try
            {
                rows.Add(new ProcessEntry(process.ProcessName, process.Id, process.WorkingSet64));
            }
            catch (Exception)
            {
            }
            finally
            {
                process.Dispose();
            }
        }

        return CoreResult<IReadOnlyList<ProcessEntry>>.Success(rows);
    }

    public CoreResult<bool> End(int pid)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            process.Kill();
            return CoreResult<bool>.Success(true);
        }
        catch (Exception)
        {
            return CoreResult<bool>.Fail("The process could not be ended.");
        }
    }
}
