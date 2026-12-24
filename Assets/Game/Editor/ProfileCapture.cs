using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;

namespace DungeonShooter.EditorTools
{
    // Замеры для отчётов ЛР 1 и ЛР 5: сцена Game запускается несколько раз подряд с разными наборами оптимизаций
    // (игрок бессмертен, ввод — как в PlaySmokeTest, seed карты фиксирован). Раз в секунду снимаются счётчики
    // ProfilerRecorder (те же, что в окне Profiler) → Docs/Results/profiling/*.csv + profiling.md + скриншоты,
    // для наивной и оптимизированной версий — файл Profiler (*.raw, открывается в Window → Analysis → Profiler → Load).
    // CLI (без -quit!): Unity -batchmode -projectPath … -executeMethod DungeonShooter.EditorTools.ProfileCapture.RunCli
    [InitializeOnLoad]
    public static class ProfileCapture
    {
        const string Key = "DS_Prof_";
        static string OutDir => SessionState.GetString(Key + "OutDir", "");
        const int Seed = 424242;
        const float Warmup = 4f, Measure = 30f, RawLog = 3f;

        struct Config
        {
            public string file, title;
            public System.Action<OptimizationSettings> apply;
            public bool raw;
        }

        static readonly Config[] Configs =
        {
            new Config { file = "0_naive", title = "Наивная версия", raw = true, apply = s => { } },
            new Config { file = "1_cache", title = "+ кэширование компонентов", apply = s => s.cacheComponents = true },
            new Config { file = "2_physics", title = "+ упрощённая физика пуль", apply = s => { s.cacheComponents = s.simplePhysics = true; } },
            new Config { file = "3_ui", title = "+ интерфейс без выделения памяти", apply = s => { s.cacheComponents = s.simplePhysics = s.allocFreeUI = true; } },
            new Config { file = "4_pool", title = "+ пул объектов", apply = s => { s.cacheComponents = s.simplePhysics = s.allocFreeUI = s.usePooling = true; } },
            new Config { file = "5_astar", title = "+ A* и кэш путей", apply = s => { s.cacheComponents = s.simplePhysics = s.allocFreeUI = s.usePooling = true; AStar(s); } },
            new Config { file = "6_all", title = "Все оптимизации, без утечек", raw = true, apply = s => { All(s); s.leakMode = false; } },
            new Config { file = "7_all_leaks", title = "Все оптимизации, утечки включены", apply = s => { All(s); s.leakMode = true; } },
        };

        static void AStar(OptimizationSettings s) { s.pathfinder = PathfinderType.AStar; s.optimizedAStar = s.usePathCache = true; }

        static void All(OptimizationSettings s)
        {
            s.cacheComponents = s.simplePhysics = s.allocFreeUI = s.usePooling = s.precomputedPatterns = s.staticWalls = true;
            AStar(s);
        }

        static readonly (string column, ProfilerCategory category, string marker)[] Counters =
        {
            ("main_ms", ProfilerCategory.Internal, "Main Thread"),
            ("gc_kb", ProfilerCategory.Memory, "GC Allocated In Frame"),
            ("gc_allocs", ProfilerCategory.Memory, "GC Allocation In Frame Count"),
            ("batches", ProfilerCategory.Render, "Batches Count"),
            ("setpass", ProfilerCategory.Render, "SetPass Calls Count"),
            ("draws", ProfilerCategory.Render, "Draw Calls Count"),
            ("tris_k", ProfilerCategory.Render, "Triangles Count"),
            ("enemy_ms", ProfilerCategory.Scripts, "DS.Enemy.Update"),
            ("path_ms", ProfilerCategory.Scripts, "DS.Pathfinder.FindPath"),
            ("scripts_ms", ProfilerCategory.Scripts, "BehaviourUpdate"),
            ("physics_ms", ProfilerCategory.Physics, "Physics.Simulate"),
            ("fixed_ms", ProfilerCategory.Internal, "FixedUpdate.PhysicsFixedUpdate"),
        };

        static ProfilerRecorder[] recorders;
        static RenderTexture renderTarget;
        static readonly FrameTiming[] frameTimings = new FrameTiming[1];
        static int gpuFrames;
        static double gpuTotalMs;
        static ulong lastGpuTimestamp;

        static ProfileCapture()
        {
            if (!SessionState.GetBool(Key + "Active", false)) return;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
            Application.logMessageReceived += OnLog;
        }

