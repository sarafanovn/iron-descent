using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // ЛР 5 (и ЛР 2): «шторм пуль». Эмиттер выпускает кольца пуль; каждая пуля живёт lifetime и гаснет с эффектом.
    // Замер двух фаз одинаковой нагрузки: Instantiate/Destroy «в лоб» и Object Pool —
    // время кадра, мусор (GC Alloc) на кадр, число сборок мусора, созданные/переиспользованные объекты.
    public class PoolBench : MonoBehaviour
    {
        public GameConfig config;
        public Button runButton;
        public Button toggleButton;
        public Text toggleLabel;
        public Button backButton;
        public Text status;
        public Text live;
        public TableView table;
        public Slider bulletCountSlider;
        public Text bulletCountLabel;

        public const int MinBulletsPerRing = 4;
        public const int MaxBulletsPerRing = 1024;
        readonly Vector3[] directions = new Vector3[MaxBulletsPerRing];

        [Header("Нагрузка")]
        [Tooltip("Пуль в одном кольце")]
        public int bulletsPerRing = 36;
        [Tooltip("Пауза между кольцами, с")]
        public float ringInterval = 0.05f;
        public float bulletSpeed = 9f;
        public float bulletLifetime = 1.6f;
        [Tooltip("Длительность одной фазы замера, с")]
        public float phaseDuration = 6f;

        OptimizationSettings settings;
        ProfilerRecorder gcAlloc, mainThread;
        float ringTimer, angle;
        bool running;

        void Awake()
        {
            settings = ScriptableObject.CreateInstance<OptimizationSettings>();
            settings.simplePhysics = true;       // изолируем эффект пула от физики
            settings.precomputedPatterns = true;
            settings.leakMode = false;
            Opt.UseForBench(settings);
            Pools.Clear();
            ProjectileSpawner.ResetStats();
        }

        void OnEnable()
        {
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
        }

        void OnDisable()
        {
            gcAlloc.Dispose();
            mainThread.Dispose();
            Opt.UseForBench(null);
        }

        void Start()
        {
            runButton.onClick.AddListener(() => { if (!running) StartCoroutine(Run()); });
            toggleButton.onClick.AddListener(() => { if (!running) SetPooling(!settings.usePooling); });
            backButton.onClick.AddListener(SceneFlow.ToBenchmarks);
            bulletCountSlider.minValue = MinBulletsPerRing;
            bulletCountSlider.maxValue = MaxBulletsPerRing;
            bulletCountSlider.wholeNumbers = true;
            bulletCountSlider.SetValueWithoutNotify(bulletsPerRing);
            SetBulletCount(bulletCountSlider.value);
            bulletCountSlider.onValueChanged.AddListener(SetBulletCount);
            SetPooling(false);
            status.text = "Нажмите «Запустить замер» для сравнения";
            table.Set(new List<string[]> { Header() });
        }

        float ExpectedActiveBullets => bulletsPerRing / ringInterval * bulletLifetime;

        void SetBulletCount(float count)
        {
            bulletsPerRing = Mathf.RoundToInt(count);
            bulletCountLabel.text = $"{bulletsPerRing:N0} пуль в залпе  ·  ≈{ExpectedActiveBullets:N0} на сцене";
        }

        void SetPooling(bool on)
        {
            settings.usePooling = on;
            toggleLabel.text = on ? "Пул объектов: вкл" : "Пул объектов: выкл";
        }

        void Update()
        {
            SceneFlow.HandleBack();

            // Не накапливаем очередь залпов при просадке FPS: максимум два залпа за кадр.
            ringTimer -= Time.deltaTime;
            for (int rings = 0; rings < 2 && ringTimer < 0f; rings++)
            {
                ringTimer += ringInterval;
                angle += 7f;
                int n = BulletPatterns.RingInto(bulletsPerRing, angle, directions, 0);
                for (int i = 0; i < n; i++)
                {
                    var p = ProjectileSpawner.Spawn(config.enemyBulletPrefab, new Vector3(0f, 1f, 0f), directions[i], bulletSpeed, 1);
                    p.lifetime = bulletLifetime;
                }
            }
            ringTimer = Mathf.Max(ringTimer, 0f);

            live.text = (settings.usePooling ? "Пул: вкл" : "Пул: выкл") +
                        "    пуль " + ProjectileSpawner.ActiveCount +
                        "    кадр " + (Time.smoothDeltaTime * 1000f).ToString("0.0") + " мс" +
                        "    мусор " + (gcAlloc.LastValue / 1024f).ToString("0.0") + " КБ" +
                        "    сборок мусора " + System.GC.CollectionCount(0) +
                        "\nсоздано " + Pools.Created + "    повторно " + Pools.Reused + "    уничтожено " + Pools.Destroyed + "    в пуле " + Pools.InPool;
        }

        static string[] Header() => new[] { "Режим", "Кадр, мс", "CPU, мс", "Мусор, КБ/кадр", "Сборок", "Создано", "Повторно", "Уничтожено", "Пуль в сцене¹" };

        IEnumerator Run()
        {
            running = true;
            BenchRunIndicator.SetBusy(runButton, true);
            toggleButton.interactable = bulletCountSlider.interactable = false;
            var measurements = RunMeasurements();
            try
            {
                while (measurements.MoveNext()) yield return measurements.Current;
            }
            finally
            {
                running = false;
                BenchRunIndicator.SetBusy(runButton, false);
                toggleButton.interactable = bulletCountSlider.interactable = true;
            }
        }

        IEnumerator RunMeasurements()
        {
            var rows = new List<string[]> { Header() };
            table.Set(rows);
            float warmup = Mathf.Max(1.5f, bulletLifetime + ringInterval);
            foreach (bool pooling in new[] { false, true })
            {
                SetPooling(pooling);
                status.text = "Прогрев  ·  пул " + (pooling ? "вкл" : "выкл");
                yield return new WaitForSeconds(warmup);

                int createdBefore = Pools.Created, reusedBefore = Pools.Reused, destroyedBefore = Pools.Destroyed;
                int gcBefore = System.GC.CollectionCount(0);
                double frameSum = 0, mainSum = 0, allocSum = 0;
                long activeTotal = 0;
                int frames = 0;
                float t = 0f;
                status.text = "Замер  ·  пул " + (pooling ? "вкл" : "выкл");
                while (t < phaseDuration)
                {
                    yield return null;
                    t += Time.unscaledDeltaTime;
                    frameSum += Time.unscaledDeltaTime * 1000.0;
                    mainSum += mainThread.LastValue / 1e6;
                    allocSum += gcAlloc.LastValue / 1024.0;
                    activeTotal += ProjectileSpawner.ActiveCount;
                    frames++;
                }
                rows.Add(new[]
                {
                    pooling ? "Пул объектов" : "Instantiate / Destroy",
                    (frameSum / frames).ToString("0.00"),
                    (mainSum / frames).ToString("0.00"),
                    (allocSum / frames).ToString("0.0"),
                    (System.GC.CollectionCount(0) - gcBefore).ToString(),
                    (Pools.Created - createdBefore).ToString(),
                    (Pools.Reused - reusedBefore).ToString(),
                    (Pools.Destroyed - destroyedBefore).ToString(),
                    ((double)activeTotal / frames).ToString("0"),
                });
                table.Set(rows);
            }
            var path = BenchReport.Save("pooling.md", "ЛР 5 — пул объектов",
                $"Шторм пуль: {bulletsPerRing} пуль каждые {ringInterval} с, время жизни {bulletLifetime} с " +
                $"(расчётно ≈{ExpectedActiveBullets:0} одновременно). Фаза {phaseDuration} с после прогрева {warmup:0.00} с. " +
                "Не больше двух залпов за кадр при просадке FPS. ¹ Среднее фактическое число активных пуль за кадр.", rows);
            status.text = "Готово  ·  сохранено в " + BenchReport.Short(path);
        }
    }
}
