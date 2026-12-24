using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    // Намеренно наивная версия (материал «до» для ЛР 4): open-set в List с линейным поиском минимума,
    // словари вместо массивов, новые коллекции на каждый вызов.
    public static class Dijkstra
    {
        public static int LastExpanded;

        static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        public static List<Vector2Int> FindPath(LevelGrid g, Vector2Int start, Vector2Int goal) =>
            FindPath(g, start, goal, null);

        public static List<Vector2Int> FindPath(LevelGrid g, Vector2Int start, Vector2Int goal, List<Vector2Int> expanded)
        {
            var result = new List<Vector2Int>();
            LastExpanded = 0;
            if (!g.IsWalkable(start) || !g.IsWalkable(goal)) return result;

            var dist = new Dictionary<Vector2Int, int> { [start] = 0 };
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var open = new List<Vector2Int> { start };
            var closed = new HashSet<Vector2Int>();

            while (open.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < open.Count; i++)
                    if (dist[open[i]] < dist[open[best]]) best = i;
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
                    int nd = dist[cur] + 1;
                    if (!dist.TryGetValue(n, out int old) || nd < old)
                    {
                        dist[n] = nd;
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
    }
}
