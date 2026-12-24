using DungeonShooter;
using UnityEngine;

var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
var algorithms = Enum.GetValues<PathAlgorithm>();
int checkedPaths = 0;

static void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
}

int Bfs(LevelGrid grid, Vector2Int start, Vector2Int goal)
{
    if (!grid.IsWalkable(start) || !grid.IsWalkable(goal)) return 0;
    var queue = new Queue<(Vector2Int cell, int length)>();
    var seen = new HashSet<Vector2Int> { start };
    queue.Enqueue((start, 1));
    while (queue.TryDequeue(out var item))
    {
        if (item.cell == goal) return item.length;
        foreach (var dir in dirs)
        {
            var next = item.cell + dir;
            if (grid.IsWalkable(next) && seen.Add(next)) queue.Enqueue((next, item.length + 1));
        }
    }
    return 0;
}

void Path(LevelGrid grid, Vector2Int start, Vector2Int goal, int length, IReadOnlyList<Vector2Int> path, string name)
{
    string label = $"{name} {grid.Width}×{grid.Height} {start} → {goal}";
    Check(path.Count == length, $"{label}: length {path.Count}, expected {length}");
    if (length != 0) Check(path[0] == start && path[^1] == goal, $"{label}: endpoints");
    for (int i = 0; i < path.Count; i++)
        Check(grid.IsWalkable(path[i]) && (i == 0 || Math.Abs(path[i].x - path[i - 1].x) + Math.Abs(path[i].y - path[i - 1].y) == 1),
              $"{label}: illegal step {i}");
    checkedPaths++;
}

void Pair(LevelGrid grid, Vector2Int s, Vector2Int t)
{
    int length = Bfs(grid, s, t);
    foreach (var alg in algorithms) Path(grid, s, t, length, Pathfinder.FindPath(grid, s, t, alg), alg.ToString());
}

static LevelGrid Fragment(bool gap)
{
    var g = new LevelGrid(9, 5);
    for (int y = 0; y < g.Height; y++)
    for (int x = 0; x < g.Width; x++)
        g.SetWalkable(new(x, y), x != 4 || (gap && y == 4));
    return g;
}

var open = Fragment(true);
var blocked = Fragment(false);
var cells = (from y in Enumerable.Range(-1, open.Height + 2)
             from x in Enumerable.Range(-1, open.Width + 2)
             select new Vector2Int(x, y)).ToArray();
foreach (var map in new[] { open, blocked })
foreach (var s in cells)
foreach (var t in cells) Pair(map, s, t); // включает start == goal на открытой, закрытой и внешней клетке

var rng = new Random(777);
foreach (int size in new[] { 31, 61, 121, 241, 31 })
{
    var grid = LevelGenerator.Generate(size, 12345);
    var walkable = (from y in Enumerable.Range(0, grid.Height)
                    from x in Enumerable.Range(0, grid.Width)
                    let cell = new Vector2Int(x, y) where grid.IsWalkable(cell) select cell).ToArray();
    Pair(grid, grid.PlayerStartCell, grid.BossCell);
    Pair(grid, grid.PlayerStartCell, grid.PlayerStartCell);
    for (int i = 0; i < 32; i++) Pair(grid, walkable[rng.Next(walkable.Length)], walkable[rng.Next(walkable.Length)]);
}

var a = new Vector2Int(0, 0);
var b = new Vector2Int(8, 0);
var algCached = PathAlgorithm.AStarOptimized;
var cache = new Pathfinder.PathCache();
Pathfinder.ResetStats();
Opt.UseForBench(new OptimizationSettings { pathfinder = PathfinderType.AStar, optimizedAStar = true });
var game = Pathfinder.FindPathCached(open, a, b);
var original = Pathfinder.FindPathCached(open, a, b, algCached, cache);
var saved = original.ToArray();
Time.time = Pathfinder.CacheTtl;
for (int i = 0; i < 20; i++)
    Check(ReferenceEquals(original, Pathfinder.FindPathCached(open, a, b, algCached, cache)), "expected hit through TTL boundary");
Check(cache.Hits == 20 && cache.Misses == 1 && Pathfinder.CacheHits == 0 && Pathfinder.CacheMisses == 1 && Pathfinder.Calls == 2,
      "real hits must not call the algorithm or touch the other cache");
Time.time += 0.001f;
Check(!ReferenceEquals(original, Pathfinder.FindPathCached(open, a, b, algCached, cache)) && cache.Misses == 2, "TTL miss");
var missing = Pathfinder.FindPathCached(blocked, a, b, algCached, cache);
Path(blocked, a, b, 0, missing, "change map with identical dimensions");
Check(ReferenceEquals(missing, Pathfinder.FindPathCached(blocked, a, b, algCached, cache)), "unreachable result is cached");
Path(open, a, b, Bfs(open, a, b), Pathfinder.FindPathCached(open, a, b, algCached, cache), "switch back");
Path(open, a, b, Bfs(open, a, b), Pathfinder.FindPathCached(open, a, b, PathAlgorithm.Dijkstra, cache), "algorithm switch");
Check(cache.Hits == 21 && cache.Misses == 5 && Pathfinder.Calls == 6, "incorrect cache counters after switches");
Check(original.SequenceEqual(saved) && game.SequenceEqual(saved), "expiring entries or scratch-buffer reuse mutated an outstanding path");
cache.Reset();
Check(cache.Hits == 0 && cache.Misses == 0 && !ReferenceEquals(original, Pathfinder.FindPathCached(open, a, b, algCached, cache)), "isolated reset");
Pathfinder.ResetStats();
Check(Pathfinder.Calls == 0 && Pathfinder.CacheHits == 0 && Pathfinder.CacheMisses == 0 &&
      !ReferenceEquals(game, Pathfinder.FindPathCached(open, a, b)), "game reset");
var inBounds = Pathfinder.FindPathCached(open, b, a, algCached, cache);
var invalid = new Vector2Int(-1, 1); // при упаковке в индекс совпал бы с (8, 0)
Path(open, invalid, a, 0, Pathfinder.FindPathCached(open, invalid, a, algCached, cache), "out-of-bounds cache key");
Check(cache.Misses == 3 && ReferenceEquals(inBounds, Pathfinder.FindPathCached(open, b, a, algCached, cache)) && cache.Hits == 1,
      "invalid query must not replace a valid cache entry");
Console.WriteLine($"PASS: {checkedPaths} path checks plus cache identity, counters, map/algorithm switches, TTL and reset (.NET, not Unity)");
