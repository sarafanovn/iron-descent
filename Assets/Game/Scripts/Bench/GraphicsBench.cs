using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DungeonShooter
{
    public enum LightingPreset { RealtimeNoShadows, RealtimeShadows, Baked }

    // ЛР 3: стенд графики. «Город» из блоков-стен, сотни роботов с LOD, 16 точечных источников.
    // Камера едет по улицам по фиксированному маршруту (одинаковые кадры для всех конфигураций).
    // Переключатели: LOD, освещение (3 пресета: realtime, realtime + тени, baked), occlusion culling, SRP Batcher, GPU instancing, статический батчинг.
    public class GraphicsBench : MonoBehaviour
    {
        [Header("Сцена")]
        public Camera cam;
        public LODGroup[] robots;
        public Material[] instancingMaterials;
        public GameObject staticWalls;
        public GameObject dynamicWalls;
        public Light sun;
        public Light[] realtimePoints;
        public Transform[] route;
        public float cameraSpeed = 6f;

        [Header("UI")]
        public Toggle lodToggle;
        public Toggle occlusionToggle;
        public Toggle srpBatcherToggle;
        public Toggle instancingToggle;
        public Toggle staticBatchingToggle;
        public Button[] lightingButtons;   // по порядку LightingPreset
        public Text lightingLabel;
        public Button runButton;
        public Button backButton;
        public Text status;
        public Text live;
        public TableView table;

        LightmapData[] bakedLightmaps;
        LightingPreset lighting = LightingPreset.RealtimeShadows;
        ProfilerRecorder batches, setPass, tris, mainThread;
        readonly FrameTiming[] frameTimings = new FrameTiming[1];
        float routeT;
        bool running;
        readonly Dictionary<Material, bool> originalInstancing = new Dictionary<Material, bool>();
        bool originalSrpBatcher;

        public bool HasBakedLighting => bakedLightmaps != null && bakedLightmaps.Length > 0;

        void OnEnable()
        {
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
        }

        void OnDisable()
        {
            batches.Dispose();
            setPass.Dispose();
            tris.Dispose();
            mainThread.Dispose();
        }

        void Start()
        {
            bakedLightmaps = LightmapSettings.lightmaps;
            originalSrpBatcher = GraphicsSettings.useScriptableRenderPipelineBatching;
            foreach (var m in instancingMaterials) if (m != null) originalInstancing[m] = m.enableInstancing;

            lodToggle.onValueChanged.AddListener(SetLod);
            occlusionToggle.onValueChanged.AddListener(v => cam.useOcclusionCulling = v);
            srpBatcherToggle.onValueChanged.AddListener(v => GraphicsSettings.useScriptableRenderPipelineBatching = v);
            instancingToggle.onValueChanged.AddListener(SetInstancing);
            staticBatchingToggle.onValueChanged.AddListener(SetStaticBatching);
            for (int i = 0; i < lightingButtons.Length; i++)
            {
                var preset = (LightingPreset)i;
                lightingButtons[i].onClick.AddListener(() => SetLighting(preset));
            }
            runButton.onClick.AddListener(() => { if (!running) StartCoroutine(Run()); });
            backButton.onClick.AddListener(SceneFlow.ToBenchmarks);

            Apply(new Config("наивно", false, false, false, false, false, LightingPreset.RealtimeShadows));
            status.text = HasBakedLighting ? "Нажмите «Запустить замер»" : "Нет запечённого света — DungeonShooter → Bake Graphics Test";
        }

        // Возвращаем глобальные настройки и материалы (ассеты!) как были.
        void OnDestroy()
        {
            GraphicsSettings.useScriptableRenderPipelineBatching = originalSrpBatcher;
            foreach (var kv in originalInstancing) if (kv.Key != null) kv.Key.enableInstancing = kv.Value;
            if (HasBakedLighting) LightmapSettings.lightmaps = bakedLightmaps;
            if (batchTarget != null) { batchTarget.Release(); Destroy(batchTarget); }
        }

        void Update()
        {
            SceneFlow.HandleBack();
            if (!running) MoveCamera(Time.deltaTime);
            live.text = "FPS " + (1f / Mathf.Max(Time.smoothDeltaTime, 1e-4f)).ToString("0") +
                        "    CPU " + (mainThread.LastValue / 1e6).ToString("0.0") + " мс" +
                        "    батчи " + batches.LastValue + "    SetPass " + setPass.LastValue + "    треугольники " + (tris.LastValue / 1000) + " тыс.";
        }

        RenderTexture batchTarget;

        // В batchmode (CLI-прогон) у редактора нет экрана — камера рендерит в текстуру, чтобы счётчики были настоящими.
        void LateUpdate()
        {
            if (!Application.isBatchMode) return;
            if (batchTarget == null) batchTarget = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = batchTarget;
            cam.Render();
            cam.targetTexture = null;
        }

        // Скриншот только 3D-сцены (без UI) — для сравнения качества картинки между конфигурациями.
        void SaveShot(string path)
        {
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
            Destroy(rt);
        }

        void MoveCamera(float dt)
        {
            if (route == null || route.Length < 2) return;
            routeT += dt * cameraSpeed;
            Evaluate(routeT, out var pos, out var dir);
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(dir), 4f * dt);
        }

        // Позиция на замкнутом маршруте по пройденной дистанции.
        void Evaluate(float distance, out Vector3 pos, out Vector3 dir)
        {
            float total = 0f;
            for (int i = 0; i < route.Length; i++) total += Vector3.Distance(route[i].position, route[(i + 1) % route.Length].position);
            distance %= total;
            for (int i = 0; i < route.Length; i++)
            {
                var a = route[i].position;
                var b = route[(i + 1) % route.Length].position;
                float len = Vector3.Distance(a, b);
                if (distance <= len)
                {
                    pos = Vector3.Lerp(a, b, distance / len);
                    dir = (b - a).normalized;
                    return;
                }
                distance -= len;
            }
            pos = route[0].position;
            dir = Vector3.forward;
        }

        void SetSamplePose(float fraction)
        {
            float total = 0;
            for (int i = 0; i < route.Length; i++) total += Vector3.Distance(route[i].position, route[(i + 1) % route.Length].position);
            Evaluate(total * fraction, out var pos, out var dir);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
        }

        void SetLod(bool on)
        {
            foreach (var g in robots) if (g != null) g.ForceLOD(on ? -1 : 0);   // выкл — всегда самая детальная модель
        }

        void SetInstancing(bool on)
        {
            foreach (var m in instancingMaterials) if (m != null) m.enableInstancing = on;
        }

        void SetStaticBatching(bool on)
        {
            staticWalls.SetActive(on);
            dynamicWalls.SetActive(!on);
        }

        void SetLighting(LightingPreset preset)
        {
            if (preset == LightingPreset.Baked && !HasBakedLighting)
            {
                status.text = "Нет запечённого света — DungeonShooter → Bake Graphics Test";
                return;
            }
            lighting = preset;
            bool pointsRealtime = preset == LightingPreset.RealtimeNoShadows || preset == LightingPreset.RealtimeShadows;
            bool shadows = preset == LightingPreset.RealtimeShadows;
            foreach (var l in realtimePoints) if (l != null)
            {
                l.enabled = pointsRealtime;
                l.shadows = preset == LightingPreset.RealtimeShadows ? LightShadows.Soft : LightShadows.None;
            }
            sun.enabled = preset != LightingPreset.Baked;   // в Baked солнце уже «запечено» в лайтмапы
            sun.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            LightmapSettings.lightmaps = preset == LightingPreset.Baked ? bakedLightmaps : new LightmapData[0];
            lightingLabel.text = "Освещение: " + (preset == LightingPreset.RealtimeNoShadows ? "реалтайм без теней" : preset == LightingPreset.RealtimeShadows ? "реалтайм с тенями" : "запечённое");
        }

        struct Config
        {
            public string name;
            public bool lod, staticBatching, srpBatcher, instancing, occlusion;
            public LightingPreset lighting;

            public Config(string name, bool lod, bool staticBatching, bool srpBatcher, bool instancing, bool occlusion, LightingPreset lighting)
            {
                this.name = name;
                this.lod = lod;
                this.staticBatching = staticBatching;
                this.srpBatcher = srpBatcher;
                this.instancing = instancing;
                this.occlusion = occlusion;
                this.lighting = lighting;
            }
        }

        void Apply(Config c)
        {
            lodToggle.isOn = c.lod;
            staticBatchingToggle.isOn = c.staticBatching;
            srpBatcherToggle.isOn = c.srpBatcher;
            instancingToggle.isOn = c.instancing;
            occlusionToggle.isOn = c.occlusion;
            SetLod(c.lod);
            SetStaticBatching(c.staticBatching);
            GraphicsSettings.useScriptableRenderPipelineBatching = c.srpBatcher;
            SetInstancing(c.instancing);
            cam.useOcclusionCulling = c.occlusion;
            SetLighting(c.lighting);
        }

        // Оптимизации включаются по одной (накопительно), затем сравнение пресетов освещения при прочих оптимизациях.
        List<Config> Configs()
        {
            var baked = HasBakedLighting;
            var list = new List<Config>
            {
                new Config("1. Наивно (всё выкл, тени реалтайм)", false, false, false, false, false, LightingPreset.RealtimeShadows),
                new Config("2. + LOD", true, false, false, false, false, LightingPreset.RealtimeShadows),
                new Config("3. + статический батчинг", true, true, false, false, false, LightingPreset.RealtimeShadows),
                new Config("4. + GPU instancing", true, true, false, true, false, LightingPreset.RealtimeShadows),
                new Config("5. + SRP Batcher", true, true, true, true, false, LightingPreset.RealtimeShadows),
                new Config("6. + occlusion culling", true, true, true, true, true, LightingPreset.RealtimeShadows),
                new Config("7. Свет: реалтайм без теней", true, true, true, true, true, LightingPreset.RealtimeNoShadows),
            };
            if (baked) list.Add(new Config("8. Свет: запечённый (лайтмапы + пробы)", true, true, true, true, true, LightingPreset.Baked));
            return list;
        }

        IEnumerator Run()
        {
            running = true;
            BenchRunIndicator.SetBusy(runButton, true);
            var measurements = RunMeasurements();
            try
            {
                while (measurements.MoveNext()) yield return measurements.Current;
            }
            finally
            {
                running = false;
                BenchRunIndicator.SetBusy(runButton, false);
            }
        }

        IEnumerator RunMeasurements()
        {
            SetConfigControls(false);
            var rows = new List<string[]> { new[] { "Конфигурация", "FPS", "CPU, мс", "Батчи", "SetPass", "Треугольники", "GPU, мс", "Кадров GPU" } };
            table.Set(rows);
            var shots = Path.Combine(BenchReport.Folder, "graphics");
            Directory.CreateDirectory(shots);

            // Прогрев: каждый уровень LOD и каждый пресет света хотя бы раз попадает в кадр,
            // чтобы загрузка мешей и компиляция вариантов шейдеров не исказили первый замер с ними.
            status.text = "Прогрев шейдеров и LOD";
            foreach (var c in Configs())
            {
                Apply(c);
                for (int level = 0; level < 3; level++)
                {
                    foreach (var g in robots) if (g != null) g.ForceLOD(level);
                    for (int f = 0; f < 10; f++) yield return null;
                }
            }

            foreach (var c in Configs())
            {
                Apply(c);
                SetSamplePose(0f);
                status.text = "Прогрев  ·  " + c.name;
                double warmUntil = Time.realtimeSinceStartupAsDouble + 2;
                while (Time.realtimeSinceStartupAsDouble < warmUntil)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                }

                status.text = "Замер  ·  " + c.name;
                double elapsed = 0, cpu = 0, b = 0, sp = 0, tr = 0, gpu = 0;
                int gpuFrames = 0, frames = 0;
                ulong lastGpuTimestamp = 0;
                const int poses = 300;
                for (int repeat = 0; repeat < 3; repeat++)
                for (int pose = 0; pose < poses; pose++)
                {
                    SetSamplePose(pose / (float)poses);
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                    if (FrameTimingManager.GetLatestTimings(1, frameTimings) > 0
                        && frameTimings[0].frameStartTimestamp > lastGpuTimestamp)
                    {
                        lastGpuTimestamp = frameTimings[0].frameStartTimestamp;
                        if (pose >= 8 && frameTimings[0].gpuFrameTime > 0 && double.IsFinite(frameTimings[0].gpuFrameTime))
                        {
                            gpu += frameTimings[0].gpuFrameTime;
                            gpuFrames++;
                        }
                    }
                    if (pose < 8) continue; // конвейер FrameTimingManager отстаёт на несколько кадров
                    elapsed += Time.unscaledDeltaTime;
                    cpu += mainThread.LastValue / 1e6;
                    b += batches.LastValue;
                    sp += setPass.LastValue;
                    tr += tris.LastValue;
                    frames++;
                }
                SetSamplePose(0.25f);
                SaveShot(Path.Combine(shots, c.name.Substring(0, 1) + ".png"));
                rows.Add(new[]
                {
                    c.name, (frames / elapsed).ToString("0"), (cpu / frames).ToString("0.00"),
                    (b / frames).ToString("0"), (sp / frames).ToString("0"), (tr / frames / 1000).ToString("0") + " тыс.",
                    gpuFrames > 0 ? (gpu / gpuFrames).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "н/д",
                    gpuFrames.ToString(),
                });
                table.Set(rows);
            }
            var path = BenchReport.Save("graphics.md", "ЛР 3 — оптимизация графики",
                $"{robots.Length} роботов с LOD (3 уровня), {realtimePoints.Length} точечных источников, «город» из блоков-стен. " +
                "После прогрева 2 с — три полных прохода по 300 одинаковым позициям; первые 8 кадров прохода исключаются. Оптимизации включаются накопительно. " +
                "Время GPU — среднее по доступным кадрам FrameTimingManager; «н/д» означает отсутствие отсчётов. " +
                "Скриншоты — в папке graphics/.", rows);
            status.text = "Готово  ·  сохранено в " + BenchReport.Short(path);
            SetConfigControls(true);
        }

        void SetConfigControls(bool value)
        {
            lodToggle.interactable = staticBatchingToggle.interactable = srpBatcherToggle.interactable =
                instancingToggle.interactable = occlusionToggle.interactable = value;
            foreach (var button in lightingButtons) button.interactable = value;
        }
    }
}
