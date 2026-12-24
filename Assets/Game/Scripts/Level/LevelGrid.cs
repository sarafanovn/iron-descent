using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    public enum PropKind { Blocking, Decal, WallTop, WallFace }

    public struct PropPlacement
    {
        public Vector2Int cell;
        public PropKind kind;
        public int index;          // индекс префаба в соответствующем массиве GameConfig
        public float yaw;
        public Vector2 offset;     // смещение от центра клетки, м (чтобы не стояло по сетке)
        public float scale;
        public Vector2Int facing;  // для WallFace: направление от стены в сторону пола

        public bool Blocking => kind == PropKind.Blocking;
    }

    public class LevelGrid
    {
        public const float CellSize = 2f;

        public readonly int Width;
        public readonly int Height;
        public readonly List<RectInt> Rooms = new List<RectInt>();
        public int BossRoomIndex;
        public int PlayerRoomIndex;

        // Декорации окружения. Блокирующие стоят в непроходимых клетках (укрытия), декали — на полу.
        public readonly List<PropPlacement> Props = new List<PropPlacement>();

        readonly bool[] walkable;

        public LevelGrid(int width, int height)
        {
            Width = width;
            Height = height;
            walkable = new bool[width * height];
        }

        public Vector2Int PlayerStartCell => RoomCenter(Rooms[PlayerRoomIndex]);
        public Vector2Int BossCell => RoomCenter(Rooms[BossRoomIndex]);

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Width && c.y < Height;

        public bool IsWalkable(Vector2Int c) => InBounds(c) && walkable[c.y * Width + c.x];

        public void SetWalkable(Vector2Int c, bool value)
        {
            if (InBounds(c)) walkable[c.y * Width + c.x] = value;
        }

        public bool IsBlockingProp(Vector2Int c)
        {
            foreach (var p in Props) if (p.Blocking && p.cell == c) return true;
            return false;
        }

        public int CountWalkable()
        {
            int n = 0;
            foreach (var w in walkable) if (w) n++;
            return n;
        }

        public static Vector3 CellToWorld(Vector2Int c) => new Vector3(c.x * CellSize, 0f, c.y * CellSize);

        public static Vector2Int WorldToCell(Vector3 p) =>
            new Vector2Int(Mathf.RoundToInt(p.x / CellSize), Mathf.RoundToInt(p.z / CellSize));

        public static Vector2Int RoomCenter(RectInt r) => new Vector2Int(r.x + r.width / 2, r.y + r.height / 2);
    }
}
