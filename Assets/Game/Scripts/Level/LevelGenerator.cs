using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    // Комнаты + минимальное остовное дерево + лишние рёбра (петли) + коридоры ширины 2, идущие «лесенкой».
    // Гарантии: всё связно, тупиков нет (коридор никогда не возвращается по своему следу), у каждой комнаты ≥ 2 выходов.
    public static class LevelGenerator
    {
        const int RoomGap = 2;
        const int ReferenceSize = 61;

        public static LevelGrid Generate(int size, int seed)
        {
            var rng = new System.Random(seed);
            var grid = new LevelGrid(size, size);
            float areaScale = (float)(size * size) / (ReferenceSize * ReferenceSize);

            int targetRooms = Mathf.Max(3, Mathf.RoundToInt(rng.Next(12, 17) * areaScale));
            if (size == ReferenceSize) targetRooms = Mathf.Clamp(targetRooms, 12, 16);
            PlaceRooms(grid, rng, targetRooms);

            foreach (var r in grid.Rooms) CarveRect(grid, r);

            int extraEdges = Mathf.Max(1, Mathf.RoundToInt(rng.Next(2, 5) * areaScale));
            if (size == ReferenceSize) extraEdges = Mathf.Clamp(extraEdges, 2, 4);
            var edges = BuildEdges(grid.Rooms, extraEdges);
            EnsureMinDegree(grid.Rooms, edges, 2);
            foreach (var (a, b) in edges) Connect(grid, a, b, rng);

            // Два коридора могут выйти из комнаты через один проём — тогда добавляем ещё соединение.
            for (int pass = 0; pass < 4; pass++)
            {
                bool changed = false;
                for (int r = 0; r < grid.Rooms.Count; r++)
                {
                    if (CountExits(grid, grid.Rooms[r]) >= 2) continue;
                    int other = NearestNotConnected(grid.Rooms, edges, r);
                    if (other < 0) continue;
                    edges.Add((r, other));
                    Connect(grid, r, other, rng);
                    changed = true;
                }
                if (!changed) break;
            }

            PruneStubs(grid);
            ChooseSpecialRooms(grid);
            return grid;
        }

        static void PlaceRooms(LevelGrid grid, System.Random rng, int target)
        {
            int size = grid.Width;
            int attempts = target * 300;
            for (int i = 0; i < attempts && grid.Rooms.Count < target; i++)
            {
                int w = rng.Next(5, 14);   // 5..13
                int h = rng.Next(5, 12);   // 5..11
                if (w > size - 4 || h > size - 4) continue;
                int x = rng.Next(1, size - w - 1);
                int y = rng.Next(1, size - h - 1);
                var room = new RectInt(x, y, w, h);
                var grown = new RectInt(x - RoomGap, y - RoomGap, w + RoomGap * 2, h + RoomGap * 2);
                bool overlaps = false;
                foreach (var other in grid.Rooms)
                    if (grown.Overlaps(other)) { overlaps = true; break; }
                if (!overlaps) grid.Rooms.Add(room);
            }
        }

        // Prim по расстоянию между центрами + самые короткие не-MST рёбра как петли.
        static List<(int, int)> BuildEdges(List<RectInt> rooms, int extra)
        {
            int n = rooms.Count;
            var edges = new List<(int, int)>();
            var inTree = new bool[n];
            inTree[0] = true;
            for (int added = 1; added < n; added++)
            {
                int bestA = -1, bestB = -1;
                float best = float.MaxValue;
                for (int a = 0; a < n; a++)
                {
                    if (!inTree[a]) continue;
                    for (int b = 0; b < n; b++)
                    {
                        if (inTree[b]) continue;
                        float d = Dist(rooms[a], rooms[b]);
                        if (d < best) { best = d; bestA = a; bestB = b; }
                    }
                }
                inTree[bestB] = true;
                edges.Add((bestA, bestB));
            }

            var candidates = new List<(float, int, int)>();
            for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
                if (!edges.Contains((a, b)) && !edges.Contains((b, a)))
                    candidates.Add((Dist(rooms[a], rooms[b]), a, b));
            candidates.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            for (int i = 0; i < extra && i < candidates.Count; i++)
                edges.Add((candidates[i].Item2, candidates[i].Item3));
            return edges;
        }

        static float Dist(RectInt a, RectInt b) =>
            Vector2Int.Distance(LevelGrid.RoomCenter(a), LevelGrid.RoomCenter(b));

        static void Connect(LevelGrid grid, int a, int b, System.Random rng) =>
            CarveCorridor(grid, LevelGrid.RoomCenter(grid.Rooms[a]), LevelGrid.RoomCenter(grid.Rooms[b]), rng);

        // Коридор идёт через 1–3 промежуточные точки, координаты которых монотонно растут от начала к концу:
        // получается ломаная «лесенка» без возвратов — значит, без тупиковых отростков.
        static void CarveCorridor(LevelGrid grid, Vector2Int from, Vector2Int to, System.Random rng)
        {
            int bends = rng.Next(1, 4);
            var xs = new List<int>();
            var ys = new List<int>();
            for (int i = 0; i < bends; i++)
            {
                xs.Add(rng.Next(Mathf.Min(from.x, to.x), Mathf.Max(from.x, to.x) + 1));
                ys.Add(rng.Next(Mathf.Min(from.y, to.y), Mathf.Max(from.y, to.y) + 1));
            }
            xs.Sort();
            ys.Sort();
            if (to.x < from.x) xs.Reverse();
            if (to.y < from.y) ys.Reverse();

            var points = new List<Vector2Int> { from };
            for (int i = 0; i < bends; i++) points.Add(new Vector2Int(xs[i], ys[i]));
            points.Add(to);

            for (int i = 0; i < points.Count - 1; i++)
            {
                var a = points[i];
                var b = points[i + 1];
                bool horizontalFirst = rng.Next(2) == 0;
                var corner = horizontalFirst ? new Vector2Int(b.x, a.y) : new Vector2Int(a.x, b.y);
                CarveLine(grid, a, corner);
                CarveLine(grid, corner, b);
            }
        }

        static void EnsureMinDegree(List<RectInt> rooms, List<(int, int)> edges, int minDegree)
        {
            for (int r = 0; r < rooms.Count; r++)
            {
                while (Degree(edges, r) < minDegree)
                {
                    int other = NearestNotConnected(rooms, edges, r);
                    if (other < 0) break;
                    edges.Add((r, other));
                }
            }
        }

        static int Degree(List<(int, int)> edges, int r)
        {
            int d = 0;
            foreach (var (a, b) in edges) if (a == r || b == r) d++;
            return d;
        }

        static int NearestNotConnected(List<RectInt> rooms, List<(int, int)> edges, int r)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int o = 0; o < rooms.Count; o++)
            {
                if (o == r || edges.Contains((r, o)) || edges.Contains((o, r))) continue;
                float d = Dist(rooms[r], rooms[o]);
                if (d < bestDist) { bestDist = d; best = o; }
            }
            return best;
        }

        // Число проёмов: связные группы проходимых клеток в кольце вокруг комнаты (углы кольца не считаем).
        static int CountExits(LevelGrid grid, RectInt room)
        {
            var ring = new List<Vector2Int>();
            for (int x = room.xMin; x < room.xMax; x++) ring.Add(new Vector2Int(x, room.yMax));
            for (int y = room.yMax - 1; y >= room.yMin; y--) ring.Add(new Vector2Int(room.xMax, y));
            for (int x = room.xMax - 1; x >= room.xMin; x--) ring.Add(new Vector2Int(x, room.yMin - 1));
            for (int y = room.yMin; y < room.yMax; y++) ring.Add(new Vector2Int(room.xMin - 1, y));
            int groups = 0;
            bool prev = grid.IsWalkable(ring[ring.Count - 1]);
            foreach (var c in ring)
            {
                bool w = grid.IsWalkable(c);
                if (w && !prev) groups++;
                prev = w;
            }
            if (groups == 0 && grid.IsWalkable(ring[0])) groups = 1;   // всё кольцо проходимо
            return groups;
        }

        // Страховка: срезаем одноклеточные отростки вне комнат (клетка с ≤ 1 проходимым соседом).
        static void PruneStubs(LevelGrid grid)
        {
            var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int y = 1; y < grid.Height - 1; y++)
                for (int x = 1; x < grid.Width - 1; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!grid.IsWalkable(c) || InRoom(grid, c)) continue;
                    int n = 0;
                    foreach (var d in dirs) if (grid.IsWalkable(c + d)) n++;
                    if (n <= 1) { grid.SetWalkable(c, false); changed = true; }
                }
            }
        }

        static bool InRoom(LevelGrid grid, Vector2Int c)
        {
            foreach (var r in grid.Rooms) if (r.Contains(c)) return true;
            return false;
        }

        static void CarveLine(LevelGrid grid, Vector2Int a, Vector2Int b)
        {
            var step = new Vector2Int(System.Math.Sign(b.x - a.x), System.Math.Sign(b.y - a.y));
            var c = a;
            CarveBrush(grid, c);
            while (c != b)
            {
                c += step;
                CarveBrush(grid, c);
            }
        }

        // Кисть 2×2 → ширина коридора 2. Внешняя рамка карты не трогается.
        static void CarveBrush(LevelGrid grid, Vector2Int c)
        {
            for (int dy = 0; dy <= 1; dy++)
            for (int dx = 0; dx <= 1; dx++)
            {
                var p = new Vector2Int(c.x + dx, c.y + dy);
                if (p.x >= 1 && p.y >= 1 && p.x <= grid.Width - 2 && p.y <= grid.Height - 2)
                    grid.SetWalkable(p, true);
            }
        }

        static void CarveRect(LevelGrid grid, RectInt r)
        {
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
                grid.SetWalkable(new Vector2Int(x, y), true);
        }

        // Арена босса — самая большая комната, старт игрока — самая дальняя от неё.
        static void ChooseSpecialRooms(LevelGrid grid)
        {
            int boss = 0;
            for (int i = 1; i < grid.Rooms.Count; i++)
                if (grid.Rooms[i].width * grid.Rooms[i].height > grid.Rooms[boss].width * grid.Rooms[boss].height)
                    boss = i;
            int player = boss == 0 ? 1 : 0;
            for (int i = 0; i < grid.Rooms.Count; i++)
                if (i != boss && Dist(grid.Rooms[i], grid.Rooms[boss]) > Dist(grid.Rooms[player], grid.Rooms[boss]))
                    player = i;
            grid.BossRoomIndex = boss;
            grid.PlayerRoomIndex = player;
        }
    }
}
