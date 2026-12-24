using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static DungeonShooter.EditorTools.SetupUtil;

namespace DungeonShooter.EditorTools
{
    // Сборка сцен главного меню и стендов лабораторных + запекание освещения/occlusion для Graphics Test.
    public static class SceneBuilders
    {
        const string Scenes = Root + "/Scenes";
        const string BotLods = "Assets/Imported/Robot Enemy/LOD";
        static readonly string[] BotNames = { "Bot_A", "Bot_B", "Bot_C", "Bot_D", "Bot_E", "Bot_F" };

        public static string[] BuildOrder => new[]
        {
            $"{Scenes}/MainMenu.unity", $"{Scenes}/Game.unity", $"{Scenes}/GraphicsTest.unity",
            $"{Scenes}/PathBench.unity", $"{Scenes}/PoolBench.unity", $"{Scenes}/AssetStreamTest.unity",
        };

        public static void BuildAll()
        {
            ConfigureStreamAssets();
            EnableAdditionalLightShadows();
            RebuildBenchmarkScreens();
            BuildAssetStream();
            BuildGraphicsTest();
            BakeGraphicsTest();   // лайтмапы + occlusion (~30 с), иначе пресет Baked и occlusion culling не работают
            var list = new List<EditorBuildSettingsScene>();
            foreach (var s in BuildOrder) list.Add(new EditorBuildSettingsScene(s, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        [MenuItem("DungeonShooter/Rebuild Benchmark Screens")]
        public static void RebuildBenchmarkScreens()
        {
            BuildMainMenu();
            BuildPathBench();
            BuildPoolBench();
        }

        static void NewScene(Color background, out Camera cam)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            camGo.AddComponent<AudioListener>();
        }

        static void Save(string name) => EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), $"{Scenes}/{name}.unity");

        // ---------- Меню и простые стенды ----------

        static void BuildMainMenu()
        {
            NewScene(new Color(0.04f, 0.045f, 0.06f), out _);
            UiBuilder.BuildMainMenu();
            Save("MainMenu");
        }

        static void BuildPathBench()
        {
            NewScene(new Color(0.05f, 0.055f, 0.07f), out _);
            var bench = new GameObject("PathBench").AddComponent<PathBench>();
            UiBuilder.BuildPathBenchUi(bench);
            Save("PathBench");
        }

        static void BuildPoolBench()
        {
            NewScene(new Color(0.03f, 0.03f, 0.04f), out var cam);
            cam.transform.position = new Vector3(-9f, 30f, -16f);   // центр шторма — правее панели UI
            cam.transform.LookAt(new Vector3(-9f, 0f, 0f));
            cam.fieldOfView = 55f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            AddPostFx();
            AddSun(1f, LightShadows.None, LightmapBakeType.Realtime);
            AddFloor(60f, "PoolBenchFloor");

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>($"{Root}/Settings/GameConfig.asset");
            var bench = new GameObject("PoolBench").AddComponent<PoolBench>();
            bench.config = config;
            UiBuilder.BuildPoolBenchUi(bench);
            Save("PoolBench");
        }

        static void BuildAssetStream()
        {
            NewScene(new Color(0.05f, 0.055f, 0.07f), out _);
            var bench = new GameObject("AssetStreamBench").AddComponent<AssetStreamBench>();
            UiBuilder.BuildAssetStreamUi(bench);
            Save("AssetStreamTest");
        }

        static void AddPostFx()
        {
            var volume = new GameObject("PostFX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{Root}/Settings/PostFX.asset");
        }

        static Light AddSun(float intensity, LightShadows shadows, LightmapBakeType bake, string name = "Sun")
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.shadows = shadows;
            l.lightmapBakeType = bake;
            l.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            return l;
        }

