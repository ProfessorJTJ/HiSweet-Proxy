using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using WindivertDotnet;

namespace HiSweet_Proxy
{
    /// <summary>
    /// Redirects this machine's outbound TCP 80/443 to a local *transparent* proxy
    /// listening on 0.0.0.0:8888 (e.g. Titanium TransparentProxyEndPoint).
    ///
    /// Uses the "reflection" trick from WinDivert's streamdump sample:
    ///   client  L:cp -> S:443        becomes  S:cp -> L:8888   (injected INBOUND)
    ///   proxy   L:8888 -> S:cp       becomes  S:443 -> L:cp    (injected INBOUND)
    ///
    /// Changes vs. the previous version:
    ///  * The "is this SYN from our own process?" check now matches the FULL connection
    ///    (local port + remote IP + remote port) instead of just the local port. Windows
    ///    reuses the same ephemeral port for different destinations, so a port-only lookup
    ///    can attribute the proxy's upstream SYN to another process (or to a TIME_WAIT row
    ///    with PID 0), get it NAT'd, and bounce it back into the proxy itself.
    ///  * GetExtendedTcpTable is retried when the table grows between the size probe and
    ///    the real call (ERROR_INSUFFICIENT_BUFFER) instead of returning "unknown".
    ///  * NAT entries are aged out (FIN/FIN, RST, idle) instead of living forever.
    ///  * Per-packet exceptions no longer kill the capture thread.
    ///  * Every SYN decision is logged (set Verbose = false to silence).
    /// </summary>
    internal class TunnelTraffic
    {
        public static bool Verbose = false;

        private const ushort ProxyPort = 7777;
        private const long RstLingerMs = 10_000;
        private const long ClosedLingerMs = 120_000;        // like TIME_WAIT
        private const long IdleTimeoutMs = 60 * 60 * 1000;  // 1h without any packet
        private readonly int _selfPid = Environment.ProcessId;

        private sealed class NatEntry
        {
            public ushort OrigPort;     // 80 or 443
            public long LastSeen;       // Environment.TickCount64
            public long ExpireAt;       // 0 = alive
            public bool ClientFin;
            public bool ProxyFin;
        }

        // key = (remote server IP, client source port)
        private readonly ConcurrentDictionary<(IPAddress Remote, ushort Port), NatEntry> _nat = new();
        private long _nextSweep;

        public TunnelTraffic()
        {
            var t = new Thread(OutboundRunner) { IsBackground = true, Name = "WinDivert-Tunnel" };
            t.Start();
        }

        private void OutboundRunner()
        {
            // 'outbound' + '!loopback' so nothing is captured twice and our injected
            // (inbound) packets are never re-captured.
            string filter =
                "outbound and ip and tcp and !loopback and " +
                "(tcp.DstPort == 80 or tcp.DstPort == 443 or tcp.SrcPort == " + ProxyPort + ")";

            using var divert = new WinDivert(filter, WinDivertLayer.Network, 0, WinDivertFlag.None);
            using var packet = new WinDivertPacket();
            using var addr = new WinDivertAddress();

            while (true)
            {
                divert.Recv(packet, addr);
                if (packet.Length == 0) continue;

                try
                {
                    HandlePacket(divert, packet, addr);
                }
                catch (Exception ex)
                {
                    // Drop this one packet; TCP will retransmit. Never let the loop die.
                    Log("[tunnel] packet error: " + ex.Message);
                }
            }
        }

        private unsafe void HandlePacket(WinDivert divert, WinDivertPacket packet, WinDivertAddress addr)
        {
            var result = packet.GetParseResult();
            var ip = result.IPV4Header;
            var tcp = result.TcpHeader;

            if (ip == null || tcp == null)
            {
                divert.Send(packet, addr);
                return;
            }

            long now = Environment.TickCount64;
            if (now >= _nextSweep) Sweep(now);

            if (tcp->SrcPort == ProxyPort)
            {
                // ---- Reply from proxy: L:8888 -> S:cp  ==>  S:origPort -> L:cp ----
                var key = (ip->DstAddr, tcp->DstPort);
                if (!_nat.TryGetValue(key, out var entry))
                {
                    divert.Send(packet, addr);              // not ours, leave untouched
                    return;
                }

                Track(entry, tcp->Fin, tcp->Rst, fromClient: false, now);

                var local = ip->SrcAddr;
                var server = ip->DstAddr;
                ip->SrcAddr = server;
                ip->DstAddr = local;
                tcp->SrcPort = entry.OrigPort;
            }
            else
            {
                // ---- Client -> 80/443 ----
                var key = (ip->DstAddr, tcp->SrcPort);
                NatEntry? entry;

                if (tcp->Syn && !tcp->Ack)
                {
                    // New connection: tunnel it only if it provably belongs to ANOTHER process.
                    ushort srcPort = tcp->SrcPort;
                    ushort dstPort = tcp->DstPort;
                    var remote = ip->DstAddr;

                    bool tunnel = ShouldTunnel(srcPort, remote, dstPort, out int pid);
                    Log($"[tunnel] SYN :{srcPort} -> {remote}:{dstPort} owner={pid} => {(tunnel ? "TUNNEL" : "BYPASS")}");

                    if (!tunnel)
                    {
                        _nat.TryRemove(key, out _);         // drop any stale entry for this key
                        divert.Send(packet, addr);
                        return;
                    }

                    entry = new NatEntry { OrigPort = dstPort, LastSeen = now };
                    _nat[key] = entry;
                }
                else if (!_nat.TryGetValue(key, out entry))
                {
                    divert.Send(packet, addr);              // pre-existing / own connection
                    return;
                }

                Track(entry, tcp->Fin, tcp->Rst, fromClient: true, now);

                var client = ip->SrcAddr;
                var server = ip->DstAddr;
                ip->SrcAddr = server;
                ip->DstAddr = client;                       // = this machine's own IP
                tcp->DstPort = ProxyPort;
            }

            addr.Flags &= ~WinDivertAddressFlag.Outbound;   // inject as INBOUND
            packet.CalcChecksums(addr);
            divert.Send(packet, addr);
        }

