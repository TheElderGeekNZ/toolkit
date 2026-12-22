using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Toolkit.Core;

namespace Toolkit.App.Tools.Resources;

public sealed class WindowsResourceProbe : IResourceProbe
{
    public CoreResult<ResourceCounters> Read()
    {
        try
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user))
                return CoreResult<ResourceCounters>.Fail("The resource sample could not be read.");

            var memory = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (!GlobalMemoryStatusEx(ref memory))
                return CoreResult<ResourceCounters>.Fail("The resource sample could not be read.");

            var disk = ReadDiskBytes();
            if (disk is null)
                return CoreResult<ResourceCounters>.Fail("The resource sample could not be read.");

            return CoreResult<ResourceCounters>.Success(new ResourceCounters(
                FileTimeToLong(idle),
                FileTimeToLong(kernel),
                FileTimeToLong(user),
                (long)(memory.TotalPhys - memory.AvailPhys),
                (long)memory.TotalPhys,
                disk.Value,
                ReadNetworkBytes(),
                Stopwatch.GetTimestamp()));
        }
        catch (Exception)
        {
            return CoreResult<ResourceCounters>.Fail("The resource sample could not be read.");
        }
    }

    private static long? ReadDiskBytes()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out var query) != 0)
            return null;
        try
        {
            if (PdhAddEnglishCounter(query, @"\PhysicalDisk(_Total)\Disk Read Bytes/sec", IntPtr.Zero, out var read) != 0)
                return null;
            if (PdhAddEnglishCounter(query, @"\PhysicalDisk(_Total)\Disk Write Bytes/sec", IntPtr.Zero, out var write) != 0)
                return null;
            if (PdhCollectQueryData(query) != 0)
                return null;
            if (PdhGetRawCounterValue(read, out _, out var readRaw) != 0)
                return null;
            if (PdhGetRawCounterValue(write, out _, out var writeRaw) != 0)
                return null;
            return readRaw.FirstValue + writeRaw.FirstValue;
        }
        finally
        {
            PdhCloseQuery(query);
        }
    }

    private static long ReadNetworkBytes()
    {
        long total = 0;
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;
            try
            {
                var stats = nic.GetIPStatistics();
                total += stats.BytesReceived;
                total += stats.BytesSent;
            }
            catch (NetworkInformationException)
            {
            }
        }

        return total;
    }

    private static long FileTimeToLong(FileTime value) => ((long)value.High << 32) | value.Low;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhFileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhRawCounter
    {
        public uint CStatus;
        public PdhFileTime TimeStamp;
        public long FirstValue;
        public long SecondValue;
        public uint MultiCount;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetRawCounterValue(IntPtr counter, out uint counterType, out PdhRawCounter value);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
