using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    // Пол — плитка на каждую проходимую клетку и под каждым пропом; стена — блок на непроходимой клетке рядом с проходимой.
    // Остальная непроходимая область (и поле вокруг карты) — один меш «скалы» на высоте верха стен: карта всегда замкнута.
    // Одинаковая палитра стен: экземпляр материала на стену в исходном режиме, общий на оттенок в оптимизированном.
    public class LevelBuilder : MonoBehaviour
    {
        public const float WallHeight = 1.8f;
        const int OuterMargin = 20;
        readonly List<Material> wallMaterials = new List<Material>();
        Mesh rockMesh;
        readonly List<Mesh> floorMeshes = new();
        public int FloorChunksCount => floorMeshes.Count;

        void OnDestroy()
        {
            foreach (var material in wallMaterials) Destroy(material);
            if (rockMesh != null) Destroy(rockMesh);
            foreach (var mesh in floorMeshes) Destroy(mesh);
        }

        public int WallCount { get; private set; }
        public int FloorCount { get; private set; }
        public int BatchedWallCount { get; private set; }
        public int PropCount { get; private set; }
        public Transform Root { get; private set; }

        public void Build(LevelGrid g, GameConfig cfg, OptimizationSettings s)
        {
            Root = new GameObject("Level").transform;
            var floors = Child("Floor");
            var chunks = s.chunkFloor ? new FloorChunks(cfg.floorPrefab) : null;
            var walls = Child("Walls");
            var props = Child("Props");
            var tintRng = new System.Random(g.Width);
            var palette = s.staticWalls ? new Material[8] : null;

            var propCells = new HashSet<Vector2Int>();
            foreach (var p in g.Props) if (p.Blocking) propCells.Add(p.cell);

            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                var c = new Vector2Int(x, y);
                var pos = LevelGrid.CellToWorld(c);
                if (g.IsWalkable(c) || propCells.Contains(c))
                {
                    if (chunks == null) Instantiate(cfg.floorPrefab, pos, Quaternion.identity, floors);
                    else chunks.Add(c, pos);
                    FloorCount++;
                }
                else if (HasWalkableNeighbour(g, c))
                {
                    var wall = Instantiate(cfg.wallPrefab, pos, Quaternion.identity, walls);
                    var r = wall.GetComponentInChildren<Renderer>();
                    int shade = tintRng.Next(8);
                    var material = palette == null ? null : palette[shade];
                    if (material == null)
                    {
                        material = new Material(cfg.wallSharedMaterial);
                        material.color = cfg.wallSharedMaterial.color * (0.9f + shade / 70f);
                        wallMaterials.Add(material);
                        if (palette != null) palette[shade] = material;
                    }
                    r.sharedMaterial = material;
                    WallCount++;
                }
            }

            foreach (var p in g.Props)
            {
                var center = LevelGrid.CellToWorld(p.cell);
                GameObject prefab;
                Vector3 pos;
                Quaternion rot;
                switch (p.kind)
                {
                    case PropKind.WallFace:
                        // Пульт у грани стены (наполовину утоплен в стену), смотрит на пол; смещение — вдоль стены.
                        var n = new Vector3(p.facing.x, 0f, p.facing.y);
                        var along = new Vector3(-n.z, 0f, n.x);
                        prefab = cfg.wallFaceProps[p.index];
                        pos = center + n * (LevelGrid.CellSize / 2f) + along * p.offset.x;
                        rot = Quaternion.LookRotation(n);
                        break;
                    case PropKind.WallTop:
                        prefab = cfg.wallTopProps[p.index];
                        pos = center + new Vector3(p.offset.x, WallHeight, p.offset.y);
                        rot = Quaternion.Euler(0f, p.yaw, 0f);
                        break;
                    case PropKind.Decal:
                        prefab = cfg.decalProps[p.index];
                        pos = center + new Vector3(p.offset.x, 0f, p.offset.y);
                        rot = Quaternion.Euler(0f, p.yaw, 0f);
                        break;
                    default:
                        prefab = cfg.blockingProps[p.index];
                        pos = center + new Vector3(p.offset.x, 0f, p.offset.y);
                        rot = Quaternion.Euler(0f, p.yaw, 0f);
                        break;
                }
                var go = Instantiate(prefab, pos, rot, props);
                if (p.scale > 0f) go.transform.localScale *= p.scale;
                PropCount++;
            }

            chunks?.Build(floors, floorMeshes);
            BuildRock(g, propCells, cfg.rockMaterial);

            if (s.staticWalls)
            {
                StaticBatchingUtility.Combine(walls.gameObject);
                if (chunks == null) StaticBatchingUtility.Combine(floors.gameObject);
                foreach (var renderer in walls.GetComponentsInChildren<Renderer>())
                    if (renderer.isPartOfStaticBatch) BatchedWallCount++;
            }
        }

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(Root);
            return t;
        }

        // Один меш из квадов на высоте стен: все «глухие» клетки + рамка вокруг карты.
        void BuildRock(LevelGrid g, HashSet<Vector2Int> propCells, Material material)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float h = LevelGrid.CellSize / 2f;

            void Quad(float x0, float z0, float x1, float z1)
            {
                int i = verts.Count;
                verts.Add(new Vector3(x0, WallHeight, z0));
                verts.Add(new Vector3(x0, WallHeight, z1));
                verts.Add(new Vector3(x1, WallHeight, z1));
                verts.Add(new Vector3(x1, WallHeight, z0));
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                var c = new Vector2Int(x, y);
                if (g.IsWalkable(c) || propCells.Contains(c) || HasWalkableNeighbour(g, c)) continue;
                var p = LevelGrid.CellToWorld(c);
                Quad(p.x - h, p.z - h, p.x + h, p.z + h);
            }

            float min = -h, max = g.Width * LevelGrid.CellSize - h, m = OuterMargin * LevelGrid.CellSize;
            Quad(min - m, min - m, max + m, min);   // низ
            Quad(min - m, max, max + m, max + m);   // верх
            Quad(min - m, min, min, max);           // лево
            Quad(max, min, max + m, max);           // право

            var mesh = rockMesh = new Mesh { name = "Rock", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Rock");
            go.transform.SetParent(Root);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static bool HasWalkableNeighbour(LevelGrid g, Vector2Int c)
        {
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if ((dx != 0 || dy != 0) && g.IsWalkable(c + new Vector2Int(dx, dy)))
                    return true;
            return false;
        }
    }
}
