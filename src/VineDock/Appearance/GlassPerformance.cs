// Runtime guard for the liquid-glass material.
//
// GDI+ has no reliable "GPU busy" signal that is cheap enough to read on every
// frame, so the guard combines two independent signals:
//   1. the measured cost of a full panel paint (UI thread), and
//   2. an optional background sample of the Windows "GPU Engine" 3D counters.
// Either one can put the material into the static-frost fallback. Recovery is
// deliberately slow so a single quiet frame does not make the panel flicker
// between materials.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace VineDock
{
    static class GlassPerf
    {
        static readonly bool auto = ReadAuto();
        static readonly object gate = new object();

        static double emaMs;
        static int highFrames;
        static int lowFrames;
        static volatile bool degraded;
        static volatile int version;
        static volatile float gpu3D;
        static int gpuHigh;
        static int gpuLow;
        static int started;

        static bool ReadAuto()
        {
            try
            {
                string v = SetCfg.Get("glass-perf");
                return !string.Equals(v, "off", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(v, "0", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
            }
            catch { return true; }
        }

        public static bool Degraded { get { return degraded || Appearance.FrameLimit == 30 || GameMode.On; } }
        public static int Version { get { return version; } }
        public static double FrameMs { get { return emaMs; } }
        public static float GpuLoad { get { return gpu3D; } }
        public static bool Auto { get { return auto; } }

        // Called once after a complete panel render, never once per card. A tile grid
        // that costs 6 ms per card would otherwise look like one 60 ms panel.
        public static void ReportFrame(double ms)
        {
            if (!auto || ms <= 0 || ms > 500) return;
            lock (gate)
            {
                emaMs = emaMs <= 0 ? ms : emaMs * 0.90 + ms * 0.10;

                // Count consecutive genuinely slow paints, not an EMA that is still
                // carrying the one-time lens build. The old EMA test degraded a panel
                // on its very first open because the cached refraction cost ~100 ms
                // once, then every later frame was cheap.
                if (ms > 30.0) highFrames++;
                else highFrames = 0;

                if (degraded)
                {
                    bool light = emaMs < 18.0 && (gpu3D <= 0f || gpu3D < 55f);
                    if (light) lowFrames++;
                    else lowFrames = 0;
                    if (lowFrames >= 150) SetDegraded(false);
                }
                else if (highFrames >= 12 || (gpu3D >= 92f && emaMs > 18.0))
                {
                    SetDegraded(true);
                }
            }
            EnsureProbe();
        }

        static void SetDegraded(bool value)
        {
            if (degraded == value) return;
            degraded = value;
            version++;
            highFrames = 0;
            lowFrames = 0;
            if (value) { try { LiquidGlass.ClearCaches(); } catch { } }
        }

        // Optional, best-effort probe. Some drivers expose no GPU Engine counters;
        // in that case this silently does nothing and the paint-time guard is used.
        static void EnsureProbe()
        {
            if (!auto || Interlocked.Exchange(ref started, 1) != 0) return;
            try
            {
                GameMode.Changed += SyncProbe;
                SyncProbe();
                var t = new Thread(ProbeLoop) { IsBackground = true, Name = "glass-perf-gpu" };
                t.Start();
            }
            catch { }
        }

        static readonly ManualResetEvent probeReady = new ManualResetEvent(false);
        static void SyncProbe()
        {
            if (GameMode.On) probeReady.Reset(); else probeReady.Set();
        }

        static void ProbeLoop()
        {
            while (true)
            {
                try
                {
                    probeReady.WaitOne();
                    if (GameMode.On) continue;
                    float load = ReadGpu3D();
                    if (load >= 0f)
                    {
                        gpu3D = load;
                        if (load >= 92f) gpuHigh++; else gpuHigh = 0;
                        if (load <= 45f) gpuLow++; else gpuLow = 0;
                        if (!degraded && gpuHigh >= 2 && emaMs > 18.0)
                        {
                            lock (gate) { if (!degraded) SetDegraded(true); }
                        }
                        else if (degraded && gpuLow >= 4 && emaMs < 18.0)
                        {
                            lock (gate) { if (degraded) SetDegraded(false); }
                        }
                    }
                }
                catch { }
                // A game owns the screen: the glass panels are not on it, so there is nothing to measure and no
                // reason to spend the player's CPU on the GPU counters.
                Thread.Sleep(3000);
            }
        }

        // Counters are kept per engine instance and reused: building a PerformanceCounter walks the
        // whole PDH instance tree, and the old code built one for every GPU engine on every probe
        // (dozens of them, every 3 s) which alone cost a few percent of one core while idle.
        static readonly Dictionary<string, PerformanceCounter> gpuCounters = new Dictionary<string, PerformanceCounter>(StringComparer.OrdinalIgnoreCase);

        static float ReadGpu3D()
        {
            try
            {
                var cat = new PerformanceCounterCategory("GPU Engine");
                string[] names = cat.GetInstanceNames();
                if (names == null || names.Length == 0) return -1f;
                float sum = 0f;
                int n = 0;
                var alive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string name in names)
                {
                    if (GameMode.On) return -1f;
                    if (name == null || name.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    alive.Add(name);
                    PerformanceCounter pc;
                    lock (gpuCounters)
                    {
                        if (!gpuCounters.TryGetValue(name, out pc)) { pc = new PerformanceCounter("GPU Engine", "Utilization Percentage", name, true); gpuCounters[name] = pc; }
                    }
                    try
                    {
                        float v = pc.NextValue();
                        if (v >= 0f && v <= 100f) { sum += v; n++; }
                    }
                    catch
                    {
                        lock (gpuCounters) { gpuCounters.Remove(name); }
                        try { pc.Dispose(); } catch { }
                    }
                }
                // Engines that disappeared with a game/app exit must not stay referenced forever.
                var dead = new List<string>();
                lock (gpuCounters) { foreach (string s in gpuCounters.Keys) if (!alive.Contains(s)) dead.Add(s); }
                foreach (string s in dead)
                {
                    PerformanceCounter pc;
                    lock (gpuCounters) { if (gpuCounters.TryGetValue(s, out pc)) gpuCounters.Remove(s); else pc = null; }
                    if (pc != null) { try { pc.Dispose(); } catch { } }
                }
                return n == 0 ? -1f : Math.Min(100f, sum);
            }
            catch { return -1f; }
        }
    }
}
