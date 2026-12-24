using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;

namespace DungeonShooter
{
    public enum PathAlgorithm { Dijkstra, AStarNaive, AStarOptimized }

    // Единая точка входа для поиска пути: выбор алгоритма по OptimizationSettings, кэш путей и статистика для оверлея.
    public static class Pathfinder
    {
        // Сколько секунд путь из кэша считается свежим (игрок за это время смещается меньше чем на клетку-две).
        public const float CacheTtl = 0.35f;

        static readonly ProfilerMarker FindMarker = new ProfilerMarker("DS.Pathfinder.FindPath");
        static readonly Stopwatch Watch = new Stopwatch();
        static double totalMs;
        static long calls;

        struct CacheEntry { public List<Vector2Int> path; public float time; }
        static readonly PathCache GameCache = new PathCache();

        public static double AverageMs => calls == 0 ? 0 : totalMs / calls;
        public static long Calls => calls;
        public static long CacheHits => GameCache.Hits;
        public static long CacheMisses => GameCache.Misses;
        public static int LastExpanded { get; private set; }

        public static PathAlgorithm Current
        {
            get
            {
                var s = Opt.Settings;
                if (s.pathfinder == PathfinderType.Dijkstra) return PathAlgorithm.Dijkstra;
                return s.optimizedAStar ? PathAlgorithm.AStarOptimized : PathAlgorithm.AStarNaive;
            }
        }

        public static void ResetStats()
        {
            totalMs = 0;
            calls = 0;
            GameCache.Reset();
        }

        // Поиск текущим алгоритмом. Для AStarOptimized возвращается общий буфер — не хранить между кадрами.
        public static List<Vector2Int> FindPath(LevelGrid g, Vector2Int start, Vector2Int goal) =>
            FindPath(g, start, goal, Current);

        public static List<Vector2Int> FindPath(LevelGrid g, Vector2Int start, Vector2Int goal, PathAlgorithm algorithm)
        {
            using (FindMarker.Auto())
            {
                Watch.Restart();
                List<Vector2Int> path;
                switch (algorithm)
                {
                    case PathAlgorithm.Dijkstra: path = Dijkstra.FindPath(g, start, goal); LastExpanded = Dijkstra.LastExpanded; break;
                    case PathAlgorithm.AStarNaive: path = AStar.FindPathNaive(g, start, goal); LastExpanded = AStar.LastExpanded; break;
                    default: path = AStar.FindPathOptimized(g, start, goal); LastExpanded = AStar.LastExpanded; break;
                }
                Watch.Stop();
                totalMs += Watch.Elapsed.TotalMilliseconds;
                calls++;
                return path;
            }
        }

        // Путь из кэша по паре (клетка старта, клетка цели); если устарел или нет — поиск и сохранение копии.
        // Враги из одной клетки, бегущие к одной цели, получают один и тот же путь без повторного поиска.
        public static IReadOnlyList<Vector2Int> FindPathCached(LevelGrid g, Vector2Int start, Vector2Int goal) =>
            FindPathCached(g, start, goal, Current, GameCache);

        public static IReadOnlyList<Vector2Int> FindPathCached(LevelGrid g, Vector2Int start, Vector2Int goal,
            PathAlgorithm algorithm, PathCache cache) => cache.Find(g, start, goal, algorithm);

        public sealed class PathCache
        {
            readonly Dictionary<long, CacheEntry> entries = new Dictionary<long, CacheEntry>();
            readonly List<long> stale = new List<long>();
            LevelGrid grid;
            PathAlgorithm algorithm;
            public long Hits { get; private set; }
            public long Misses { get; private set; }

            public void Reset()
            {
                entries.Clear();
                grid = null;
                Hits = Misses = 0;
            }

            internal IReadOnlyList<Vector2Int> Find(LevelGrid g, Vector2Int start, Vector2Int goal, PathAlgorithm alg)
            {
                if (grid != g || algorithm != alg)
                {
                    entries.Clear();
                    grid = g;
                    algorithm = alg;
                }
                // Вне границ линейный индекс может совпасть с индексом другой, корректной клетки.
                if (!g.InBounds(start) || !g.InBounds(goal))
                {
                    Misses++;
                    return FindPath(g, start, goal, alg).ToArray();
                }
                long key = ((long)(start.y * g.Width + start.x) << 32) | (uint)(goal.y * g.Width + goal.x);
                float now = Time.time;
                if (entries.TryGetValue(key, out var e) && now - e.time <= CacheTtl)
                {
                    Hits++;
                    return e.path;
                }
                Misses++;
                var fresh = new List<Vector2Int>(FindPath(g, start, goal, alg));
                if (entries.Count >= 4096)
                {
                    stale.Clear();
                    foreach (var kv in entries) if (now - kv.Value.time > CacheTtl) stale.Add(kv.Key);
                    foreach (var k in stale) entries.Remove(k);
                    if (entries.Count >= 4096) entries.Clear();
                }
                entries[key] = new CacheEntry { path = fresh, time = now };
                return fresh;
            }
        }
    }
}