        public static void RunCli()
        {
            string root = BenchReport.CliFolder ?? Path.Combine("docs", "Verification", "profile-" + System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            SessionState.SetString(Key + "OutDir", Path.GetFullPath(Path.Combine(root, "profiling")));
            if (Directory.Exists(OutDir)) throw new IOException("Каталог профилирования уже существует: " + OutDir);
            Directory.CreateDirectory(OutDir);
            Debug.Log("[Prof] output: " + OutDir);
            SessionState.SetBool(Key + "Active", true);
            SessionState.SetInt(Key + "Index", 0);
            SessionState.SetInt(Key + "Errors", 0);
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Settings/GameConfig.asset");
            cfg.seed = Seed;   // в памяти, на диск не сохраняется
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Game.unity");
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
            Application.logMessageReceived += OnLog;
            StartRun();
        }

        static void StartRun()
        {
            int i = SessionState.GetInt(Key + "Index", 0);
            var s = AssetDatabase.LoadAssetAtPath<OptimizationSettings>("Assets/Game/Settings/OptimizationSettings.asset");
            s.cacheComponents = s.allocFreeUI = s.simplePhysics = s.usePooling = s.optimizedAStar = s.usePathCache = s.precomputedPatterns = s.staticWalls = false;
            s.pathfinder = PathfinderType.Dijkstra;
            s.leakMode = false;
            Configs[i].apply(s);
            SessionState.SetFloat(Key + "Start", -1f);
            SessionState.SetInt(Key + "Stage", 0);
            SessionState.SetString(Key + "Csv", "");
            Debug.Log($"[Prof] run {i}: {Configs[i].title}");
            EditorApplication.EnterPlaymode();
        }

        static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            SessionState.SetInt(Key + "Errors", SessionState.GetInt(Key + "Errors", 0) + 1);
            System.Console.WriteLine($"[Prof] {type}: {message}\n{stackTrace}");
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Key + "Active", false)) return;
            int next = SessionState.GetInt(Key + "Index", 0) + 1;
            if (next < Configs.Length)
            {
                SessionState.SetInt(Key + "Index", next);
                StartRun();
                return;
            }
            WriteSummary();
            int errors = SessionState.GetInt(Key + "Errors", 0);
            Debug.Log($"[Prof] finished, errors: {errors}");
            SessionState.SetBool(Key + "Active", false);
            EditorApplication.Exit(errors > 0 ? 1 : 0);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused) return;
            float now = (float)EditorApplication.timeSinceStartup;
            float start = SessionState.GetFloat(Key + "Start", -1f);
            if (start < 0f)
            {
                SessionState.SetFloat(Key + "Start", now);
                SessionState.SetFloat(Key + "LastSample", Warmup);
                return;
            }
            float t = now - start;
            int i = SessionState.GetInt(Key + "Index", 0);
            int stage = SessionState.GetInt(Key + "Stage", 0);

            PlaySmokeTest.DriveInput(t);
            var gm = GameManager.Instance;
            if (gm != null && gm.Player != null && gm.Player.Health.Current < gm.Player.Health.Max) gm.Player.Health.Heal(99);
            if (gm != null && gm.State == GameState.Paused) gm.TogglePause();
            var overlay = Object.FindAnyObjectByType<StatsOverlay>();
            if (overlay != null && !overlay.Visible) overlay.Visible = true;

            // В batchmode окна нет и камеры сами не рисуются — рендерим игровую камеру в текстуру каждый кадр,
            // чтобы счётчики рендера (батчи, SetPass, треугольники) были настоящими.
            RenderFrame();
            FrameTimingManager.CaptureFrameTimings();

            if (stage == 0 && t >= Warmup)
            {
                StartRecorders();
                SessionState.SetInt(Key + "Frame0", Time.frameCount);
                SessionState.SetFloat(Key + "Real0", Time.realtimeSinceStartup);
                SessionState.SetInt(Key + "Gc0", System.GC.CollectionCount(0));
                SessionState.SetInt(Key + "Stage", 1);
                return;
            }

            if (stage == 1)
            {
                if (recorders == null) StartRecorders();   // после перезагрузки домена
                if (FrameTimingManager.GetLatestTimings(1, frameTimings) > 0
                    && frameTimings[0].frameStartTimestamp > lastGpuTimestamp
                    && frameTimings[0].gpuFrameTime > 0)
                {
                    lastGpuTimestamp = frameTimings[0].frameStartTimestamp;
                    gpuTotalMs += frameTimings[0].gpuFrameTime;
                    gpuFrames++;
                }
                float last = SessionState.GetFloat(Key + "LastSample", Warmup);
                if (t - last >= 1f)
                {
                    Sample(t - Warmup);
                    SessionState.SetFloat(Key + "LastSample", t);
                }
                if (t >= Warmup + Measure * 0.5f && !SessionState.GetBool(Key + "Shot", false))
                {
                    PlaySmokeTest.Capture($"{OutDir}/{Configs[i].file}.png");
                    SessionState.SetBool(Key + "Shot", true);
                }
                if (t >= Warmup + Measure)
                {
                    StopRecorders();
                    File.WriteAllText($"{OutDir}/{Configs[i].file}.csv", Header + "\n" + SessionState.GetString(Key + "Csv", ""));
                    SessionState.SetBool(Key + "Shot", false);
                    if (Configs[i].raw)
                    {
                        Profiler.logFile = Path.GetFullPath($"{OutDir}/{Configs[i].file}");
                        Profiler.enableBinaryLog = true;
                        Profiler.enabled = true;
                        SessionState.SetInt(Key + "Stage", 2);
                    }
                    else Finish();
                }
                return;
            }

            if (stage == 2 && t >= Warmup + Measure + RawLog)
            {
                Profiler.enabled = false;
                Profiler.enableBinaryLog = false;
                Profiler.logFile = "";
                Finish();
            }
        }

        static void Finish()
        {
            SessionState.SetInt(Key + "Stage", 3);
            EditorApplication.ExitPlaymode();
        }

        static void RenderFrame()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (renderTarget == null) renderTarget = new RenderTexture(1920, 1080, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = renderTarget;
            cam.Render();
            cam.targetTexture = prev;
        }

        static void StartRecorders()
        {
            gpuFrames = 0;
            gpuTotalMs = 0;
            lastGpuTimestamp = 0;
            recorders = new ProfilerRecorder[Counters.Length];
            for (int k = 0; k < Counters.Length; k++)
                recorders[k] = ProfilerRecorder.StartNew(Counters[k].category, Counters[k].marker, 16384);
        }

        static void StopRecorders()
        {
            if (recorders == null) return;
            foreach (var r in recorders) r.Dispose();
            recorders = null;
        }

        static string Header =>
            "t,fps,frame_ms," + string.Join(",", System.Array.ConvertAll(Counters, c => c.column)) +
            ",gc_runs,enemies,bullets,pool_created,pool_reused,pool_destroyed,subs,materials,lazy,total_mb,gc_mb,gpu_ms,gpu_frames";

        static void Sample(float t)
        {
            int frame0 = SessionState.GetInt(Key + "Frame0", 0);
            float real0 = SessionState.GetFloat(Key + "Real0", 0f);
            int frames = Mathf.Max(1, Time.frameCount - frame0);
            float seconds = Mathf.Max(1e-3f, Time.realtimeSinceStartup - real0);
            SessionState.SetInt(Key + "Frame0", Time.frameCount);
            SessionState.SetFloat(Key + "Real0", Time.realtimeSinceStartup);

            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append(t.ToString("0", inv)).Append(',')
              .Append((frames / seconds).ToString("0.0", inv)).Append(',')
              .Append((seconds * 1000f / frames).ToString("0.000", inv));
            for (int k = 0; k < recorders.Length; k++)
            {
                double avg = Average(recorders[k]);
                string col = Counters[k].column;
                double v = col.EndsWith("_ms") ? avg / 1e6 : col == "gc_kb" ? avg / 1024.0 : col == "tris_k" ? avg / 1000.0 : avg;
                sb.Append(',').Append(v.ToString("0.###", inv));
                recorders[k].Reset();
                recorders[k].Start();
            }
            var gm = GameManager.Instance;
            int gc0 = SessionState.GetInt(Key + "Gc0", 0);
            sb.Append(',').Append(System.GC.CollectionCount(0) - gc0)
              .Append(',').Append(gm != null ? gm.Spawner.AliveCount : 0)
              .Append(',').Append(ProjectileSpawner.ActiveCount)
              .Append(',').Append(Pools.Created)
              .Append(',').Append(Pools.Reused)
              .Append(',').Append(Pools.Destroyed)
              .Append(',').Append(GameEvents.EnemyKilledSubscribers)
              .Append(',').Append(Resources.FindObjectsOfTypeAll<Material>().Length)
              .Append(',').Append(LazyAssets.LoadedCount)
              .Append(',').Append((Profiler.GetTotalAllocatedMemoryLong() / 1048576.0).ToString("0.0", inv))
              .Append(',').Append((Profiler.GetMonoUsedSizeLong() / 1048576.0).ToString("0.0", inv))
              .Append(',').Append((gpuFrames > 0 ? gpuTotalMs / gpuFrames : 0).ToString("0.000", inv))
              .Append(',').Append(gpuFrames);
            gpuFrames = 0;
            gpuTotalMs = 0;
            SessionState.SetString(Key + "Csv", SessionState.GetString(Key + "Csv", "") + sb + "\n");
        }

        static double Average(ProfilerRecorder r)
        {
            int n = r.Count;
            if (n == 0) return 0;
            double sum = 0;
            for (int k = 0; k < n; k++) sum += r.GetSample(k).Value;
            return sum / n;
        }

        // Сводная таблица: средние по всем секундам замера.
        static void WriteSummary()
        {
            var rows = new List<string[]>
            {
                new[] { "Конфигурация", "FPS", "Кадр, мс", "CPU, мс", "Враги, мс", "Поиск пути, мс", "Физика, мс", "Мусор, КБ/кадр", "Сборок GC", "Батчи", "Врагов", "Пуль", "Создано объектов", "GPU, мс", "Кадров GPU" }
            };
            foreach (var c in Configs)
            {
                var path = $"{OutDir}/{c.file}.csv";
                if (!File.Exists(path)) continue;
                var lines = File.ReadAllLines(path);
                var head = lines[0].Split(',');
                var sum = new double[head.Length];
                var lastRow = lines[lines.Length - 1].Split(',');
                int n = 0;
                double gpuTotal = 0;
                int gpuCount = 0;
                for (int l = 1; l < lines.Length; l++)
                {
                    var p = lines[l].Split(',');
                    if (p.Length != head.Length) continue;
                    for (int k = 0; k < p.Length; k++) sum[k] += double.Parse(p[k], CultureInfo.InvariantCulture);
                    int count = int.Parse(p[System.Array.IndexOf(head, "gpu_frames")], CultureInfo.InvariantCulture);
                    gpuCount += count;
                    gpuTotal += double.Parse(p[System.Array.IndexOf(head, "gpu_ms")], CultureInfo.InvariantCulture) * count;
                    n++;
                }
                if (n == 0) continue;
                double Avg(string col) => sum[System.Array.IndexOf(head, col)] / n;
                string Last(string col) => lastRow[System.Array.IndexOf(head, col)];
                double physics = Avg("physics_ms") > 0 ? Avg("physics_ms") : Avg("fixed_ms");
                rows.Add(new[]
                {
                    c.title, Avg("fps").ToString("0"), Avg("frame_ms").ToString("0.00"), Avg("main_ms").ToString("0.00"),
                    Avg("enemy_ms").ToString("0.00"), Avg("path_ms").ToString("0.00"), physics.ToString("0.00"),
                    Avg("gc_kb").ToString("0.0"), Last("gc_runs"), Avg("batches").ToString("0"), Avg("enemies").ToString("0"),
                    Avg("bullets").ToString("0"), Last("pool_created"),
                    gpuCount > 0 ? (gpuTotal / gpuCount).ToString("0.00", CultureInfo.InvariantCulture) : "н/д",
                    gpuCount.ToString()
                });
            }
            BenchReport.Save("profiling.md", "ЛР 1 — профилирование игры",
                $"Сцена Game, карта 61×61 (seed {Seed}), одинаковый сценарий ввода, игрок бессмертен. Прогрев {Warmup:0} с, замер {Measure:0} с, " +
                "Сводка усредняет интервалы замера. Время GPU усреднено по доступным кадрам FrameTimingManager, «н/д» означает отсутствие отсчётов. " +
                "Оптимизации включаются накопительно. Утечки включаются только в отдельном последнем прогоне. Временные ряды — profiling/*.csv.", rows,
                Path.GetDirectoryName(OutDir));
        }
    }
}
