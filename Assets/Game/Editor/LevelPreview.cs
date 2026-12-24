using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DungeonShooter.EditorTools
{
    // Собирает уровень во временной сцене и сохраняет два скриншота: карта сверху и вид игровой камеры.
    // CLI: Unity -batchmode -projectPath … -executeMethod DungeonShooter.EditorTools.LevelPreview.CaptureCli -seed 42 -quit
    public static class LevelPreview
    {
        const string OutDir = "Docs/Preview";

        [MenuItem("DungeonShooter/Capture Level Preview")]
        public static void CaptureMenu() => Capture(42);

        public static void CaptureCli()
        {
            int seed = 42;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-seed") int.TryParse(args[i + 1], out seed);
            Capture(seed);
        }

        static void Capture(int seed)
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Settings/GameConfig.asset");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Settings/GameConfig.asset");

            var settings = ScriptableObject.CreateInstance<OptimizationSettings>();
            settings.staticWalls = true;   // в редакторе renderer.material даёт предупреждения — для превью общий материал

            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            var grid = LevelGenerator.Generate(config.mapSize, seed);
            LevelDecorator.Decorate(grid, seed, GameManager.KindsOf(config));
            var builder = new GameObject("Builder").AddComponent<LevelBuilder>();
            builder.Build(grid, config, settings);

            // Сущности для наглядности: игрок в стартовой комнате, враги рядом, босс на арене.
            var start = LevelGrid.CellToWorld(grid.PlayerStartCell);
            var player = (Player)PrefabUtility.InstantiatePrefab(config.playerPrefab);
            player.transform.position = start;
            player.transform.rotation = Quaternion.Euler(0f, 150f, 0f);
            var anim = player.GetComponentInChildren<Animator>();
            if (anim != null) { anim.Rebind(); anim.Update(0.1f); }   // поза Idle вместо T-позы
            Place(config.chaserPrefab, grid, grid.PlayerStartCell + new Vector2Int(3, 1));
            Place(config.fastPrefab, grid, grid.PlayerStartCell + new Vector2Int(-2, 2));
            Place(config.shooterPrefab, grid, grid.PlayerStartCell + new Vector2Int(2, -2));
            Place(config.turretPrefab, grid, grid.PlayerStartCell + new Vector2Int(-3, -2));
            Place(config.bossPrefab, grid, grid.BossCell);
            for (int i = 0; i < 12; i++)
            {
                var b = (Projectile)PrefabUtility.InstantiatePrefab(config.enemyBulletPrefab);
                b.transform.position = LevelGrid.CellToWorld(grid.PlayerStartCell + new Vector2Int(-3, -2)) + Vector3.up * 1.2f +
                                       BulletPatterns.DirFromAngle(i * 30f) * (1.5f + i * 0.25f);
            }

            Directory.CreateDirectory(OutDir);

            // 1. Карта сверху (ортографическая камера на всю карту).
            float extent = config.mapSize * LevelGrid.CellSize;
            var top = NewCamera("Top");
            top.orthographic = true;
            top.orthographicSize = extent / 2f + 2f;
            top.transform.position = new Vector3(extent / 2f - 1f, 80f, extent / 2f - 1f);
            top.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Save(top, 2048, 2048, $"{OutDir}/map_seed{seed}.png");

            // 2. Игровой ракурс (те же offset и FOV, что в сцене Game).
            var game = NewCamera("Game");
            game.fieldOfView = 50f;
            game.transform.position = start + new Vector3(0f, 15f, -8.5f);   // = CameraFollow.offset
            game.transform.LookAt(start);
            Save(game, 1920, 1080, $"{OutDir}/game_seed{seed}.png");

            Debug.Log($"[LevelPreview] seed {seed}: rooms {grid.Rooms.Count}, walkable {grid.CountWalkable()}, " +
                      $"walls {builder.WallCount}, floor {builder.FloorCount}, props {builder.PropCount} → {Path.GetFullPath(OutDir)}");
        }

        static void Place(Enemy prefab, LevelGrid grid, Vector2Int cell)
        {
            if (!grid.IsWalkable(cell)) return;
            var e = (Enemy)PrefabUtility.InstantiatePrefab(prefab);
            e.transform.position = LevelGrid.CellToWorld(cell);
            e.transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // лицом к камере
        }

        static Camera NewCamera(string name)
        {
            var cam = new GameObject(name).AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
            cam.farClipPlane = 300f;
            return cam;
        }

        static void Save(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
