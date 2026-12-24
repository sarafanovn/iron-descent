using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    // A* на сетке с 4-связностью и манхэттенской эвристикой. Две реализации для сравнения (ЛР 4):
    //  • Naive — как наивный Dijkstra (List-open-set с линейным поиском минимума, словари, новые коллекции на вызов);
    //  • Optimized — бинарная куча, плоские массивы, переиспользуемые буферы, «поколения» вместо очистки массивов.
    public static class AStar
    {
        public static int LastExpanded;

        static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        static int Heuristic(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        // ---------- Наивная версия ----------

        public static List<Vector2Int> FindPathNaive(LevelGrid g, Vector2Int start, Vector2Int goal) =>
            FindPathNaive(g, start, goal, null);

        public static List<Vector2Int> FindPathNaive(LevelGrid g, Vector2Int start, Vector2Int goal, List<Vector2Int> expanded)
        {
            var result = new List<Vector2Int>();
            LastExpanded = 0;
            if (!g.IsWalkable(start) || !g.IsWalkable(goal)) return result;

            var gScore = new Dictionary<Vector2Int, int> { [start] = 0 };
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var open = new List<Vector2Int> { start };
            var closed = new HashSet<Vector2Int>();

            while (open.Count > 0)
            {
                int best = 0, bestF = int.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    int f = gScore[open[i]] + Heuristic(open[i], goal);
                    if (f < bestF) { bestF = f; best = i; }
                }
                var cur = open[best];
                open.RemoveAt(best);
                if (!closed.Add(cur)) continue;
                LastExpanded++;
                expanded?.Add(cur);
                if (cur == goal) break;

                foreach (var d in Dirs)
                {
                    var n = cur + d;
                    if (!g.IsWalkable(n) || closed.Contains(n)) continue;
                    int ng = gScore[cur] + 1;
                    if (!gScore.TryGetValue(n, out int old) || ng < old)
                    {
                        gScore[n] = ng;
                        prev[n] = cur;
                        open.Add(n);
                    }
                }
            }

            if (!closed.Contains(goal)) return result;
            for (var c = goal; c != start; c = prev[c]) result.Add(c);
            result.Add(start);
            result.Reverse();
            return result;
        }

        // ---------- Оптимизированная версия ----------

        // Буферы на всю сетку, переиспользуются между вызовами. Клетка «посещена в этом поиске», если stamp[i] == generation.
        static int[] gCost, parent, stamp, closedStamp;
        static int generation, bufferSize;
        // Бинарная куча: индекс клетки + её f на момент добавления. Приоритет хранится в самом элементе:
        // одна клетка может лежать в куче несколько раз (с разным f), устаревшие копии отсеиваются через closedStamp.
        static int[] heap, heapF;
        static int heapCount;
        static readonly List<Vector2Int> SharedResult = new List<Vector2Int>(256);

        static void EnsureBuffers(int size)
        {
            if (bufferSize >= size) return;
            bufferSize = size;
            gCost = new int[size];
            parent = new int[size];
            stamp = new int[size];
            closedStamp = new int[size];
            heap = new int[size * 4];
            heapF = new int[size * 4];
            generation = 0;
        }

        // Возвращает общий список (не хранить! — Pathfinder копирует его при кэшировании).
        public static List<Vector2Int> FindPathOptimized(LevelGrid g, Vector2Int start, Vector2Int goal) =>
            FindPathOptimized(g, start, goal, null);

        public static List<Vector2Int> FindPathOptimized(LevelGrid g, Vector2Int start, Vector2Int goal, List<Vector2Int> expanded)
        {
            SharedResult.Clear();
            LastExpanded = 0;
            if (!g.IsWalkable(start) || !g.IsWalkable(goal)) return SharedResult;

            int w = g.Width;
            EnsureBuffers(g.Width * g.Height);
            generation++;
            if (generation == int.MaxValue) { System.Array.Clear(stamp, 0, stamp.Length); System.Array.Clear(closedStamp, 0, closedStamp.Length); generation = 1; }

            int s = start.y * w + start.x, t = goal.y * w + goal.x;
            gCost[s] = 0;
            parent[s] = -1;
            stamp[s] = generation;
            heapCount = 0;
            Push(s, Heuristic(start, goal));

            bool found = false;
            while (heapCount > 0)
            {
                int cur = Pop();
                if (closedStamp[cur] == generation) continue;
                closedStamp[cur] = generation;
                LastExpanded++;
                expanded?.Add(new Vector2Int(cur % w, cur / w));
                if (cur == t) { found = true; break; }

                int cx = cur % w, cy = cur / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + (k == 2 ? -1 : k == 3 ? 1 : 0);
                    int ny = cy + (k == 0 ? 1 : k == 1 ? -1 : 0);
                    var nc = new Vector2Int(nx, ny);
                    if (!g.IsWalkable(nc)) continue;
                    int n = ny * w + nx;
                    if (closedStamp[n] == generation) continue;
                    int ng = gCost[cur] + 1;
                    if (stamp[n] != generation || ng < gCost[n])
                    {
                        stamp[n] = generation;
                        gCost[n] = ng;
                        parent[n] = cur;
                        Push(n, ng + Mathf.Abs(nx - goal.x) + Mathf.Abs(ny - goal.y));
                    }
                }
            }

            if (!found) return SharedResult;
            for (int c = t; c != -1; c = parent[c]) SharedResult.Add(new Vector2Int(c % w, c / w));
            SharedResult.Reverse();
            return SharedResult;
        }

        static void Push(int cell, int f)
        {
            if (heapCount >= heap.Length)
            {
                System.Array.Resize(ref heap, heap.Length * 2);
                System.Array.Resize(ref heapF, heapF.Length * 2);
            }
            int i = heapCount++;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (heapF[p] <= f) break;
                heap[i] = heap[p];
                heapF[i] = heapF[p];
                i = p;
            }
            heap[i] = cell;
            heapF[i] = f;
        }

        static int Pop()
        {
            int top = heap[0];
            int last = heap[--heapCount];
            int lastF = heapF[heapCount];
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1;
                if (l >= heapCount) break;
                int r = l + 1;
                int m = r < heapCount && heapF[r] < heapF[l] ? r : l;
                if (heapF[m] >= lastF) break;
                heap[i] = heap[m];
                heapF[i] = heapF[m];
                i = m;
            }
            heap[i] = last;
            heapF[i] = lastF;
            return top;
        }
    }
}
