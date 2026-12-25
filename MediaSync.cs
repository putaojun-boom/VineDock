using System;
using System.Collections.Generic;
using System.Linq;

namespace VineDock
{
    // One immutable view of the media state for an entire paint frame. The icon, time,
    // progress bar and lyrics read the same snapshot so they cannot disagree because a
    // poll arrived or a stopwatch moved between two drawing calls.
    sealed class MediaSnapshot
    {
        internal string PlayerInstance, TrackId, Source;
        internal double Position, Duration, Rate;
        internal bool Playing, HasMedia, CanSeek, CanCalibrate, IsEstimate, HasTimeline;
        internal MusicAction Actions;
        internal long SampleTicks, TimelineTicks, CapturedTicks;

        internal static MediaSnapshot Capture(MediaInfo m, double position, double duration, bool playing, double rate)
        {
            var f = new MediaSnapshot { CapturedTicks = DateTime.UtcNow.Ticks };
            if (m == null) return f;
            f.HasMedia = !string.IsNullOrEmpty(m.Title);
            f.PlayerInstance = m.PlayerInstance;
            f.TrackId = m.TrackId;
            f.Source = m.Source ?? "";
            f.Position = position;
            f.Duration = duration;
            f.Playing = playing;
            f.Rate = rate > 0 ? rate : 1;
            f.Actions = m.Actions;
            f.SampleTicks = m.SampleTicks;
            f.TimelineTicks = m.TimelineTicks;
            f.HasTimeline = m.HasTimeline;
            f.IsEstimate = m.IsEstimate;
            f.CanSeek = f.HasMedia && m.CanSeek && duration > 0 && m.Session != null &&
                        !string.Equals(m.Source, "抖音", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(m.Source, "douyin", StringComparison.OrdinalIgnoreCase);
            f.CanCalibrate = f.HasMedia && f.IsEstimate && duration > 0;
            if (f.Position < 0) f.Position = 0;
            if (f.Duration > 0 && f.Position > f.Duration) f.Position = f.Duration;
            return f;
        }

        internal double Fraction
        {
            get { return HasMedia && Duration > 0 ? Math.Max(0, Math.Min(1, Position / Duration)) : 0; }
        }

        internal string TimeLabel
        {
            get
            {
                if (!HasMedia || (Duration <= 0 && !IsEstimate)) return "--:--";
                int s = Math.Max(0, (int)Math.Floor(Position));
                return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
            }
        }
    }

    // Pure rules shared by the island and the deterministic sync simulation.
    static class MediaSyncRules
    {
        internal static bool SameTrack(MediaSnapshot a, MediaSnapshot b)
        {
            return a != null && b != null && a.HasMedia && b.HasMedia &&
                a.TrackId == b.TrackId && a.PlayerInstance == b.PlayerInstance;
        }

        // A late callback may only touch the UI when it belongs to the current request, the
        // current track and the current player instance.
        internal static bool AcceptCallback(int requestSerial, int currentSerial, string requestTrack, string requestPlayer,
            string currentTrack, string currentPlayer)
        {
            return requestSerial == currentSerial &&
                !string.IsNullOrEmpty(requestTrack) && requestTrack == currentTrack &&
                !string.IsNullOrEmpty(requestPlayer) && requestPlayer == currentPlayer;
        }

        internal static double P95(IEnumerable<double> samples)
        {
            var list = samples == null ? new List<double>() : samples.Where(v => !double.IsNaN(v) && !double.IsInfinity(v)).OrderBy(v => v).ToList();
            if (list.Count == 0) return 0;
            int index = (int)Math.Ceiling(list.Count * 0.95) - 1;
            return list[Math.Max(0, Math.Min(list.Count - 1, index))];
        }

        // For a truthful lyric source the visible line is the last line whose timestamp is
        // not after the frame position. This is the same lookup used by the painter.
        internal static int LineAt(IList<double> starts, double position)
        {
            if (starts == null || starts.Count == 0) return -1;
            int lo = 0, hi = starts.Count - 1, answer = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (starts[mid] <= position + 0.0001) { answer = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return answer;
        }

        // Exact simulated source: jitter is the polling delta, never a guessed interpolation.
        // The wrap error is how long after the real line start the first frame showing that
        // line is painted. Frame intervals stay at or below 150 ms for the exact source.
        internal static List<double> SimulateLyricWrapErrors(IList<double> lineStarts, IList<double> frameTimes)
        {
            var errors = new List<double>();
            if (lineStarts == null || lineStarts.Count == 0) return errors;
            var seen = new HashSet<int>();
            foreach (double t in frameTimes)
            {
                int line = LineAt(lineStarts, t);
                if (line < 0 || !seen.Add(line)) continue;
                errors.Add(Math.Max(0, t - lineStarts[line]) * 1000.0);
            }
            return errors;
        }
    }
}