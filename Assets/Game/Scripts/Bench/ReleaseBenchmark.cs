using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Unity.Profiling;
using Unity.Profiling.Memory;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace DungeonShooter
{
    // Только явный CLI-запуск. Скриптовая нагрузка задаётся в тиках физики, не в кадрах рендера.
    public sealed class ReleaseBenchmark : MonoBehaviour
    {
        public const int Seed = 12345;
        const int WarmTicks = 250, MeasureTicks = 750, Enemies = 48, Volley = 12, Groups = 5, Period = 10;
        const int LastTick = WarmTicks + MeasureTicks;
        public static bool Active { get; private set; }
        readonly Projectile[,] bullets = new Projectile[Groups, Volley];
        readonly FrameTiming[] timing = new FrameTiming[1];
        readonly float[] intervals = new float[32768];
        readonly Metric draws = new Metric(), batches = new Metric(), gc = new Metric();
        GameManager gm;
        string output, snapshot, failure;
        double menuTime, loadStart, loadTime, startTime, elapsed, cpu, gpu;
        long peakReserved;
        ulong lastTiming;
        int cpuFrames, gpuFrames, frames, ticks, spawned, retired, minBullets = int.MaxValue, maxBullets, loadHash = 17;
        long initialSearches, initialHits, initialMisses;
        int initialCreated, initialReused;
        float bulletY;
        readonly List<Vector3> route = new List<Vector3>();

#if UNITY_STANDALONE_OSX
        // Darwin arm64/x64: два timeval по 16 байт, затем четырнадцать 64-битных long.
        [StructLayout(LayoutKind.Explicit, Size = 144)]
        struct ResourceUsage { [FieldOffset(32)] public long maxRss; }
        [DllImport("libSystem.B.dylib")]
        static extern int getrusage(int who, out ResourceUsage usage);
#endif
        static object PeakResidentBytes()
        {
#if UNITY_STANDALONE_OSX
            if (Application.platform == RuntimePlatform.OSXPlayer && getrusage(0, out var usage) == 0 && usage.maxRss > 0)
                return usage.maxRss;
#endif
            return "n/a";
        }

        public static bool TryStart()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-moipBench");
            if (i < 0 || Application.isEditor) return false;
            int snap = Array.IndexOf(args, "-moipSnapshot");
            if (!HasPath(i) || (snap >= 0 && !HasPath(snap)))
            {
                Debug.LogError("-moipBench <result.csv> [-moipSnapshot <file.snap>]");
                Application.Quit(2);
                return true;
            }
            var root = new GameObject("MOIP release benchmark");
            DontDestroyOnLoad(root);
            var bench = root.AddComponent<ReleaseBenchmark>();
            bench.output = Path.GetFullPath(args[i + 1]);
            bench.snapshot = snap < 0 ? null : Path.GetFullPath(args[snap + 1]);
            Active = true;
            Application.logMessageReceived += bench.OnLog;
            bench.StartCoroutine(bench.Run());
            return true;

            bool HasPath(int index) => index + 1 < args.Length && !args[index + 1].StartsWith("-");
        }

        IEnumerator Run()
        {
            menuTime = Time.realtimeSinceStartupAsDouble;
            if (File.Exists(output) || (snapshot != null && (File.Exists(snapshot) || snapshot == output)))
            {
                Fail("Файл результата или снимка уже существует, либо пути совпадают");
                yield break;
            }
            if (snapshot != null && !Debug.isDebugBuild)
            {
                Fail("Для MemoryProfiler нужен отдельный Development Player (BuildMacSnapshot)");
                yield break;
            }
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.fixedDeltaTime = 0.02f;
            UnityEngine.Random.InitState(Seed);
            GameManager.TitleShown = true;
            loadStart = Time.realtimeSinceStartupAsDouble;
            Sfx.Preload();
            yield return SceneManager.LoadSceneAsync(SceneFlow.Game);
            yield return null;
            gm = GameManager.Instance;
            loadTime = Time.realtimeSinceStartupAsDouble - loadStart;
            // Снимки делаем отдельным запуском, чтение текстуры не входит в замеры.
            if (gm != null && Array.IndexOf(Environment.GetCommandLineArgs(), "-moipView") >= 0)
            {
                Time.timeScale = 0f;
                // Титульная панель исчезает за 0,6 с реального времени независимо от частоты кадров.
                yield return new WaitForSecondsRealtime(1f);
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                for (int n = 0; n < 2; n++)
                {
                    if (n == 1 && !PrepareRoute()) { Fail("Не создана контрольная группа"); yield break; }
                    for (int frame = 0; frame < 10; frame++) yield return null;
                    yield return new WaitForEndOfFrame();
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(output + (n == 0 ? "-level.png" : "-crowd.png"), image.EncodeToPNG());
                    Destroy(image);
                }
                Application.Quit(failure == null ? 0 : 2);
                yield break;
            }
            if (gm == null || gm.Player == null || gm.Settings.leakMode || !PrepareRoute())
            {
                Fail("Сцена Game не готова, нет маршрута или leakMode включён");
                yield break;
            }
            var available = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(available);
            draws.Open(available, ProfilerCategory.Render, "Draw Calls Count");
            batches.Open(available, ProfilerCategory.Render, "Batches Count");
            gc.Open(available, ProfilerCategory.Memory, "GC Allocated In Frame");
            double deadline = Time.realtimeSinceStartupAsDouble + 60;
            long searches = 0, hits = 0, misses = 0;
            while (ticks < LastTick && failure == null && Time.realtimeSinceStartupAsDouble < deadline)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                if (ticks <= WarmTicks || ticks >= LastTick) continue;
                // Корутина возобновляется после Update всех врагов. Обе границы берём здесь.
                if (frames++ == 0)
                {
                    initialSearches = Pathfinder.Calls;
                    initialHits = Pathfinder.CacheHits;
                    initialMisses = Pathfinder.CacheMisses;
                    continue;
                }
                searches = Pathfinder.Calls - initialSearches;
                hits = Pathfinder.CacheHits - initialHits;
                misses = Pathfinder.CacheMisses - initialMisses;
                elapsed += Time.unscaledDeltaTime;
                if (frames - 2 >= intervals.Length) { Fail("Переполнение буфера кадров"); yield break; }
                intervals[frames - 2] = 1000f * Time.unscaledDeltaTime;
                draws.Sample(false); batches.Sample(false); gc.Sample(true);
                peakReserved = Math.Max(peakReserved, Profiler.GetTotalReservedMemoryLong());
                if (FrameTimingManager.GetLatestTimings(1, timing) == 0 || timing[0].frameStartTimestamp <= lastTiming) continue;
                lastTiming = timing[0].frameStartTimestamp;
                if (frames <= 8) continue; // FrameTimingManager возвращает отложенные кадры
                if (Positive(timing[0].cpuMainThreadFrameTime)) { cpu += timing[0].cpuMainThreadFrameTime; cpuFrames++; }
                if (Positive(timing[0].gpuFrameTime)) { gpu += timing[0].gpuFrameTime; gpuFrames++; }
            }
            int samples = frames - 1;
            double window = Time.realtimeSinceStartupAsDouble - startTime;
            if (failure != null || ticks != LastTick || samples <= 0 || elapsed <= 0 || window < 14 || window > 17 ||
                minBullets != Groups * Volley || maxBullets != minBullets || spawned != MeasureTicks / Period * Volley || retired != spawned)
            {
                Fail(failure ?? "Не выдержаны окно замера или фиксированная нагрузка");
                yield break;
            }
            draws.Dispose(); batches.Dispose(); gc.Dispose();
            var rss = PeakResidentBytes();
            int created = Pools.Created - initialCreated, reused = Pools.Reused - initialReused;
            if (snapshot != null)
            {
                // Окно уже закрыто. Замораживаем состояние на момент окончания нагрузки.
                Time.timeScale = 0;
                Directory.CreateDirectory(Path.GetDirectoryName(snapshot));
                bool done = false, saved = false;
                MemoryProfiler.TakeSnapshot(snapshot, (_, ok) => { saved = ok; done = true; }, CaptureFlags.ManagedObjects | CaptureFlags.NativeObjects);
                double timeout = Time.realtimeSinceStartupAsDouble + 90;
                while (!done && Time.realtimeSinceStartupAsDouble < timeout) yield return null;
                if (!saved || !File.Exists(snapshot)) { Fail("Не удалось записать снимок Memory Profiler"); yield break; }
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                const string header = "version,mask,development,snapshot,seed,load_hash,width,height,bullet_y,enemies,bullets_min,bullets_max,spawned,retired,ticks,walls,floors,props,batched_walls,searches,cache_hits,cache_misses,objects_created,objects_reused,frames,window_s,fps,frame_ms,cpu_main_ms,cpu_samples,gpu_ms,gpu_samples,draw_calls,batches,gc_alloc_bytes,peak_unity_reserved_bytes,process_peak_rss_bytes,startup_menu_ms,game_load_ms";
                object[] row = { gm.Settings.BenchmarkVersion, gm.Settings.BenchmarkMask, Debug.isDebugBuild ? 1 : 0, snapshot == null ? 0 : 1,
                    Seed, loadHash, Screen.width, Screen.height, bulletY, gm.Spawner.AliveCount, minBullets, maxBullets, spawned, retired, ticks - WarmTicks,
                    gm.Builder.WallCount, gm.Builder.FloorCount, gm.Builder.PropCount, gm.Builder.BatchedWallCount,
                    searches, hits, misses, created, reused,
                    samples, window, samples / elapsed, 1000 * elapsed / samples, Mean(cpu, cpuFrames), cpuFrames, Mean(gpu, gpuFrames), gpuFrames,
                    draws.Value, batches.Value, gc.Value, peakReserved > 0 ? (object)peakReserved : "n/a", rss, menuTime * 1000, loadTime * 1000 };
                Array.Sort(intervals, 0, samples);
                var p95 = intervals[(int)Math.Ceiling(samples * 0.95) - 1];
                var p99 = intervals[(int)Math.Ceiling(samples * 0.99) - 1];
                File.WriteAllText(output + ".tmp", header + ",p95_ms,p99_ms,floor_chunks\n" +
                    string.Join(",", Array.ConvertAll(row, x => Convert.ToString(x, CultureInfo.InvariantCulture))) +
                    FormattableString.Invariant($",{p95:R},{p99:R},{gm.Builder.FloorChunksCount}\n"));
                File.Move(output + ".tmp", output);
                Application.Quit(0);
            }
            catch (Exception ex) { Fail(ex.Message); }
        }

        bool PrepareRoute()
        {
            var grid = gm.Level;
            var start = grid.PlayerStartCell;
            var directions = new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
            var cells = new List<Vector2Int> { start };
            var parent = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var depth = new Dictionary<Vector2Int, int> { [start] = 0 };
            var end = start;
            for (int i = 0; i < cells.Count && (cells.Count <= Enemies || end == start); i++)
                foreach (var direction in directions)
                {
                    var next = cells[i] + direction;
                    if (!grid.IsWalkable(next) || parent.ContainsKey(next)) continue;
                    parent.Add(next, cells[i]);
                    depth.Add(next, depth[cells[i]] + 1);
                    if (end == start && depth[next] == 8) end = next;
                    cells.Add(next);
                }
            if (cells.Count <= Enemies || end == start) return false;
            for (var c = end; ; c = parent[c])
            {
                route.Add(LevelGrid.CellToWorld(c));
                loadHash = unchecked(loadHash * 31 + c.x * 257 + c.y);
                if (c == start) break;
            }
            route.Reverse();
            cells.RemoveRange(Enemies + 1, cells.Count - Enemies - 1);
            cells.RemoveAt(0);
            foreach (var cell in cells) loadHash = unchecked(loadHash * 31 + cell.x * 257 + cell.y);
            gm.Player.Health.Invulnerable = true;
            gm.Spawner.SpawnBenchmarkCrowd(cells);
            return gm.Spawner.AliveCount == Enemies && PrepareBulletPlane();
        }

        bool PrepareBulletPlane()
        {
            var prefab = gm.Config.playerBulletPrefab;
            if (!prefab.TryGetComponent(out Rigidbody body) || body.useGravity ||
                !prefab.TryGetComponent(out MeshCollider shell) || shell.sharedMesh == null) return false;
            // Сфера в штатном префабе: масштаб 0,3. Граница меша также учитывает геометрию Rigidbody-версии.
            var bounds = shell.sharedMesh.bounds;
            float radius = Mathf.Max(prefab.transform.lossyScale.x * 0.5f,
                Vector3.Scale(bounds.center, prefab.transform.lossyScale).magnitude +
                Vector3.Scale(bounds.extents, prefab.transform.lossyScale).magnitude);
            Physics.SyncTransforms();
            float top = LevelBuilder.WallHeight;
            foreach (var collider in FindObjectsByType<Collider>(FindObjectsSortMode.None))
                if (collider.enabled && !collider.isTrigger) top = Mathf.Max(top, collider.bounds.max.y);
            bulletY = Mathf.Max(3f, Mathf.Ceil((top + radius + 0.25f) * 4f) / 4f);
            return Positive(bulletY);
        }

        void FixedUpdate()
        {
            if (gm == null || ticks >= LastTick || failure != null) return;
            if (ticks == WarmTicks)
            {
                startTime = Time.realtimeSinceStartupAsDouble;
                initialCreated = Pools.Created;
                initialReused = Pools.Reused;
            }
            float step = Mathf.PingPong(ticks / 35f, route.Count - 1);
            int segment = Mathf.Min((int)step, route.Count - 2);
            gm.Player.transform.position = Vector3.Lerp(route[segment], route[segment + 1], step - segment);
            if (ticks % Period == 0)
            {
                int group = ticks / Period % Groups;
                // Над препятствиями: обе реализации физики работают, но не меняют число попаданий.
                var origin = gm.Player.transform.position;
                origin.y = bulletY;
                BulletPatterns.RingInto(Volley, 0f, 0);
                for (int j = 0; j < Volley; j++)
                {
                    var old = bullets[group, j];
                    if (old != null && old.IsAlive)
                    {
                        ProjectileSpawner.Despawn(old);
                        if (ticks >= WarmTicks) retired++;
                    }
                    bullets[group, j] = ProjectileSpawner.Spawn(gm.Config.playerBulletPrefab, origin, BulletPatterns.Buffer[j], 3f, 0);
                    if (ticks >= WarmTicks) spawned++;
                }
            }
            if (ticks >= WarmTicks)
            {
                int active = ProjectileSpawner.ActiveCount;
                minBullets = Math.Min(minBullets, active);
                maxBullets = Math.Max(maxBullets, active);
                if (gm.Spawner.AliveCount != Enemies || gm.Player.Health.IsDead || gm.Kills != 0 || active != Groups * Volley)
                    failure = "Изменилось число живых врагов или пуль";
            }
            ticks++;
        }

        static bool Positive(double value) => value > 0 && double.IsFinite(value);
        static string Mean(double sum, int count) => count == 0 ? "n/a" : (sum / count).ToString("G", CultureInfo.InvariantCulture);
        static void Fail(string message) { Debug.LogError("[MOIP] " + message); Application.Quit(2); }

        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) failure ??= message;
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            draws.Dispose(); batches.Dispose(); gc.Dispose();
        }

        sealed class Metric
        {
            ProfilerRecorder recorder;
            double sum;
            int count;
            public string Value => Mean(sum, count);
            public void Open(List<ProfilerRecorderHandle> available, ProfilerCategory category, string name)
            {
                foreach (var handle in available)
                {
                    var description = ProfilerRecorderHandle.GetDescription(handle);
                    if (!description.Category.Equals(category) || description.Name != name) continue;
                    recorder = ProfilerRecorder.StartNew(category, name);
                    return;
                }
            }
            public void Sample(bool allowZero)
            {
                if (!recorder.Valid || recorder.Count == 0) return;
                long value = recorder.LastValue;
                if (value < 0 || (!allowZero && value == 0)) return;
                sum += value;
                count++;
            }
            public void Dispose() { if (recorder.Valid) recorder.Dispose(); recorder = default; }
        }
    }
}
