using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace DungeonShooter
{
    // ЛР 5: загрузка/выгрузка ассетов по требованию и сжатие.
    // Два одинаковых набора (Resources/Stream/Raw и /Compressed) отличаются только настройками импорта:
    // текстуры RGBA32 4096 без сжатия ↔ BC7 1024, звук PCM Decompress On Load ↔ Vorbis Compressed In Memory.
    // Ассеты грузятся по одному (не больше одного тяжёлого файла одновременно), выгрузка — Resources.UnloadUnusedAssets.
    // Утечка №3 (галочка LEAK): кэш LazyAssets не очищается — после выгрузки память не освобождается.
    public class AssetStreamBench : MonoBehaviour
    {
        public Button loadRawButton;
        public Button loadCompressedButton;
        public Button unloadButton;
        public Button compareButton;
        public Toggle leakToggle;
        public Button backButton;
        public Text status;
        public Text memoryText;
        public TableView assetTable;
        public TableView resultTable;
        public RawImage[] thumbnails;

        static readonly string[] Names =
        {
            "Tex_Albedo", "Tex_Normal", "Tex_Metallic", "Tex_AO", "Tex_Jammo_black", "Tex_Jammo_orange", "Tex_Jammo_yellow",
            "Snd_Beam2", "Snd_Beam3", "Snd_Beam4", "Snd_Beam5",
        };

        OptimizationSettings settings;
        ProfilerRecorder totalMemory, textureMemory, audioMemory;
        readonly List<string[]> loadedRows = new List<string[]>();
        readonly List<Object> held = new List<Object>();   // ассеты, которые сейчас «используются» сценой
        readonly List<string[]> results = new List<string[]>();
        bool busy;

        void Awake()
        {
            settings = ScriptableObject.CreateInstance<OptimizationSettings>();
            settings.leakMode = false;
            Opt.UseForBench(settings);
        }

        void OnEnable()
        {
            totalMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            textureMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            audioMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Audio Used Memory");
        }

        void OnDisable()
        {
            totalMemory.Dispose();
            textureMemory.Dispose();
            audioMemory.Dispose();
            Opt.UseForBench(null);
        }

        void Start()
        {
            loadRawButton.onClick.AddListener(() => Run(loadRawButton, LoadSet("Raw")));
            loadCompressedButton.onClick.AddListener(() => Run(loadCompressedButton, LoadSet("Compressed")));
            unloadButton.onClick.AddListener(() => Run(unloadButton, UnloadAll()));
            compareButton.onClick.AddListener(() => Run(compareButton, Compare()));
            leakToggle.SetIsOnWithoutNotify(false);
            foreach (var t in thumbnails) t.color = new Color(1f, 1f, 1f, 0.06f);
            leakToggle.onValueChanged.AddListener(v => settings.leakMode = v);
            backButton.onClick.AddListener(SceneFlow.ToBenchmarks);
            results.Add(ResultHeader());
            resultTable.Set(results);
            assetTable.Set(new List<string[]> { AssetHeader() });
            status.text = "Загрузите набор и выгрузите его  ·  или «Сравнить»";
        }

        void Update()
        {
            SceneFlow.HandleBack();
            memoryText.text = "Всего памяти  " + Mb(totalMemory.LastValue) + "    текстуры  " + Mb(textureMemory.LastValue) +
                              "    звук  " + Mb(audioMemory.LastValue) + "    в кэше загрузчика  " + LazyAssets.LoadedCount;
        }

        static string Mb(long bytes) => (bytes / (1024f * 1024f)).ToString("0.0") + " МБ";
        static string[] AssetHeader() => new[] { "Ассет", "Тип", "Формат", "Память", "Загрузка, мс" };
        static string[] ResultHeader() => new[] { "Шаг", "Набор", "Память ассетов", "Всего памяти", "Время, мс" };

        void Run(Button button, IEnumerator routine)
        {
            if (busy) return;
            StartCoroutine(Guard(button, routine));
        }

        IEnumerator Guard(Button button, IEnumerator routine)
        {
            busy = true;
            loadRawButton.interactable = loadCompressedButton.interactable =
                unloadButton.interactable = compareButton.interactable = leakToggle.interactable = false;
            BenchRunIndicator.SetBusy(button, true);
            try
            {
                yield return null;
                yield return routine;
            }
            finally
            {
                busy = false;
                BenchRunIndicator.SetBusy(button, false);
                loadRawButton.interactable = loadCompressedButton.interactable =
                    unloadButton.interactable = compareButton.interactable = leakToggle.interactable = true;
            }
        }

        // Загрузка набора по одному ассету: ждём завершения каждого, прежде чем брать следующий.
        IEnumerator LoadSet(string set)
        {
            yield return UnloadAll();
            loadedRows.Clear();
            loadedRows.Add(AssetHeader());
            long assetsBytes = 0;
            var total = Stopwatch.StartNew();
            int thumb = 0;
            foreach (var name in Names)
            {
                string path = "Stream/" + set + "/" + name;
                status.text = "Загрузка " + path;
                Object asset = null;
                bool done = false;
                var w = Stopwatch.StartNew();
                LazyAssets.LoadAsync<Object>(path, a => { asset = a; done = true; });
                while (!done) yield return null;
                w.Stop();
                if (asset == null) continue;
                held.Add(asset);
                long bytes = Profiler.GetRuntimeMemorySizeLong(asset);
                assetsBytes += bytes;
                string size = asset is Texture2D t ? t.width + "x" + t.height + " " + t.format :
                              asset is AudioClip c ? c.length.ToString("0.0") + " с, " + c.loadType : "";
                if (asset is Texture2D tex && thumb < thumbnails.Length) { thumbnails[thumb].texture = tex; thumbnails[thumb++].color = Color.white; }
                loadedRows.Add(new[] { name, asset.GetType().Name, size, Mb(bytes), w.Elapsed.TotalMilliseconds.ToString("0") });
                assetTable.Set(loadedRows);
            }
            total.Stop();
            yield return null;
            AddResult("Загрузка", set == "Raw" ? "без сжатия" : "со сжатием", Mb(assetsBytes), Mb(totalMemory.LastValue), total.Elapsed.TotalMilliseconds.ToString("0"));
            status.text = "Загружено: " + Mb(assetsBytes);
        }

        // Выгрузка: сцена отпускает ассеты, загрузчик чистит кэш (кроме режима утечки), затем UnloadUnusedAssets.
        IEnumerator UnloadAll()
        {
            if (held.Count == 0 && LazyAssets.LoadedCount == 0) yield break;
            status.text = "Выгрузка";
            foreach (var t in thumbnails) { t.texture = null; t.color = new Color(1f, 1f, 1f, 0.06f); }
            held.Clear();
            var w = Stopwatch.StartNew();
            yield return LazyAssets.ReleaseAll();
            System.GC.Collect();
            yield return Resources.UnloadUnusedAssets();
            w.Stop();
            yield return null;
            AddResult("Выгрузка", settings.leakMode ? "утечка вкл" : "утечка выкл", "—", Mb(totalMemory.LastValue), w.Elapsed.TotalMilliseconds.ToString("0"));
            loadedRows.Clear();
            loadedRows.Add(AssetHeader());
            assetTable.Set(loadedRows);
            status.text = settings.leakMode
                ? "Выгружено, но кэш загрузчика держит " + LazyAssets.LoadedCount + " ассетов (утечка)"
                : "Выгружено";
        }

        IEnumerator Compare()
        {
            results.Clear();
            results.Add(ResultHeader());
            resultTable.Set(results);
            yield return LoadSet("Raw");
            var rawAssets = new List<string[]>(loadedRows);
            yield return UnloadAll();
            yield return LoadSet("Compressed");
            var compressedAssets = new List<string[]>(loadedRows);
            yield return UnloadAll();

            // Утечка №3: с включённой утечкой выгрузка не освобождает память, пока кэш не очистят.
            SetLeak(true);
            yield return LoadSet("Raw");
            yield return UnloadAll();
            SetLeak(false);
            yield return UnloadAll();
            var path = BenchReport.Save("asset-streaming.md", "ЛР 5 — загрузка ассетов и сжатие",
                "Одинаковые наборы: 7 текстур (4× 4096², 3× 2048²) и 4 звука. Без сжатия — RGBA32 / PCM Decompress On Load; " +
                "со сжатием — BC7, max 1024 / Vorbis Compressed In Memory. Ассеты грузятся по одному. " +
                "«Утечка вкл» — кэш загрузчика не очищается при выгрузке. Далее — ассеты набора без сжатия и со сжатием.",
                Concat(results, rawAssets, compressedAssets));
            status.text = "Готово  ·  сохранено в " + BenchReport.Short(path);
        }

        // Несколько таблиц в одном отчёте: строка из одной пустой ячейки — разделитель (см. BenchReport.Save).
        static List<string[]> Concat(params List<string[]>[] tables)
        {
            var all = new List<string[]>();
            foreach (var t in tables)
            {
                if (all.Count > 0) all.Add(new[] { "" });
                all.AddRange(t);
            }
            return all;
        }

        void SetLeak(bool on)
        {
            settings.leakMode = on;
            leakToggle.SetIsOnWithoutNotify(on);
        }

        void AddResult(string step, string set, string assets, string total, string ms)
        {
            results.Add(new[] { step, set, assets, total, ms });
            resultTable.Set(results);
        }
    }
}
