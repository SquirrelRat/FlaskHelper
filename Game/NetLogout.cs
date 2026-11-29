using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace FlaskHelper;

public sealed class TcpRow
{
    public uint LocalPort { get; init; }
    public uint RemoteAddress { get; init; }
    public uint RemotePort { get; init; }
    public uint State { get; init; }
    public uint OwningPid { get; init; }

    public override string ToString()
        => "pid " + OwningPid + " local:" + LocalPort + " -> " + RemoteAddress + ":" + RemotePort + " state " + State;
}

public static class NetLogout
{
    private const int AfInet = 2;
    private const int TcpTableOwnerPidAll = 5; // MIB_TCPTABLE_OWNER_PID_ALL
    private const uint StateEstablished = 5;
    private const uint StateDeleteTcb = 12;
    private const int NotEnoughBuffer = 122;

    [StructLayout(LayoutKind.Sequential)]
    private struct TcpRowNative
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int ipVersion, int tableClass, uint reserved = 0);

    [DllImport("iphlpapi.dll")]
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
            if (result != 0)
                return rows;

            var count = Marshal.ReadInt32(buffer);
            var rowSize = Marshal.SizeOf<TcpRowNative>();
            var pointer = IntPtr.Add(buffer, 4);

            for (var i = 0; i < count; i++)
            {
                var native = Marshal.PtrToStructure<TcpRowNative>(pointer);
                pointer = IntPtr.Add(pointer, rowSize);

                if (native.OwningPid != pid || native.State != StateEstablished || native.RemoteAddr == 0)
                    continue;

                rows.Add(new TcpRow
                {
                    LocalPort = Port(native.LocalPort),
                    RemoteAddress = native.RemoteAddr,
                    RemotePort = Port(native.RemotePort),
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

    public static int Kill(int pid, out List<TcpRow> killed)
    {
        killed = EstablishedFor(pid);
        if (killed.Count == 0)
            return 0;

        var rowSize = Marshal.SizeOf<TcpRowNative>();
        var hit = 0;

        foreach (var row in killed)
        {
            var native = new TcpRowNative
            {
                State = StateDeleteTcb,
                LocalAddr = 0,
                LocalPort = 0,
                RemoteAddr = row.RemoteAddress,
                RemotePort = row.RemotePort,
                OwningPid = row.OwningPid
            };

            // SetTcpEntry only needs the remote pair to identify the connection.
            var pointer = Marshal.AllocHGlobal(rowSize);
            try
            {
                Marshal.StructureToPtr(native, pointer, false);
                if (SetTcpEntry(pointer) == 0)
                    hit++;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        return hit;
    }

    private static uint Port(uint dword) => ((dword & 0xFF) << 8) | ((dword >> 8) & 0xFF);
}