        // ---- NAT entry lifetime -------------------------------------------------------

        private static void Track(NatEntry e, bool fin, bool rst, bool fromClient, long now)
        {
            e.LastSeen = now;

            if (fin)
            {
                if (fromClient) e.ClientFin = true;
                else e.ProxyFin = true;
            }

            if (rst) e.ExpireAt = now + RstLingerMs;
            else if (e.ClientFin && e.ProxyFin && e.ExpireAt == 0) e.ExpireAt = now + ClosedLingerMs;
        }

        private void Sweep(long now)
        {
            _nextSweep = now + 30_000;
            foreach (var kv in _nat)
            {
                var e = kv.Value;
                if ((e.ExpireAt != 0 && now >= e.ExpireAt) || now - e.LastSeen > IdleTimeoutMs)
                    _nat.TryRemove(kv.Key, out _);
            }
        }

        private static void Log(string s)
        {
            if (Verbose) Logger.WriteLog(s);
        }

        // ---- Who owns this SYN? -------------------------------------------------------

        /// <summary>
        /// True only if the connection was found in the TCP table AND belongs to another process.
        /// Our own upstream connections and anything we can't attribute are left alone (BYPASS),
        /// so the proxy can never be tunnelled into itself.
        /// </summary>
        private bool ShouldTunnel(ushort srcPort, IPAddress remote, ushort dstPort, out int pid)
        {
            pid = -1;

            if (Program.DisableTunnel || dstPort == 80 && !Program.tunnelHTTP)
                return false;

            byte[] remoteBytes = remote.GetAddressBytes();

            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (TryGetOwnerPid(srcPort, remoteBytes, dstPort, out pid))
                    return pid != _selfPid && IsHiSuite(pid);

                Thread.Sleep(5);    // row should exist before the SYN leaves; give it a moment
            }
            return false;
        }

        private bool IsHiSuite(int pid)
        {
            Process[] processes = Process.GetProcessesByName("HiSuite");
            if (processes.Length > 0)
            {
                if (processes[0].Id == pid)
                    return true;
            }

            processes = Process.GetProcessesByName("HonorSuite");
            if (processes.Length > 0)
            {
                if (processes[0].Id == pid)
                {
                    return true;
                }
            }

            return false;
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order,
                                                       int af, int tableClass, uint reserved);

        private const int AF_INET = 2;
        private const int TCP_TABLE_OWNER_PID_ALL = 5;
        private const uint ERROR_INSUFFICIENT_BUFFER = 122;
        private const int MIB_TCP_STATE_TIME_WAIT = 11;

        private static ushort SwapPort(int raw) =>
            (ushort)(((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF));

        /// <summary>
        /// Finds the row for (local port, remote IP, remote port) and returns its owning PID.
        /// MIB_TCPROW_OWNER_PID = 6 DWORDs: state, localAddr, localPort, remoteAddr, remotePort, pid.
        /// </summary>
        private static bool TryGetOwnerPid(ushort localPort, byte[] remoteAddr, ushort remotePort, out int pid)
        {
            pid = -1;
            int wantRemote = BitConverter.ToInt32(remoteAddr, 0);   // same in-memory byte order as the DWORD

            int size = 64 * 1024;
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    uint rc = GetExtendedTcpTable(buf, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);

                    if (rc == ERROR_INSUFFICIENT_BUFFER)
                    {
                        // Table grew between calls: 'size' now holds the needed size; add slack and retry.
                        size += 16 * 1024;
                        buf = Marshal.ReAllocHGlobal(buf, (IntPtr)size);
                        continue;
                    }
                    if (rc != 0) return false;

                    int count = Marshal.ReadInt32(buf);
                    IntPtr row = buf + 4;
                    for (int i = 0; i < count; i++, row += 24)
                    {
                        if (Marshal.ReadInt32(row, 0) == MIB_TCP_STATE_TIME_WAIT) continue;   // PID 0, stale
                        if (SwapPort(Marshal.ReadInt32(row, 8)) != localPort) continue;
                        if (Marshal.ReadInt32(row, 12) != wantRemote) continue;
                        if (SwapPort(Marshal.ReadInt32(row, 16)) != remotePort) continue;

                        pid = Marshal.ReadInt32(row, 20);
                        return true;
                    }
                    return false;
                }
                return false;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
    }
}