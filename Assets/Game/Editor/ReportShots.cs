using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DungeonShooter.EditorTools
{
    // Материалы для отчётов, которые не требуют Play Mode:
    //  • LodShots — один робот на каждом уровне LOD (Docs/Results/lod/*.png) + число треугольников;
    //  • MicroBench — микро-замеры кэширования (Docs/Results/micro.md).
    // CLI: Unity -batchmode -quit -projectPath … -executeMethod DungeonShooter.EditorTools.ReportShots.RunCli
    public static class ReportShots
    {
        const string LodDir = "Docs/Results/lod";

        public static void RunCli()
        {
            LodShots();
            MicroBench();
        }

        // ---------- LOD ----------

        static void LodShots()
        {
            Directory.CreateDirectory(LodDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.93f, 0.94f, 0.96f);
            cam.fieldOfView = 30f;
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);

            var rows = new List<string[]> { new[] { "Модель", "LOD0, треуг.", "LOD1, треуг.", "LOD2, треуг.", "LOD1 / LOD0", "LOD2 / LOD0" } };
            foreach (var name in new[] { "Chaser", "Shooter", "Boss" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Prefabs/{name}.prefab");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.rotation = Quaternion.Euler(0f, 200f, 0f);
                var group = go.GetComponentInChildren<LODGroup>();
                var bounds = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                float dist = bounds.extents.magnitude / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                cam.transform.position = bounds.center + new Vector3(0f, 0.35f, 1f).normalized * dist;
                cam.transform.LookAt(bounds.center);

                var lods = group.GetLODs();
                var tris = new int[lods.Length];
                for (int i = 0; i < lods.Length; i++)
                {
                    foreach (var r in lods[i].renderers)
                    {
                        var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                        if (mesh != null) tris[i] += (int)(mesh.GetIndexCount(0) / 3);
                        for (int sm = 1; mesh != null && sm < mesh.subMeshCount; sm++) tris[i] += (int)(mesh.GetIndexCount(sm) / 3);
                    }
                    // ForceLOD в редакторе без Play Mode ненадёжен — просто оставляем включёнными только рендереры уровня i.
                    for (int j = 0; j < lods.Length; j++)
                        foreach (var r in lods[j].renderers) r.enabled = j == i;
                    group.enabled = false;
                    Save(cam, $"{LodDir}/{name}_LOD{i}.png", 900, 900);
                }
                rows.Add(new[] { name, tris[0].ToString(), tris[1].ToString(), tris[2].ToString(),
                                 (100f * tris[1] / tris[0]).ToString("0") + " %", (100f * tris[2] / tris[0]).ToString("0") + " %" });
                Object.DestroyImmediate(go);
            }
            BenchReport.Save("lod.md", "ЛР 3 — уровни детализации моделей",
                "Модели роботов с тремя уровнями LOD (упрощение в Blender, модификатор Decimate 0.4 и 0.12). Снимки — lod/*.png.", rows);
        }

        static void Save(Camera cam, string path, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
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

        // ---------- Микро-замеры ----------

        static void MicroBench()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            // Немного «мусора» в сцене, чтобы поиск по сцене был похож на игровой.
            for (int i = 0; i < 300; i++) new GameObject("Filler" + i).AddComponent<BoxCollider>();
            var target = new GameObject("Target");
            var health = target.AddComponent<Health>();

            var settings = ScriptableObject.CreateInstance<OptimizationSettings>();
            Opt.UseForBench(settings);

            var rows = new List<string[]> { new[] { "Операция", "Вызовов", "Наивно, мс", "Мусор наивно, КБ", "Оптимизировано, мс", "Мусор опт., КБ", "Ускорение" } };
            void Row(string title, int n, System.Action naive, System.Action optimized)
            {
                naive(); optimized();   // прогрев JIT
                var (tn, an) = Measure(naive);
                var (to, ao) = Measure(optimized);
                rows.Add(new[] { title, n.ToString(), tn.ToString("0.00"), (an / 1024.0).ToString("0"), to.ToString("0.00"),
                                 (ao / 1024.0).ToString("0"), "×" + (tn / System.Math.Max(to, 1e-3)).ToString("0") });
            }

            const int N = 100000;
            Health cached = health;
            Row("GetComponent<Health>() / поле", N,
                () => { for (int i = 0; i < N; i++) _ = target.GetComponent<Health>(); },
                () => { for (int i = 0; i < N; i++) _ = cached; });
            var mainCam = Camera.main;
            Row("Camera.main / поле", N,
                () => { for (int i = 0; i < N; i++) _ = Camera.main; },
                () => { for (int i = 0; i < N; i++) _ = mainCam; });
            const int F = 2000;
            Row("FindAnyObjectByType<Health>() / поле", F,
                () => { for (int i = 0; i < F; i++) _ = Object.FindAnyObjectByType<Health>(); },
                () => { for (int i = 0; i < F; i++) _ = cached; });

            const int R = 20000;
            Row("Кольцо из 36 направлений (Sin/Cos + массив / таблица)", R,
                () => { settings.precomputedPatterns = false; for (int i = 0; i < R; i++) BulletPatterns.RingInto(36, i * 0.37f, 0); },
                () => { settings.precomputedPatterns = true; for (int i = 0; i < R; i++) BulletPatterns.RingInto(36, i * 0.37f, 0); });

            const int S = 20000;
            var sb = new StringBuilder(256);
            string text = null;
            Row("Строка статистики (конкатенация / StringBuilder)", S,
                () => { for (int i = 0; i < S; i++) text = "FPS  " + (60f + i % 7).ToString("0") + "  кадр  " + (16.6f).ToString("0.0") + " мс  враги  " + i % 40 + " / 60"; },
                () => { for (int i = 0; i < S; i++) { sb.Clear(); sb.Append("FPS  ").Append(60 + i % 7).Append("  кадр  ").Append(16.6f).Append(" мс  враги  ").Append(i % 40).Append(" / 60"); } });

            // Многопоточность (ЛР 2): независимые запросы поиска пути для нескольких противников — в одном потоке и через Parallel.For.
            // Наивные Dijkstra/A* используют только локальные коллекции, карта только читается — вызовы потокобезопасны.
            rows.Add(new[] { "" });
            rows.Add(new[] { "Задача", "Запросов", "1 поток, мс", "Parallel.For, мс", "Ускорение", "Ядер CPU" });
            var grid = LevelGenerator.Generate(121, 12345);
            var rng = new System.Random(5);
            var pairs = new List<(Vector2Int, Vector2Int)>();
            while (pairs.Count < 200)
            {
                var a = new Vector2Int(rng.Next(1, 120), rng.Next(1, 120));
                var b = new Vector2Int(rng.Next(1, 120), rng.Next(1, 120));
                if (grid.IsWalkable(a) && grid.IsWalkable(b)) pairs.Add((a, b));
            }
            void Threads(string title, System.Func<LevelGrid, Vector2Int, Vector2Int, List<Vector2Int>> find)
            {
                find(grid, pairs[0].Item1, pairs[0].Item2);
                var sw = Stopwatch.StartNew();
                foreach (var (a, b) in pairs) find(grid, a, b);
                double single = sw.Elapsed.TotalMilliseconds;
                System.Threading.Tasks.Parallel.For(0, 8, i => find(grid, pairs[i].Item1, pairs[i].Item2));   // прогрев пула потоков
                sw.Restart();
                System.Threading.Tasks.Parallel.For(0, pairs.Count, i => find(grid, pairs[i].Item1, pairs[i].Item2));
                double parallel = sw.Elapsed.TotalMilliseconds;
                rows.Add(new[] { title, pairs.Count.ToString(), single.ToString("0.0"), parallel.ToString("0.0"),
                                 "×" + (single / parallel).ToString("0.0"), System.Environment.ProcessorCount.ToString() });
            }
            Threads("Dijkstra, карта 121×121", Dijkstra.FindPath);
            Threads("A* наивный, карта 121×121", AStar.FindPathNaive);

            BenchReport.Save("micro.md", "ЛР 1, 2 — микро-замеры кэширования",
                "Редактор Unity, одна и та же операция N раз подряд; время — Stopwatch, память — GC.GetAllocatedBytesForCurrentThread. " +
                "В сцене 300 лишних объектов. «Мусор» — байты, выделенные в управляемой куче (их потом собирает GC). " +
                "Вторая таблица — 200 независимых запросов поиска пути в одном потоке и параллельно (System.Threading.Tasks.Parallel.For).", rows);
            Debug.Log("[Report] text sample: " + text?.Length);
            Opt.UseForBench(null);
        }

        static (double ms, long bytes) Measure(System.Action a)
        {
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            var sw = Stopwatch.StartNew();
            a();
            sw.Stop();
            return (sw.Elapsed.TotalMilliseconds, System.GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
