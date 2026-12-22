using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using Toolkit.Core;

namespace Toolkit.App.Tools.Connections;

public sealed class WindowsConnectionSource : IConnectionSource
{
    public CoreResult<IReadOnlyList<ConnectionEntry>> List()
    {
        try
        {
            var names = new Dictionary<int, string>();
            var rows = new List<ConnectionEntry>();
            if (!ReadTcp4(rows, names) || !ReadTcp6(rows, names) || !ReadUdp4(rows, names) || !ReadUdp6(rows, names))
                return CoreResult<IReadOnlyList<ConnectionEntry>>.Fail("The connection list could not be read.");
            return CoreResult<IReadOnlyList<ConnectionEntry>>.Success(rows);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<ConnectionEntry>>.Fail("The connection list could not be read.");
        }
    }

    private static bool ReadTcp4(List<ConnectionEntry> rows, Dictionary<int, string> names)
    {
        if (!ReadTable(GetExtendedTcpTable, AfInet, TcpTableOwnerPidAll, out var buffer, out var size))
            return false;
        try
        {
            var count = Marshal.ReadInt32(buffer);
            var offset = 4;
            var rowSize = Marshal.SizeOf<TcpRow>();
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<TcpRow>(buffer + offset);
                rows.Add(new ConnectionEntry(
                    "TCP",
                    Name(row.OwningPid, names),
                    (int)row.OwningPid,
                    Endpoint4(row.LocalAddr, row.LocalPort),
                    Endpoint4(row.RemoteAddr, row.RemotePort),
                    State(row.State)));
                offset += rowSize;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool ReadTcp6(List<ConnectionEntry> rows, Dictionary<int, string> names)
    {
        if (!ReadTable(GetExtendedTcpTable, AfInet6, TcpTableOwnerPidAll, out var buffer, out var size))
            return false;
        try
        {
            var count = Marshal.ReadInt32(buffer);
            var offset = 4;
            var rowSize = Marshal.SizeOf<Tcp6Row>();
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<Tcp6Row>(buffer + offset);
                rows.Add(new ConnectionEntry(
                    "TCP",
                    Name(row.OwningPid, names),
                    (int)row.OwningPid,
                    Endpoint6(row.LocalAddr, row.LocalScopeId, row.LocalPort),
                    Endpoint6(row.RemoteAddr, row.RemoteScopeId, row.RemotePort),
                    State(row.State)));
                offset += rowSize;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool ReadUdp4(List<ConnectionEntry> rows, Dictionary<int, string> names)
    {
        if (!ReadTable(GetExtendedUdpTable, AfInet, UdpTableOwnerPid, out var buffer, out var size))
            return false;
        try
        {
            var count = Marshal.ReadInt32(buffer);
            var offset = 4;
            var rowSize = Marshal.SizeOf<UdpRow>();
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<UdpRow>(buffer + offset);
                rows.Add(new ConnectionEntry(
                    "UDP",
                    Name(row.OwningPid, names),
                    (int)row.OwningPid,
                    Endpoint4(row.LocalAddr, row.LocalPort),
                    "-",
                    "-"));
                offset += rowSize;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool ReadUdp6(List<ConnectionEntry> rows, Dictionary<int, string> names)
    {
        if (!ReadTable(GetExtendedUdpTable, AfInet6, UdpTableOwnerPid, out var buffer, out var size))
            return false;
        try
        {
            var count = Marshal.ReadInt32(buffer);
            var offset = 4;
            var rowSize = Marshal.SizeOf<Udp6Row>();
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<Udp6Row>(buffer + offset);
                rows.Add(new ConnectionEntry(
                    "UDP",
                    Name(row.OwningPid, names),
                    (int)row.OwningPid,
                    Endpoint6(row.LocalAddr, row.LocalScopeId, row.LocalPort),
                    "-",
                    "-"));
                offset += rowSize;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private delegate uint TableReader(IntPtr table, ref int size, bool order, int af, int tableClass, int reserved);

    private static bool ReadTable(TableReader read, int af, int tableClass, out IntPtr buffer, out int size)
    {
        buffer = IntPtr.Zero;
        size = 0;
        var result = read(IntPtr.Zero, ref size, true, af, tableClass, 0);
        if (result != ErrorInsufficientBuffer && result != 0)
            return false;
        if (size <= 0)
            size = 4;
        buffer = Marshal.AllocHGlobal(size);
        result = read(buffer, ref size, true, af, tableClass, 0);
        if (result == 0)
            return true;
        Marshal.FreeHGlobal(buffer);
        buffer = IntPtr.Zero;
        return false;
    }

    private static string Name(uint pid, Dictionary<int, string> names)
    {
        var id = (int)pid;
        if (names.TryGetValue(id, out var cached))
            return cached;
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(id);
            cached = process.ProcessName;
        }
        catch (Exception)
        {
            cached = "";
        }

        names[id] = cached;
        return cached;
    }

    private static string Endpoint4(uint address, uint port) =>
        new IPAddress(BitConverter.GetBytes(address)).ToString() + ":" + Port(port).ToString(CultureInfo.InvariantCulture);

    private static string Endpoint6(byte[] address, uint scopeId, uint port)
    {
        var ip = new IPAddress(address, scopeId);
        return "[" + ip + "]:" + Port(port).ToString(CultureInfo.InvariantCulture);
    }

    private static int Port(uint value) => ((int)value & 0xFF) << 8 | ((int)value >> 8) & 0xFF;

    private static string State(uint state) => state switch
    {
        1 => "CLOSED",
        2 => "LISTEN",
        3 => "SYN_SENT",
        4 => "SYN_RCVD",
        5 => "ESTABLISHED",
        6 => "FIN_WAIT1",
        7 => "FIN_WAIT2",
        8 => "CLOSE_WAIT",
        9 => "CLOSING",
        10 => "LAST_ACK",
        11 => "TIME_WAIT",
        12 => "DELETE_TCB",
        _ => state.ToString(CultureInfo.InvariantCulture)
    };

    private const int AfInet = 2;
    private const int AfInet6 = 23;
    private const int TcpTableOwnerPidAll = 5;
    private const int UdpTableOwnerPid = 1;
    private const uint ErrorInsufficientBuffer = 122;

    [StructLayout(LayoutKind.Sequential)]
    private struct TcpRow
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Tcp6Row
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] LocalAddr;
        public uint LocalScopeId;
        public uint LocalPort;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] RemoteAddr;
        public uint RemoteScopeId;
        public uint RemotePort;
        public uint State;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UdpRow
    {
        public uint LocalAddr;
        public uint LocalPort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Udp6Row
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] LocalAddr;
        public uint LocalScopeId;
        public uint LocalPort;
        public uint OwningPid;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int af, int tableClass, int reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedUdpTable(IntPtr table, ref int size, bool order, int af, int tableClass, int reserved);
}
