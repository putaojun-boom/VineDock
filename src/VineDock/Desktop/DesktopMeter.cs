using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Threading;

namespace VineDock
{
    // Diff each adapter separately. A newly attached adapter may already have gigabytes of traffic.
    sealed class RateHistory
    {
        internal struct Bytes
        {
            public readonly long Rx, Tx;
            public Bytes(long rx, long tx) { Rx = rx; Tx = tx; }
        }
        Dictionary<string, Bytes> previous;
        double last;
        internal Bytes Push(Dictionary<string, Bytes> current, double seconds)
        {
            double dt = seconds - last;
            double rx = 0, tx = 0;
            if (previous != null && dt > 0 && dt <= 10)
            {
                foreach (var pair in current)
                {
                    Bytes old;
                    if (!previous.TryGetValue(pair.Key, out old)) continue;
                    Bytes value = pair.Value;
                    if (value.Rx >= old.Rx && old.Rx >= 0) rx += value.Rx - old.Rx;
                    if (value.Tx >= old.Tx && old.Tx >= 0) tx += value.Tx - old.Tx;
                }
            }
            previous = current;
            last = seconds;
            return dt > 0 ? new Bytes((long)(rx / dt), (long)(tx / dt)) : new Bytes();
        }
    }

    // Dock and top bar share a single background sampler and an immutable published view.
    static class DesktopMeter
    {
        internal const int Link = 1, Rates = 2, Disk = 4;
        internal sealed class View
        {
            public readonly NetKind Connection;
            public readonly int Used;
            public readonly RateHistory.Bytes Speed;
            public View(NetKind connection, int used, RateHistory.Bytes speed)
            { Connection = connection; Used = used; Speed = speed; }
        }

        static readonly object gate = new object();
        static volatile View current = new View(NetKind.None, 0, new RateHistory.Bytes());
        public static View Current { get { return current; } }
        static int generation, pending, valid, linkAt, diskAt, ratesAt;
        static bool running;

        // These fields are only accessed by the single sampling worker.
        static int workerGeneration = -1;
        static NetworkInterface[] interfaces;
        static RateHistory history;

        internal static int Due(int wanted, int available, int now, int link, int disk, int rates)
        {
            if ((wanted & Rates) != 0) wanted |= Link;
            if ((available & Link) != 0 && unchecked((uint)(now - link)) < 5000) wanted &= ~Link;
            if ((available & Disk) != 0 && unchecked((uint)(now - disk)) < 5000) wanted &= ~Disk;
            if ((available & Rates) != 0 && unchecked((uint)(now - rates)) < 440) wanted &= ~Rates;
            return wanted;
        }

        internal static void Reset()
        {
            lock (gate)
            {
                generation++;
                pending = valid = 0;
                current = new View(current.Connection, current.Used, new RateHistory.Bytes());
            }
        }

        internal static void Request(int wanted)
        {
            if (wanted == 0 || GameMode.On) return;
            lock (gate)
            {
                if (GameMode.On) return;
                pending |= Due(wanted, valid, Environment.TickCount, linkAt, diskAt, ratesAt);
                if (pending == 0 || running) return;
                running = true;
                try { if (!ThreadPool.QueueUserWorkItem(Sample)) running = false; }
                catch { running = false; }
            }
        }

        static void Sample(object ignored)
        {
            while (true)
            {
                int token, mask;
                View snapshot;
                lock (gate)
                {
                    mask = Due(pending, valid, Environment.TickCount, linkAt, diskAt, ratesAt);
                    pending = 0;
                    if (mask == 0 || GameMode.On) { running = false; return; }
                    token = generation;
                    snapshot = current;
                }
                if (workerGeneration != token)
                {
                    interfaces = null;
                    history = new RateHistory();
                    workerGeneration = token;
                }
                NetKind kind = snapshot.Connection;
                int used = snapshot.Used;
                var speed = snapshot.Speed;
                if ((mask & Link) != 0)
                {
                    try
                    {
                        interfaces = NetworkInterface.GetAllNetworkInterfaces();
                        kind = LinkKind(interfaces);
                    }
                    catch { interfaces = null; kind = NetKind.None; }
                }
                if ((mask & Rates) != 0 && !GameMode.On)
                {
                    try { speed = ReadRates(); }
                    catch { speed = new RateHistory.Bytes(); history = new RateHistory(); }
                }
                if ((mask & Disk) != 0 && !GameMode.On)
                {
                    try
                    {
                        var d = new System.IO.DriveInfo(System.IO.Path.GetPathRoot(Environment.SystemDirectory));
                        long total = d.TotalSize;
                        if (total > 0) used = (int)Math.Round(100.0 * (total - d.AvailableFreeSpace) / total);
                    }
                    catch { }
                }
                lock (gate)
                {
                    if (token != generation || GameMode.On) continue;
                    current = new View(kind, used, speed);
                    int now = Environment.TickCount;
                    if ((mask & Link) != 0) linkAt = now;
                    if ((mask & Disk) != 0) diskAt = now;
                    if ((mask & Rates) != 0) ratesAt = now;
                    valid |= mask;
                }
            }
        }

        static NetKind LinkKind(NetworkInterface[] adapters)
        {
            NetKind kind = NetKind.None;
            foreach (var ni in adapters)
            {
                try
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) return NetKind.Wifi;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet && ni.GetIPProperties().GatewayAddresses.Count > 0)
                        kind = NetKind.Ethernet;
                }
                catch { }
            }
            return kind;
        }

        static RateHistory.Bytes ReadRates()
        {
            var counters = new Dictionary<string, RateHistory.Bytes>(StringComparer.OrdinalIgnoreCase);
            if (interfaces != null)
                foreach (var ni in interfaces)
                {
                    if (GameMode.On) break;
                    try
                    {
                        if (ni.OperationalStatus != OperationalStatus.Up ||
                            ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                            ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                        var stats = ni.GetIPv4Statistics();
                        counters[ni.Id] = new RateHistory.Bytes(stats.BytesReceived, stats.BytesSent);
                    }
                    catch { } // A disappearing adapter must not suppress readings for the others.
                }
            return history.Push(counters, Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        }
    }
}
