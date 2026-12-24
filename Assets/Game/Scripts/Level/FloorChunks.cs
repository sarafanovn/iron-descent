using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonShooter
{
    // У плиток Floor нет поведения и коллайдеров. Препятствия остаются отдельными объектами.
    internal sealed class FloorChunks
    {
        const int Side = 8;
        readonly MeshFilter template;
        readonly Material material;
        readonly Dictionary<Vector2Int, List<CombineInstance>> groups = new();

        public FloorChunks(GameObject prefab)
        {
            template = prefab.GetComponentInChildren<MeshFilter>();
            material = template.GetComponent<MeshRenderer>().sharedMaterial;
        }

        public void Add(Vector2Int cell, Vector3 position)
        {
            var key = new Vector2Int(cell.x / Side, cell.y / Side);
            if (!groups.TryGetValue(key, out var tiles))
                groups.Add(key, tiles = new List<CombineInstance>(Side * Side));
            tiles.Add(new CombineInstance
            {
                mesh = template.sharedMesh,
                transform = Matrix4x4.Translate(position) * template.transform.localToWorldMatrix
            });
        }

        public void Build(Transform parent, List<Mesh> owned)
        {
            foreach (var group in groups)
            {
                var mesh = new Mesh { name = $"Floor {group.Key.x}:{group.Key.y}" };
                owned.Add(mesh);
                mesh.CombineMeshes(group.Value.ToArray(), true, true);
                if (mesh.vertexCount != group.Value.Count * template.sharedMesh.vertexCount)
                    throw new System.InvalidOperationException("Не вся геометрия плиток попала в сетку пола");
                mesh.UploadMeshData(true);
                var chunk = new GameObject(mesh.name);
                chunk.transform.SetParent(parent, false);
                chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = chunk.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                // Пол на нулевой высоте принимает тени, под полом нет видимой геометрии.
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
        }
    }
}
