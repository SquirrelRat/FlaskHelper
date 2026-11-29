using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace FlaskHelper;

public sealed class TcpRow
{
    public uint LocalAddressRaw { get; init; }
    public uint LocalPortRaw { get; init; }
    public uint RemoteAddressRaw { get; init; }
    public uint RemotePortRaw { get; init; }
    public uint State { get; init; }
    public uint OwningPid { get; init; }

    public string RemoteAddress => Quad(RemoteAddressRaw);
    public string LocalAddress => Quad(LocalAddressRaw);
    public string RemoteText => RemoteAddress + ":" + Port(RemotePortRaw);
    public string LocalText => LocalAddress + ":" + Port(LocalPortRaw);

    /// <summary>Dotted quad, so the logged row is readable instead of a raw dword.</summary>
    public static string Quad(uint address)
        => (address & 0xFF) + "." + ((address >> 8) & 0xFF) + "." + ((address >> 16) & 0xFF) + "." + ((address >> 24) & 0xFF);

    public override string ToString()
        => "pid " + OwningPid + " " + LocalText + " -> " + RemoteText + " state " + State;

    public static uint Port(uint dword) => ((dword & 0xFF) << 8) | ((dword >> 8) & 0xFF);
}

public static class NetLogout
{
    private const int AfInet = 2;
    private const int TcpTableOwnerPidAll = 5;
    private const uint StateEstablished = 5;
    private const uint StateDeleteTcb = 12;
    private const int NotEnoughBuffer = 122;

    /// <summary>Row as the table reports it: state, local pair, remote pair, owning pid.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct TcpRowWithOwner
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    /// <summary>Row as SetTcpEntry expects it: the same fields without the pid.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRow
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int ipVersion, int tableClass, uint reserved = 0);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern int SetTcpEntry(IntPtr row);

    private static readonly Lazy<bool> Elevated = new(() =>
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    });

    public static bool IsElevated => Elevated.Value;

    public static List<TcpRow> EstablishedFor(int pid)
    {
        var rows = new List<TcpRow>();
        var size = 0;
        var result = GetExtendedTcpTable(IntPtr.Zero, ref size, false, AfInet, TcpTableOwnerPidAll);
        if (result != NotEnoughBuffer && result != 0)
            return rows;

        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            result = GetExtendedTcpTable(buffer, ref size, false, AfInet, TcpTableOwnerPidAll);

            // The table can grow between the sizing call and the read; ask once more before giving up.
            if (result == NotEnoughBuffer)
            {
                Marshal.FreeHGlobal(buffer);
                buffer = Marshal.AllocHGlobal(size);
                result = GetExtendedTcpTable(buffer, ref size, false, AfInet, TcpTableOwnerPidAll);
            }

            if (result != 0)
                return rows;

            var count = Marshal.ReadInt32(buffer);
            var rowSize = Marshal.SizeOf<TcpRowWithOwner>();
            var pointer = IntPtr.Add(buffer, 4);

            for (var i = 0; i < count; i++)
            {
                var native = Marshal.PtrToStructure<TcpRowWithOwner>(pointer);
                pointer = IntPtr.Add(pointer, rowSize);

                if (native.OwningPid != pid || native.State != StateEstablished || native.RemoteAddr == 0)
                    continue;

                rows.Add(new TcpRow
                {
                    LocalAddressRaw = native.LocalAddr,
                    LocalPortRaw = native.LocalPort,
                    RemoteAddressRaw = native.RemoteAddr,
                    RemotePortRaw = native.RemotePort,
                    State = native.State,
                    OwningPid = native.OwningPid
                });
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return rows;
    }

    /// <summary>
    /// Drops the game's connection. The row is replayed exactly as the table reported it - only the
    /// state changes - because SetTcpEntry matches on the stored addresses and ports, not on decoded ones.
    /// </summary>
    public static int Kill(int pid, out List<TcpRow> rows, out string error)
    {
        rows = EstablishedFor(pid);
        error = null;
        if (rows.Count == 0)
        {
            error = "no IPv4 established connection found for the game process (the table may have changed; try again)";
            return 0;
        }

        var rowSize = Marshal.SizeOf<MibTcpRow>();
        var killed = 0;

        foreach (var row in rows)
        {
            var native = new MibTcpRow
            {
                State = StateDeleteTcb,
                LocalAddr = row.LocalAddressRaw,
                LocalPort = row.LocalPortRaw,
                RemoteAddr = row.RemoteAddressRaw,
                RemotePort = row.RemotePortRaw
            };

            var pointer = Marshal.AllocHGlobal(rowSize);
            try
            {
                Marshal.StructureToPtr(native, pointer, false);
                var result = SetTcpEntry(pointer);
                if (result == 0)
                {
                    killed++;
                    continue;
                }

                error = "SetTcpEntry on " + row.RemoteText + " returned " + result;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        return killed;
    }
}
