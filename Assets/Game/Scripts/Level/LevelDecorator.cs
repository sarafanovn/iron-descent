using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    // Расставляет окружение так, чтобы оно не выглядело «по линейке»:
    //  • блокирующие пропы — группами по 1–4, и у стен, и посреди комнат, с произвольным поворотом, сдвигом и масштабом;
    //  • разметка на полу — в комнатах и коридорах;
    //  • на верху стен — трубы, ящики, шестерни; на гранях стен, обращённых к полу, — экраны и панели.
    // Блокирующий проп ставится, только если все проходимые клетки остаются связными и выходы из комнат свободны.
    public static class LevelDecorator
    {
        static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        public struct Kinds { public int blocking, decal, wallTop, wallFace; }

        public static void Decorate(LevelGrid g, int seed, Kinds kinds)
        {
            var rng = new System.Random(seed * 31 + 7);
            var roomOf = BuildRoomMap(g);

            for (int r = 0; r < g.Rooms.Count; r++)
            {
                if (r == g.PlayerRoomIndex) continue;   // стартовая комната почти пустая
                var room = g.Rooms[r];
                if (kinds.blocking > 0) PlaceClusters(g, room, roomOf, rng, kinds.blocking);
            }

            if (kinds.decal > 0) PlaceDecals(g, rng, kinds.decal);
            if (kinds.wallTop > 0 || kinds.wallFace > 0) PlaceWallProps(g, roomOf, rng, kinds);
        }

        static void PlaceClusters(LevelGrid g, RectInt room, int[,] roomOf, System.Random rng, int kinds)
        {
            int area = room.width * room.height;
            int clusters = Mathf.Clamp(area / 25 + rng.Next(0, 2), 1, 5);
            for (int k = 0; k < clusters; k++)
            {
                // Половина групп — у стены, половина — внутри комнаты.
                bool atWall = rng.NextDouble() < 0.5;
                Vector2Int center = atWall
                    ? RandomEdgeCell(room, rng)
                    : new Vector2Int(rng.Next(room.xMin + 1, room.xMax - 1), rng.Next(room.yMin + 1, room.yMax - 1));
                int size = rng.Next(1, 5);
                int kind = rng.Next(kinds);   // в группе преобладает один тип — выглядит как склад/цех
                var cell = center;
                for (int i = 0; i < size; i++)
                {
                    if (TryBlock(g, roomOf, cell))
                    {
                        g.Props.Add(new PropPlacement
                        {
                            cell = cell,
                            kind = PropKind.Blocking,
                            index = rng.NextDouble() < 0.7 ? kind : rng.Next(kinds),
                            yaw = (float)rng.NextDouble() * 360f,
                            offset = new Vector2(Jitter(rng, 0.25f), Jitter(rng, 0.25f)),
                            scale = 0.85f + (float)rng.NextDouble() * 0.3f,
                        });
                    }
                    cell += Dirs[rng.Next(4)];
                }
            }
        }

        static bool TryBlock(LevelGrid g, int[,] roomOf, Vector2Int c)
        {
            if (!g.IsWalkable(c) || roomOf[c.x, c.y] < 0) return false;
            // Рядом с выходом из комнаты (коридорная клетка в радиусе 2) ничего не ставим.
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                var n = c + new Vector2Int(dx, dy);
                if (g.IsWalkable(n) && roomOf[n.x, n.y] < 0) return false;
            }
            g.SetWalkable(c, false);
            if (IsConnected(g)) return true;
            g.SetWalkable(c, true);
            return false;
        }

        static void PlaceDecals(LevelGrid g, System.Random rng, int kinds)
        {
            for (int y = 1; y < g.Height - 1; y++)
            for (int x = 1; x < g.Width - 1; x++)
            {
                var c = new Vector2Int(x, y);
                if (!g.IsWalkable(c) || rng.NextDouble() > 0.035) continue;
                g.Props.Add(new PropPlacement
                {
                    cell = c,
                    kind = PropKind.Decal,
                    index = rng.Next(kinds),
                    yaw = (float)rng.NextDouble() * 360f,
                    offset = new Vector2(Jitter(rng, 0.4f), Jitter(rng, 0.4f)),
                    scale = 0.8f + (float)rng.NextDouble() * 0.4f,
                });
            }
        }

        static void PlaceWallProps(LevelGrid g, int[,] roomOf, System.Random rng, Kinds kinds)
        {
            for (int y = 1; y < g.Height - 1; y++)
            for (int x = 1; x < g.Width - 1; x++)
            {
                var c = new Vector2Int(x, y);
                if (g.IsWalkable(c) || g.IsBlockingProp(c)) continue;

                // Грань стены, смотрящая на пол комнаты: экран/панель.
                if (kinds.wallFace > 0)
                {
                    foreach (var d in Dirs)
                    {
                        var n = c + d;
                        if (!g.IsWalkable(n) || roomOf[n.x, n.y] < 0 || rng.NextDouble() > 0.07) continue;
                        g.Props.Add(new PropPlacement
                        {
                            cell = c,
                            kind = PropKind.WallFace,
                            index = rng.Next(kinds.wallFace),
                            facing = d,
                            offset = new Vector2(Jitter(rng, 0.4f), 0f),
                            scale = 0.9f + (float)rng.NextDouble() * 0.2f,
                        });
                        break;
                    }
                }

                // Верх стены у прохода: трубы, ящики, шестерни — ломают ровную линию стен сверху.
                if (kinds.wallTop > 0 && HasWalkable4(g, c) && rng.NextDouble() < 0.09)
                {
                    g.Props.Add(new PropPlacement
                    {
                        cell = c,
                        kind = PropKind.WallTop,
                        index = rng.Next(kinds.wallTop),
                        yaw = rng.Next(4) * 90f + Jitter(rng, 12f),
                        offset = new Vector2(Jitter(rng, 0.3f), Jitter(rng, 0.3f)),
                        scale = 0.8f + (float)rng.NextDouble() * 0.4f,
                    });
                }
            }
        }

        static bool HasWalkable4(LevelGrid g, Vector2Int c)
        {
            foreach (var d in Dirs) if (g.IsWalkable(c + d)) return true;
            return false;
        }

        static int[,] BuildRoomMap(LevelGrid g)
        {
            var map = new int[g.Width, g.Height];
            for (int x = 0; x < g.Width; x++)
            for (int y = 0; y < g.Height; y++)
                map[x, y] = -1;
            for (int r = 0; r < g.Rooms.Count; r++)
            {
                var room = g.Rooms[r];
                for (int y = room.yMin; y < room.yMax; y++)
                for (int x = room.xMin; x < room.xMax; x++)
                    map[x, y] = r;
            }
            return map;
        }

        static Vector2Int RandomEdgeCell(RectInt room, System.Random rng)
        {
            switch (rng.Next(4))
            {
                case 0: return new Vector2Int(rng.Next(room.xMin, room.xMax), room.yMin);
                case 1: return new Vector2Int(rng.Next(room.xMin, room.xMax), room.yMax - 1);
                case 2: return new Vector2Int(room.xMin, rng.Next(room.yMin, room.yMax));
                default: return new Vector2Int(room.xMax - 1, rng.Next(room.yMin, room.yMax));
            }
        }

        static float Jitter(System.Random rng, float amount) => ((float)rng.NextDouble() * 2f - 1f) * amount;

        static bool IsConnected(LevelGrid g)
        {
            var start = g.PlayerStartCell;
            var seen = new HashSet<Vector2Int> { start };
            var q = new Queue<Vector2Int>();
            q.Enqueue(start);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (g.IsWalkable(n) && seen.Add(n)) q.Enqueue(n);
                }
            }
            return seen.Count == g.CountWalkable();
        }
    }
}
