using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Performance
{
    internal sealed class ArenaStressMetrics
    {
        private readonly int target;
        private readonly bool sharedReverse;
        private readonly int frameLimit;
        private readonly int seed;
        private readonly double initializedAt;
        private readonly List<FrameSample> frames;
        private readonly List<float> pathDelaysMs;
        private readonly List<float> sharedBuildDelaysMs = new(32);

        private double spawnSeconds = -1d;
        private double sampleStartedAt = -1d;
        private bool sampling;
        private int pendingPaths;
        private int pendingPathsAtStart;
        private int peakPendingPaths;
        private int pathsRequested;
        private int pathsCompleted;
        private int pathsFailed;
        private int pathsCanceled;
        private int unmatchedPathEvents;
        private ProfilerRecorder gcRecorder;
        private string reportPath;

        public ArenaStressMetrics(int target, bool limitedRepath, int frameLimit, int seed)
        {
            this.target = target;
            sharedReverse = limitedRepath;
            this.frameLimit = frameLimit;
            this.seed = seed;
            initializedAt = Time.realtimeSinceStartupAsDouble;

            int expectedFrameRate = frameLimit > 0 ? Math.Min(frameLimit, 240) : 120;
            frames = new List<FrameSample>(expectedFrameRate * 30);
            pathDelaysMs = new List<float>(Math.Min(Math.Max(target, 1), 1000) * 32);
        }

        public void ReachTarget()
        {
            if (spawnSeconds < 0d)
                spawnSeconds = Time.realtimeSinceStartupAsDouble - initializedAt;
        }

        public void BeginSample()
        {
            if (sampling)
                return;

            frames.Clear();
            pathDelaysMs.Clear();
            sharedBuildDelaysMs.Clear();
            pathsRequested = pathsCompleted = pathsFailed = pathsCanceled = unmatchedPathEvents = 0;

            // 预热期间提交的请求仍可能在采样中回调，所以待处理数量不清零。
            pendingPathsAtStart = pendingPaths;
            peakPendingPaths = pendingPaths;
            gcRecorder = StartGcRecorder();
            sampleStartedAt = Time.realtimeSinceStartupAsDouble;
            sampling = true;
        }

        public void RequestPath()
        {
            pendingPaths++;
            if (!sampling)
                return;

            pathsRequested++;
            peakPendingPaths = Math.Max(peakPendingPaths, pendingPaths);
        }

        public void FinishPath(double seconds, bool success)
        {
            if (!ResolvePendingPath() || !sampling)
                return;

            pathsCompleted++;
            if (!success)
                pathsFailed++;

            RecordDelay(pathDelaysMs, seconds);
        }

        public void CancelPath()
        {
            if (ResolvePendingPath() && sampling)
                pathsCanceled++;
        }

        public void RecordSharedBuild(double seconds)
        {
            if (sampling)
                RecordDelay(sharedBuildDelaysMs, seconds);
        }

        private static void RecordDelay(List<float> samples, double seconds)
        {
            double milliseconds = seconds * 1000d;
            if (milliseconds >= 0d && milliseconds <= float.MaxValue)
                samples.Add((float)milliseconds);
        }

        private bool ResolvePendingPath()
        {
            if (pendingPaths > 0)
            {
                pendingPaths--;
                return true;
            }

            if (sampling)
                unmatchedPathEvents++;
            return false;
        }

        public void RecordFrame(float seconds, int alive, int chasing, int attacking, int participated)
        {
            if (!sampling || !(seconds > 0f && seconds < float.PositiveInfinity))
                return;

            long gcBytes = gcRecorder.Valid && gcRecorder.Count > 0 ? gcRecorder.LastValue : -1L;
            frames.Add(new FrameSample(seconds, alive, chasing, attacking, participated, gcBytes));
        }

        public string WriteReport(int meleeAttacks, int rangedShots, int playerHits)
        {
            if (reportPath != null)
                return reportPath;

            double sampleWallSeconds = sampleStartedAt < 0d ? 0d
                : Time.realtimeSinceStartupAsDouble - sampleStartedAt;
            Dispose();

            string directory = Path.Combine(Application.persistentDataPath, "StressReports");
            Directory.CreateDirectory(directory);
            string strategy = sharedReverse ? "shared_reverse" : "per_enemy_astar";
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            string suffix = Guid.NewGuid().ToString("N").Substring(0, 8);
            string path = Path.Combine(directory, $"arena_{target}_{strategy}_{stamp}_{suffix}.csv");

            using (var writer = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                writer.WriteLine("record,key,value,frame,frame_ms,alive,chasing,attacking,participated,gc_bytes");
                WriteConditions(writer, strategy);
                WriteFrameSummary(writer, sampleWallSeconds);
                WritePathSummary(writer);
                WriteValue(writer, "summary", "melee_attacks", meleeAttacks);
                WriteValue(writer, "summary", "ranged_shots", rangedShots);
                WriteValue(writer, "summary", "player_hits", playerHits);
                WriteFrames(writer);
            }

            reportPath = path;
            return reportPath;
        }

        public void Dispose()
        {
            sampling = false;
            if (gcRecorder.Valid)
                gcRecorder.Dispose();

            gcRecorder = default;
        }

        private static ProfilerRecorder StartGcRecorder()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (ProfilerRecorderHandle handle in handles)
            {
                if (ProfilerRecorderHandle.GetDescription(handle).Name == "GC Allocated In Frame")
                {
                    return new ProfilerRecorder(handle, 1,
                        ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately);
                }
            }

            return default;
        }

        private void WriteConditions(StreamWriter writer, string strategy)
        {
            WriteValue(writer, "meta", "scene", SceneManager.GetActiveScene().name);
            WriteValue(writer, "meta", "unity_version", Application.unityVersion);
            WriteValue(writer, "meta", "application_version", Application.version);
            WriteValue(writer, "meta", "development_build", Debug.isDebugBuild);
            WriteValue(writer, "meta", "os", SystemInfo.operatingSystem);
            WriteValue(writer, "meta", "cpu", SystemInfo.processorType);
            WriteValue(writer, "meta", "logical_cpu_count", SystemInfo.processorCount);
            WriteValue(writer, "meta", "ram_mb", SystemInfo.systemMemorySize);
            WriteValue(writer, "meta", "gpu", SystemInfo.graphicsDeviceName);
            WriteValue(writer, "meta", "graphics_api", SystemInfo.graphicsDeviceType);
            WriteValue(writer, "meta", "vram_mb", SystemInfo.graphicsMemorySize);
            WriteValue(writer, "meta", "resolution", $"{Screen.width}x{Screen.height}");
            WriteValue(writer, "meta", "quality", QualitySettings.names[QualitySettings.GetQualityLevel()]);
            WriteValue(writer, "meta", "vsync_count", QualitySettings.vSyncCount);
            WriteValue(writer, "meta", "fixed_delta_seconds", Time.fixedDeltaTime);
            WriteValue(writer, "meta", "configured_frame_limit", frameLimit);
            WriteValue(writer, "meta", "application_target_frame_rate", Application.targetFrameRate);
            WriteValue(writer, "meta", "target_enemies", target);
            WriteValue(writer, "meta", "seed", seed);
            WriteValue(writer, "meta", "path_strategy", strategy);
            WriteValue(writer, "meta", "percentile_method", "nearest_rank");
            WriteValue(writer, "meta", "frame_scope", "stable gameplay frames supplied by the runner");
            WriteValue(writer, "meta", "participated_scope", "cumulative participation supplied by the runner");
            WriteValue(writer, "meta", "path_scope", sharedReverse
                ? "route requests and deliveries observed during sample; completions include failed deliveries"
                : "A* requests and callbacks observed during sample; completions include failed callbacks and warmup carry-in");
            WriteValue(writer, "meta", "path_delay_scope", sharedReverse
                ? "per-enemy route trace wall time from dispatch to delivery; excludes shared field rebuild time"
                : "per-enemy A* wall time from request to callback; includes queue wait");
            WriteValue(writer, "meta", "shared_field_scope",
                "completed full reverse-field rebuilds observed during sample");
            WriteValue(writer, "meta", "gc_alignment", "latest completed profiler frame; empty when unavailable");
        }

        private void WriteFrameSummary(StreamWriter writer, double sampleWallSeconds)
        {
            int count = frames.Count;
            int aliveMin = int.MaxValue;
            int aliveMax = 0;
            int fullTargetFrames = 0;
            int chasingPeak = 0;
            int attackingPeak = 0;
            int participationPeak = 0;
            double observedSeconds = 0d;
            long gcBytesTotal = 0L;
            long gcBytesPeak = 0L;
            int gcFrameCount = 0;
            var durationsMs = new float[count];

            for (int index = 0; index < count; index++)
            {
                var frame = frames[index];
                observedSeconds += frame.Seconds;
                durationsMs[index] = frame.Seconds * 1000f;
                aliveMin = Math.Min(aliveMin, frame.Alive);
                aliveMax = Math.Max(aliveMax, frame.Alive);
                if (frame.Alive == target)
                    fullTargetFrames++;

                chasingPeak = Math.Max(chasingPeak, frame.Chasing);
                attackingPeak = Math.Max(attackingPeak, frame.Attacking);
                participationPeak = Math.Max(participationPeak, frame.Participated);
                if (frame.GcBytes >= 0L)
                {
                    gcFrameCount++;
                    gcBytesTotal += frame.GcBytes;
                    gcBytesPeak = Math.Max(gcBytesPeak, frame.GcBytes);
                }
            }

            Array.Sort(durationsMs);
            WriteValue(writer, "summary", "spawn_seconds", spawnSeconds >= 0d ? Number(spawnSeconds) : "");
            WriteValue(writer, "summary", "sample_frames", count);
            WriteValue(writer, "summary", "sample_seconds", Number(observedSeconds));
            WriteValue(writer, "summary", "sample_wall_seconds", Number(sampleWallSeconds));
            WriteValue(writer, "summary", "frame_ms_p50", Percentile(durationsMs, 0.50));
            WriteValue(writer, "summary", "frame_ms_p95", Percentile(durationsMs, 0.95));
            WriteValue(writer, "summary", "alive_min", count > 0 ? aliveMin.ToString(CultureInfo.InvariantCulture) : "");
            WriteValue(writer, "summary", "alive_max", aliveMax);
            WriteValue(writer, "summary", "target_frames_percent",
                count > 0 ? Number(100d * fullTargetFrames / count) : "");
            WriteValue(writer, "summary", "chasing_peak", chasingPeak);
            WriteValue(writer, "summary", "attacking_peak", attackingPeak);
            WriteValue(writer, "summary", "participation_peak", participationPeak);
            WriteValue(writer, "summary", "gc_sample_frames", gcFrameCount);
            WriteValue(writer, "summary", "gc_bytes_mean", gcFrameCount > 0 ? Number((double)gcBytesTotal / gcFrameCount) : "");
            WriteValue(writer, "summary", "gc_bytes_peak", gcFrameCount > 0 ? gcBytesPeak.ToString(CultureInfo.InvariantCulture) : "");
        }

        private void WritePathSummary(StreamWriter writer)
        {
            float[] delays = pathDelaysMs.ToArray();
            Array.Sort(delays);
            float[] builds = sharedBuildDelaysMs.ToArray();
            Array.Sort(builds);
            WriteValue(writer, "summary", "paths_requested", pathsRequested);
            WriteValue(writer, "summary", "paths_completed", pathsCompleted);
            WriteValue(writer, "summary", "paths_failed", pathsFailed);
            WriteValue(writer, "summary", "paths_canceled", pathsCanceled);
            WriteValue(writer, "summary", "paths_pending_at_start", pendingPathsAtStart);
            WriteValue(writer, "summary", "paths_pending_at_end", pendingPaths);
            WriteValue(writer, "summary", "paths_pending_peak", peakPendingPaths);
            WriteValue(writer, "summary", "paths_unmatched_events", unmatchedPathEvents);
            WriteValue(writer, "summary", "path_delay_samples", delays.Length);
            WriteValue(writer, "summary", "path_delay_ms_p50", Percentile(delays, 0.50));
            WriteValue(writer, "summary", "path_delay_ms_p95", Percentile(delays, 0.95));
            WriteValue(writer, "summary", "shared_field_rebuilds", builds.Length);
            WriteValue(writer, "summary", "shared_field_rebuild_ms_p50", Percentile(builds, 0.50));
            WriteValue(writer, "summary", "shared_field_rebuild_ms_p95", Percentile(builds, 0.95));
        }

        private void WriteFrames(StreamWriter writer)
        {
            for (int index = 0; index < frames.Count; index++)
            {
                var frame = frames[index];
                string gc = frame.GcBytes >= 0L ? frame.GcBytes.ToString(CultureInfo.InvariantCulture) : "";
                writer.WriteLine(FormattableString.Invariant(
                    $"frame,,,{index + 1},{frame.Seconds * 1000f:0.###},{frame.Alive},{frame.Chasing},{frame.Attacking},{frame.Participated},{gc}"));
            }
        }

        private static string Percentile(float[] sorted, double ratio)
        {
            if (sorted.Length == 0)
                return "";

            int index = (int)Math.Ceiling(sorted.Length * ratio) - 1;
            return Number(sorted[index]);
        }

        private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private static void WriteValue(StreamWriter writer, string record, string key, object value)
        {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            string escaped = text.Replace("\"", "\"\"");
            writer.WriteLine($"{record},{key},\"{escaped}\",,,,,,,");
        }

        private readonly struct FrameSample
        {
            public readonly float Seconds;
            public readonly int Alive;
            public readonly int Chasing;
            public readonly int Attacking;
            public readonly int Participated;
            public readonly long GcBytes;

            public FrameSample(float seconds, int alive, int chasing, int attacking, int participated, long gcBytes)
            {
                Seconds = seconds;
                Alive = alive;
                Chasing = chasing;
                Attacking = attacking;
                Participated = participated;
                GcBytes = gcBytes;
            }
        }
    }
}