        static GameObject AddFloor(float size, string materialName)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "Floor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = new Vector3(size, size, 1f);
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Floor.mat");
            var m = Mat(materialName, baseMat.shader, Color.white);
            m.CopyPropertiesFromMaterial(baseMat);
            m.SetTextureScale("_BaseMap", new Vector2(size / LevelGrid.CellSize, size / LevelGrid.CellSize));
            floor.GetComponent<Renderer>().sharedMaterial = m;
            return floor;
        }

        // ---------- Graphics Test (ЛР 3) ----------

        const int Blocks = 5;         // кварталов по стороне
        const int BlockCells = 5;     // квартал 5×5 клеток по 2 м = 10 м
        const float Street = 8f;      // ширина улицы
        const int RobotCount = 400;

        static float BlockSize => BlockCells * LevelGrid.CellSize;
        static float CitySize => Blocks * BlockSize + (Blocks + 1) * Street;
        static float Origin => -CitySize / 2f;
        static float StreetCenter(int i) => Origin + Street / 2f + i * (BlockSize + Street);
        static float BlockMin(int i) => Origin + Street + i * (BlockSize + Street);

        static void BuildGraphicsTest()
        {
            NewScene(new Color(0.35f, 0.42f, 0.5f), out var cam);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 60f;
            cam.farClipPlane = 250f;
            cam.useOcclusionCulling = false;

            var floor = AddFloor(CitySize + 20f, "GraphicsFloor");
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic |
                                                          StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);

            var wallMat = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Wall.mat");
            var staticWalls = BuildCity("StaticWalls", wallMat, true);
            var dynamicWalls = BuildCity("DynamicWalls", wallMat, false);
            dynamicWalls.SetActive(false);

            var robotsRoot = new GameObject("Robots").transform;
            var rng = new System.Random(4242);
            var groups = new List<LODGroup>();
            var mats = new HashSet<Material> { wallMat };
            for (int i = 0; i < RobotCount; i++)
            {
                var pos = RandomStreetPoint(rng);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{BotLods}/{BotNames[rng.Next(BotNames.Length)]}_LODs.fbx");
                var holder = new GameObject("Robot" + i);
                holder.transform.SetParent(robotsRoot, false);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                model.transform.SetParent(holder.transform, false);
                FitHeight(model, 1.2f + (float)rng.NextDouble() * 1.2f);
                holder.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rng.Next(360), 0f));
                var lod = model.GetComponentInChildren<LODGroup>();
                if (lod != null)
                {
                    SetLodHeights(lod, 0.25f, 0.08f, 0.01f);
                    groups.Add(lod);
                }
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m);
            }

            // Источники: 16 на перекрёстках — realtime-набор и такой же baked-набор (для лайтмапов).
            var realtimeRoot = new GameObject("RealtimeLights").transform;
            var bakedRoot = new GameObject("BakedLights").transform;
            var points = new List<Light>();
            int k = 0;
            for (int ix = 0; ix <= Blocks; ix++)
            for (int iz = 0; iz <= Blocks; iz++)
            {
                if ((ix + iz) % 2 != 0 || k >= 16) continue;
                var p = new Vector3(StreetCenter(ix), 3.2f, StreetCenter(iz));
                var color = k % 2 == 0 ? new Color(1f, 0.75f, 0.5f) : new Color(0.55f, 0.75f, 1f);
                points.Add(PointLight(realtimeRoot, p, color, LightmapBakeType.Realtime));
                PointLight(bakedRoot, p, color, LightmapBakeType.Baked);
                k++;
            }
            var sun = AddSun(0.9f, LightShadows.Soft, LightmapBakeType.Realtime);
            AddSun(0.9f, LightShadows.Soft, LightmapBakeType.Baked, "SunBaked");

            // Пробы света: освещают динамических роботов в режиме Baked.
            var probes = new GameObject("LightProbes").AddComponent<LightProbeGroup>();
            var probePositions = new List<Vector3>();
            for (float x = Origin + 2f; x < -Origin; x += 6f)
            for (float z = Origin + 2f; z < -Origin; z += 6f)
            {
                if (InsideBlock(new Vector3(x, 0f, z), 0.5f)) continue;
                probePositions.Add(new Vector3(x, 1f, z));
                probePositions.Add(new Vector3(x, 3.5f, z));
            }
            probes.probePositions = probePositions.ToArray();

            // Маршрут камеры: «змейка» по улицам и возврат по крайней улице.
            var routeRoot = new GameObject("CameraRoute").transform;
            var route = new List<Transform>();
            void Way(int ix, int iz)
            {
                var t = new GameObject("P" + route.Count).transform;
                t.SetParent(routeRoot, false);
                t.position = new Vector3(StreetCenter(ix), 2.2f, StreetCenter(iz));
                route.Add(t);
            }
            for (int iz = 0; iz <= Blocks; iz++)
            {
                bool forward = iz % 2 == 0;
                Way(forward ? 0 : Blocks, iz);
                Way(forward ? Blocks : 0, iz);
            }
            cam.transform.position = route[0].position;
            cam.transform.rotation = Quaternion.LookRotation(route[1].position - route[0].position);

            var bench = new GameObject("GraphicsBench").AddComponent<GraphicsBench>();
            bench.cam = cam;
            bench.robots = groups.ToArray();
            bench.instancingMaterials = new List<Material>(mats).ToArray();
            bench.staticWalls = staticWalls;
            bench.dynamicWalls = dynamicWalls;
            bench.sun = sun;
            bench.realtimePoints = points.ToArray();
            bench.route = route.ToArray();
            UiBuilder.BuildGraphicsUi(bench);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.35f, 0.4f, 0.5f);
            RenderSettings.ambientEquatorColor = new Color(0.25f, 0.27f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.12f, 0.13f);
            Save("GraphicsTest");
        }

        // Кварталы — полые коробки из кубов 2×2×2 (два яруса), как стены в игре: много отдельных объектов.
        static GameObject BuildCity(string name, Material mat, bool isStatic)
        {
            var root = new GameObject(name);
            var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI;
            for (int bx = 0; bx < Blocks; bx++)
            for (int bz = 0; bz < Blocks; bz++)
            for (int cx = 0; cx < BlockCells; cx++)
            for (int cz = 0; cz < BlockCells; cz++)
            {
                bool edge = cx == 0 || cz == 0 || cx == BlockCells - 1 || cz == BlockCells - 1;
                if (!edge) continue;
                for (int layer = 0; layer < 2; layer++)
                {
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(cube.GetComponent<Collider>());
                    cube.transform.SetParent(root.transform, false);
                    cube.transform.localScale = Vector3.one * LevelGrid.CellSize;
                    cube.transform.position = new Vector3(BlockMin(bx) + (cx + 0.5f) * LevelGrid.CellSize, 1f + layer * 2f,
                                                          BlockMin(bz) + (cz + 0.5f) * LevelGrid.CellSize);
                    cube.GetComponent<Renderer>().sharedMaterial = mat;
                    if (isStatic) GameObjectUtility.SetStaticEditorFlags(cube, flags);
                }
            }
            return root;
        }

        static Light PointLight(Transform parent, Vector3 pos, Color color, LightmapBakeType bake)
        {
            var l = new GameObject(bake == LightmapBakeType.Baked ? "BakedPoint" : "Point").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = pos;
            l.type = LightType.Point;
            l.range = 14f;
            l.intensity = 4f;
            l.color = color;
            l.shadows = LightShadows.Soft;
            l.lightmapBakeType = bake;
            return l;
        }

        static bool InsideBlock(Vector3 p, float margin)
        {
            for (int bx = 0; bx < Blocks; bx++)
            for (int bz = 0; bz < Blocks; bz++)
            {
                float x0 = BlockMin(bx) - margin, z0 = BlockMin(bz) - margin;
                if (p.x > x0 && p.x < x0 + BlockSize + 2 * margin && p.z > z0 && p.z < z0 + BlockSize + 2 * margin) return true;
            }
            return false;
        }

        static Vector3 RandomStreetPoint(System.Random rng)
        {
            while (true)
            {
                var p = new Vector3(Origin + 1f + (float)rng.NextDouble() * (CitySize - 2f), 0f, Origin + 1f + (float)rng.NextDouble() * (CitySize - 2f));
                if (!InsideBlock(p, 1.2f)) return p;
            }
        }

        public static void SetLodHeights(LODGroup group, float lod0, float lod1, float lod2)
        {
            var lods = group.GetLODs();
            float[] h = { lod0, lod1, lod2 };
            for (int i = 0; i < lods.Length && i < h.Length; i++) lods[i].screenRelativeTransitionHeight = h[i];
            group.SetLODs(lods);
        }

        // ---------- Запекание ----------

        [MenuItem("DungeonShooter/Bake Graphics Test (lightmaps + occlusion)")]
        public static void BakeGraphicsTest()
        {
            var scene = EditorSceneManager.OpenScene($"{Scenes}/GraphicsTest.unity");
            var dynamicWalls = GameObject.Find("DynamicWalls");
            if (dynamicWalls != null) dynamicWalls.SetActive(false);

            string settingsPath = $"{Root}/Settings/GraphicsTestLighting.lighting";
            AssetDatabase.DeleteAsset(settingsPath);
            var ls = new LightingSettings
            {
                name = "GraphicsTestLighting",
                bakedGI = true,
                realtimeGI = false,
                lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                lightmapResolution = 2f,
                lightmapMaxSize = 1024,
                directSampleCount = 16,
                indirectSampleCount = 64,
                environmentSampleCount = 32,
                maxBounces = 1,
                lightmapPadding = 2,
                ao = true,
            };
            AssetDatabase.CreateAsset(ls, settingsPath);
            Lightmapping.lightingSettings = ls;
            Debug.Log("[Bake] lightmaps…");
            Lightmapping.Bake();

            Debug.Log("[Bake] occlusion…");
            StaticOcclusionCulling.smallestOccluder = 3f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            StaticOcclusionCulling.Compute();

            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Bake] done: {LightmapSettings.lightmaps.Length} lightmaps, occlusion data: {StaticOcclusionCulling.umbraDataSize} bytes");
        }

        // ---------- Настройки импорта ----------

        // Два одинаковых набора для ЛР 5: Raw — без сжатия, Compressed — сжатие + уменьшенный размер.
        static void ConfigureStreamAssets()
        {
            foreach (var set in new[] { "Raw", "Compressed" })
            {
                bool raw = set == "Raw";
                foreach (var guid in AssetDatabase.FindAssets("", new[] { $"{Root}/Resources/Stream/{set}" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var importer = AssetImporter.GetAtPath(path);
                    if (importer is TextureImporter ti)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.mipmapEnabled = true;
                        ti.maxTextureSize = raw ? 4096 : 1024;
                        ti.textureCompression = raw ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
                        ti.SaveAndReimport();
                    }
                    else if (importer is AudioImporter ai)
                    {
                        var s = ai.defaultSampleSettings;
                        s.loadType = raw ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
                        s.compressionFormat = raw ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
                        s.quality = 0.5f;
                        ai.defaultSampleSettings = s;
                        ai.SaveAndReimport();
                    }
                }
            }
        }

        // Тени от точечных источников нужны для пресета «Realtime + shadows».
        static void EnableAdditionalLightShadows()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                var so = new SerializedObject(asset);
                var p = so.FindProperty("m_AdditionalLightShadowsSupported");
                if (p != null && !p.boolValue) { p.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }
    }
}
