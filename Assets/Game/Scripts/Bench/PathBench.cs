using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // ЛР 4: стенд поиска пути. Для карт 31/61/121/241 (тот же генератор, фиксированный seed) и одинаковых пар
    // «старт → цель» сравниваются Dijkstra, A* наивный и A* оптимизированный: мс на запрос, раскрытые узлы, КБ мусора.
    // Второй тест — «N врагов бегут к игроку»: цена кадра без кэша и с кэшем путей.
    public class PathBench : MonoBehaviour
    {
        public Button runButton;
        public Button newMapButton;
        public Button previewButton;
        public Button algorithmButton;
        public Button backButton;
        public Text status;
        public TableView table;
        public TableView crowdTable;
        public RawImage mapView;
        public Text previewInfo;

        static readonly int[] Sizes = { 31, 61, 121, 241 };
        static readonly PathAlgorithm[] Algorithms = { PathAlgorithm.Dijkstra, PathAlgorithm.AStarNaive, PathAlgorithm.AStarOptimized };
        static readonly int[] CrowdSizes = { 10, 50, 200 };

        int previewSeed = 12345;
        ProfilerRecorder gcAlloc;

        void OnEnable() => gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        void OnDisable() => gcAlloc.Dispose();

        static string Label(PathAlgorithm a) => a == PathAlgorithm.Dijkstra ? "Dijkstra" : a == PathAlgorithm.AStarNaive ? "A* наивный" : "A* оптимизированный";
        bool running;
        Texture2D mapTexture;
        Coroutine preview;
        int previewAlgorithm = 2;
        const int PreviewSize = 61;
        static readonly Color32 Wall = new Color32(20, 23, 29, 255);
        static readonly Color32 Floor = new Color32(59, 66, 76, 255);
        static readonly Color32 Visited = new Color32(49, 108, 126, 255);
        static readonly Color32 Route = new Color32(94, 213, 227, 255);
        static readonly Color32 StartCell = new Color32(144, 223, 142, 255);
        static readonly Color32 GoalCell = new Color32(255, 164, 119, 255);

        void Start()
        {
            runButton.onClick.AddListener(() => { if (!running) StartCoroutine(Run()); });
            newMapButton.onClick.AddListener(() => { previewSeed++; ShowPreview(); });
            previewButton.onClick.AddListener(ShowPreview);
            algorithmButton.onClick.AddListener(() =>
            {
                previewAlgorithm = (previewAlgorithm + 1) % Algorithms.Length;
                ShowPreview();
            });
            backButton.onClick.AddListener(SceneFlow.ToBenchmarks);
            status.text = "Нажмите «Запустить замер»";
            ShowPreview();
        }

        void Update() => SceneFlow.HandleBack();

        IEnumerator Run()
        {
            running = true;
            BenchRunIndicator.SetBusy(runButton, true);
            newMapButton.interactable = previewButton.interactable = algorithmButton.interactable = false;
            bool interruptedPreview = preview != null;
            if (interruptedPreview)
            {
                StopCoroutine(preview);
                preview = null;
                previewInfo.text = "Анимация остановлена на время замера";
            }
            try
            {
                yield return RunMeasurements();
            }
            finally
            {
                running = false;
                BenchRunIndicator.SetBusy(runButton, false);
                newMapButton.interactable = previewButton.interactable = algorithmButton.interactable = true;
                if (interruptedPreview)
                    previewInfo.text = "Нажмите «Показать поиск», чтобы повторить";
            }
        }

        IEnumerator RunMeasurements()
        {
            status.text = "Подготовка замера";
            yield return null;
            var rows = new List<string[]> { new[] { "Карта", "Алгоритм", "мс на запрос", "Узлов", "Мусор, КБ", "Длина пути" } };
            table.Set(rows);

            foreach (var size in Sizes)
            {
                var grid = LevelGenerator.Generate(size, 12345);
                var pairs = RandomPairs(grid, size >= 241 ? 40 : 120, 777);
                foreach (var (s, t) in pairs)
                {
                    var reference = Dijkstra.FindPath(grid, s, t);
                    ValidatePath(grid, s, t, reference, AStar.FindPathNaive(grid, s, t));
                    ValidatePath(grid, s, t, reference, AStar.FindPathOptimized(grid, s, t));
                }
                foreach (var alg in Algorithms)
                {
                    status.text = $"Карта {size}×{size}  ·  {Label(alg)}  ·  {pairs.Count} запросов";
                    Pathfinder.FindPath(grid, pairs[0].Item1, pairs[0].Item2, alg);   // прогрев (JIT, буферы)
                    double elapsedMs = 0;
                    long bytes = 0, nodes = 0, steps = 0;
                    var watch = new Stopwatch();
                    yield return null;
                    const int queriesPerFrame = 8;
                    for (int first = 0; first < pairs.Count; first += queriesPerFrame)
                    {
                        // Измеряем только запросы; между пакетами UI может отрисовать следующий кадр.
                        int end = Mathf.Min(first + queriesPerFrame, pairs.Count);
                        watch.Restart();
                        for (int i = first; i < end; i++)
                        {
                            var (start, goal) = pairs[i];
                            var route = Pathfinder.FindPath(grid, start, goal, alg);
                            nodes += Pathfinder.LastExpanded;
                            steps += route.Count;
                        }
                        watch.Stop();
                        elapsedMs += watch.Elapsed.TotalMilliseconds;
                        yield return null;
                        bytes += gcAlloc.LastValue;
                    }
                    double count = pairs.Count;
                    rows.Add(new[] { size + "×" + size, Label(alg), (elapsedMs / count).ToString("0.000"),
                        (nodes / count).ToString("0"), (bytes / (1024d * count)).ToString("0.0"), (steps / count).ToString("0") });
                    table.Set(rows);
                    yield return null;
                }
            }

            status.text = "Замер толпы  ·  10 / 50 / 200 врагов";
            yield return null;
            var crowdRows = RunCrowd();
            crowdTable.Set(crowdRows);

            var all = new List<string[]>(rows);
            all.Add(new[] { "" });
            all.AddRange(crowdRows);
            var path = BenchReport.Save("pathfinding.md", "ЛР 4 — поиск пути",
                "Одинаковые пары «старт → цель» для каждого алгоритма. «Узлов» — раскрытые узлы, «Мусор» — средние выделения памяти на запрос в кадрах замера (до 8 запросов на кадр).\n" +
                "Вторая таблица: N запросов на карте 61×61, среднее пяти повторов; кэш пуст в начале повтора. Поисков за кадр — фактические промахи. Пути проверены попарно с Дейкстрой.", all);
            status.text = "Готово  ·  сохранено в " + BenchReport.Short(path);
        }

        // Толпа: враги стоят группами (30 точек), все бегут к игроку. Без кэша — N поисков; с кэшем — по одному на точку.
        List<string[]> RunCrowd()
        {
            var rows = new List<string[]> { new[] { "Врагов", "Режим", "мс на кадр", "Поисков за кадр", "", "" } };
            // прогрев обоих алгоритмов, чтобы первый ряд не включал JIT
            var warm = LevelGenerator.Generate(61, 1);
            Pathfinder.FindPath(warm, warm.PlayerStartCell, warm.BossCell, PathAlgorithm.Dijkstra);
            Pathfinder.FindPath(warm, warm.PlayerStartCell, warm.BossCell, PathAlgorithm.AStarOptimized);
            var grid = LevelGenerator.Generate(61, 12345);
            var rng = new System.Random(99);
            var spots = new List<Vector2Int>();
            while (spots.Count < 30)
            {
                var c = RandomWalkable(grid, rng);
                if (!spots.Contains(c)) spots.Add(c);
            }
            var player = grid.PlayerStartCell;
            var cache = new Pathfinder.PathCache();
            foreach (var s in spots)
                ValidatePath(grid, s, player, Dijkstra.FindPath(grid, s, player),
                    Pathfinder.FindPathCached(grid, s, player, PathAlgorithm.AStarOptimized, cache));

            foreach (int n in CrowdSizes)
            {
                var starts = new List<Vector2Int>();
                for (int i = 0; i < n; i++) starts.Add(spots[i % spots.Count]);

                foreach (var alg in new[] { PathAlgorithm.Dijkstra, PathAlgorithm.AStarOptimized })
                {
                    rows.Add(MeasureCrowd(alg, false, Label(alg) + ", без кэша"));
                }
                rows.Add(MeasureCrowd(PathAlgorithm.AStarOptimized, true, "A* оптимизированный + кэш путей"));

                string[] MeasureCrowd(PathAlgorithm alg, bool cached, string label)
                {
                    const int repeats = 5;
                    double ms = 0;
                    long searches = 0;
                    var w = new Stopwatch();
                    for (int repeat = 0; repeat < repeats; repeat++)
                    {
                        cache.Reset();
                        w.Restart();
                        foreach (var s in starts)
                        {
                            if (cached) Pathfinder.FindPathCached(grid, s, player, PathAlgorithm.AStarOptimized, cache);
                            else Pathfinder.FindPath(grid, s, player, alg);
                        }
                        w.Stop();
                        ms += w.Elapsed.TotalMilliseconds;
                        searches += cached ? cache.Misses : n;
                        if (cached && (cache.Hits + cache.Misses != n || cache.Misses != Mathf.Min(n, spots.Count)))
                            throw new System.InvalidOperationException("Некорректные счётчики кэша путей");
                    }
                    return new[] { n.ToString(), label, (ms / repeats).ToString("0.00"), (searches / repeats).ToString(), "", "" };
                }
            }
            return rows;
        }

        static void ValidatePath(LevelGrid grid, Vector2Int start, Vector2Int goal,
            IReadOnlyList<Vector2Int> reference, IReadOnlyList<Vector2Int> actual)
        {
            if (reference.Count != actual.Count || (actual.Count > 0 && (actual[0] != start || actual[actual.Count - 1] != goal)))
                throw new System.InvalidOperationException($"Неверная длина или концы пути: {start} → {goal}");
            for (int i = 0; i < actual.Count; i++)
            {
                var d = i > 0 ? actual[i] - actual[i - 1] : Vector2Int.zero;
                if (!grid.IsWalkable(actual[i]) || (i > 0 && Mathf.Abs(d.x) + Mathf.Abs(d.y) != 1))
                    throw new System.InvalidOperationException($"Неверный шаг пути: {start} → {goal}, индекс {i}");
            }
        }

        static List<(Vector2Int, Vector2Int)> RandomPairs(LevelGrid g, int count, int seed)
        {
            var rng = new System.Random(seed);
            var list = new List<(Vector2Int, Vector2Int)>();
            while (list.Count < count) list.Add((RandomWalkable(g, rng), RandomWalkable(g, rng)));
            return list;
        }

        static Vector2Int RandomWalkable(LevelGrid g, System.Random rng)
        {
            while (true)
            {
                var c = new Vector2Int(rng.Next(1, g.Width - 1), rng.Next(1, g.Height - 1));
                if (g.IsWalkable(c)) return c;
            }
        }

        void ShowPreview()
        {
            if (running) return;
            if (preview != null) StopCoroutine(preview);
            var algorithm = Algorithms[previewAlgorithm];
            algorithmButton.GetComponentInChildren<Text>().text = Label(algorithm) + "  ›";
            preview = StartCoroutine(AnimatePreview(algorithm));
        }

        IEnumerator AnimatePreview(PathAlgorithm algorithm)
        {
            var grid = LevelGenerator.Generate(PreviewSize, previewSeed);
            var start = grid.PlayerStartCell;
            var goal = grid.BossCell;
            var visited = new List<Vector2Int>();
            var path = algorithm switch
            {
                PathAlgorithm.Dijkstra => Dijkstra.FindPath(grid, start, goal, visited),
                PathAlgorithm.AStarNaive => AStar.FindPathNaive(grid, start, goal, visited),
                _ => new List<Vector2Int>(AStar.FindPathOptimized(grid, start, goal, visited)),
            };
            if (mapTexture == null)
            {
                mapTexture = new Texture2D(PreviewSize, PreviewSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                mapView.texture = mapTexture;
            }
            var pixels = new Color32[PreviewSize * PreviewSize];
            int Index(Vector2Int p) => p.y * PreviewSize + p.x;
            for (int y = 0; y < PreviewSize; y++)
            for (int x = 0; x < PreviewSize; x++)
                pixels[y * PreviewSize + x] = grid.IsWalkable(new Vector2Int(x, y)) ? Floor : Wall;

            previewInfo.text = $"Карта {PreviewSize}×{PreviewSize}  ·  раскрытие клеток";
            Upload();
            yield return Paint(visited, Visited, 1.1f);
            yield return Paint(path, Route, 0.5f);
            previewInfo.text = path.Count == 0
                ? $"Раскрыто {visited.Count} клеток  ·  пути нет"
                : $"Раскрыто {visited.Count} клеток  ·  путь: {path.Count - 1} шагов";
            preview = null;

            IEnumerator Paint(List<Vector2Int> cells, Color32 color, float duration)
            {
                int drawn = 0;
                float elapsed = 0f;
                while (drawn < cells.Count)
                {
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                    int count = Mathf.CeilToInt(cells.Count * Mathf.Clamp01(elapsed / duration));
                    if (count == drawn) continue;
                    while (drawn < count) pixels[Index(cells[drawn++])] = color;
                    Upload();
                }
            }

            void Upload()
            {
                pixels[Index(start)] = StartCell;
                pixels[Index(goal)] = GoalCell;
                mapTexture.SetPixels32(pixels);
                mapTexture.Apply(false);
            }
        }

        void OnDestroy() => Destroy(mapTexture);
    }
}
