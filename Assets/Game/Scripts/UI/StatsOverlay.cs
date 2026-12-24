using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // F1 — показать/скрыть. Данные: ProfilerRecorder (работает в редакторе и development-сборке).
    // allocFreeUI = false — строка собирается конкатенацией каждый кадр; true — StringBuilder, 4 обновления в секунду.
    public class StatsOverlay : MonoBehaviour
    {
        public GameObject panel;
        public Text text;

        public bool Visible
        {
            get => panel.activeSelf;
            set => panel.SetActive(value);
        }

        ProfilerRecorder gcAlloc, totalMemory, gcMemory, batches, triangles, mainThread, setPass;
        float smoothedDt, refreshTimer;
        readonly StringBuilder sb = new StringBuilder(512);

        void OnEnable()
        {
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            totalMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            gcMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
        }

        void OnDisable()
        {
            gcAlloc.Dispose();
            totalMemory.Dispose();
            gcMemory.Dispose();
            batches.Dispose();
            setPass.Dispose();
            triangles.Dispose();
            mainThread.Dispose();
        }

        void Update()
        {
            GameInput.Refresh();
            if (GameInput.StatsPressed) Visible = !Visible;
            smoothedDt = Mathf.Lerp(smoothedDt <= 0f ? Time.unscaledDeltaTime : smoothedDt, Time.unscaledDeltaTime, 0.1f);
            if (!panel.activeSelf) return;

            if (Opt.Settings.allocFreeUI)
            {
                refreshTimer -= Time.unscaledDeltaTime;
                if (refreshTimer > 0f) return;
                refreshTimer = 0.25f;
                BuildWithStringBuilder();
                return;
            }

            // Наивно: строка собирается конкатенацией каждый кадр.
            var gm = GameManager.Instance;
            text.text =
                "FPS  " + (1f / smoothedDt).ToString("0") + "    кадр  " + (smoothedDt * 1000f).ToString("0.0") + " мс    CPU  " + (mainThread.LastValue / 1e6).ToString("0.0") + " мс\n" +
                "мусор за кадр  " + (gcAlloc.LastValue / 1024f).ToString("0.0") + " КБ    сборок мусора  " + System.GC.CollectionCount(0) + "\n" +
                "память  " + (totalMemory.LastValue / (1024 * 1024)) + " МБ    куча GC  " + (gcMemory.LastValue / (1024 * 1024)) + " МБ\n" +
                "батчи  " + batches.LastValue + "    SetPass  " + setPass.LastValue + "    треугольники  " + (triangles.LastValue / 1000) + " тыс.\n" +
                "пули  " + ProjectileSpawner.ActiveCount + "    враги  " + (gm != null ? gm.Spawner.AliveCount + " / " + gm.Spawner.MaxAlive : "0") + "\n" +
                "пул: создано " + Pools.Created + "  повторно " + Pools.Reused + "  уничтожено " + Pools.Destroyed + "\n" +
                "путь: " + PathName() + "  " + Pathfinder.AverageMs.ToString("0.000") + " мс × " + Pathfinder.Calls + "  кэш " + Pathfinder.CacheHits + "/" + Pathfinder.CacheMisses + "\n" +
                "подписчики события  " + GameEvents.EnemyKilledSubscribers + "    ленивые ассеты  " + LazyAssets.LoadedCount + "\n" +
                (gm != null ? "стены  " + gm.Builder.WallCount + "    пол  " + gm.Builder.FloorCount + "    декор  " + gm.Builder.PropCount : "");
        }

        static string PathName() => Pathfinder.Current == PathAlgorithm.Dijkstra ? "Dijkstra" : Pathfinder.Current == PathAlgorithm.AStarNaive ? "A* наивный" : "A* оптимизированный";

        void BuildWithStringBuilder()
        {
            var gm = GameManager.Instance;
            sb.Clear();
            sb.Append("FPS  ").Append(Mathf.RoundToInt(1f / smoothedDt)).Append("    кадр  ").Append((smoothedDt * 1000f).ToString("0.0"))
              .Append(" мс    CPU  ").Append((mainThread.LastValue / 1e6).ToString("0.0")).Append(" мс\n");
            sb.Append("мусор за кадр  ").Append((gcAlloc.LastValue / 1024f).ToString("0.0")).Append(" КБ    сборок мусора  ").Append(System.GC.CollectionCount(0)).Append('\n');
            sb.Append("память  ").Append(totalMemory.LastValue / (1024 * 1024)).Append(" МБ    куча GC  ").Append(gcMemory.LastValue / (1024 * 1024)).Append(" МБ\n");
            sb.Append("батчи  ").Append(batches.LastValue).Append("    SetPass  ").Append(setPass.LastValue).Append("    треугольники  ").Append(triangles.LastValue / 1000).Append(" тыс.\n");
            sb.Append("пули  ").Append(ProjectileSpawner.ActiveCount).Append("    враги  ");
            if (gm != null) sb.Append(gm.Spawner.AliveCount).Append(" / ").Append(gm.Spawner.MaxAlive);
            sb.Append('\n');
            sb.Append("пул: создано ").Append(Pools.Created).Append("  повторно ").Append(Pools.Reused).Append("  уничтожено ").Append(Pools.Destroyed).Append('\n');
            sb.Append("путь: ").Append(PathName()).Append("  ").Append(Pathfinder.AverageMs.ToString("0.000")).Append(" мс × ").Append(Pathfinder.Calls)
              .Append("  кэш ").Append(Pathfinder.CacheHits).Append('/').Append(Pathfinder.CacheMisses).Append('\n');
            sb.Append("подписчики события  ").Append(GameEvents.EnemyKilledSubscribers).Append("    ленивые ассеты  ").Append(LazyAssets.LoadedCount).Append('\n');
            if (gm != null) sb.Append("стены  ").Append(gm.Builder.WallCount).Append("    пол  ").Append(gm.Builder.FloorCount).Append("    декор  ").Append(gm.Builder.PropCount);
            text.text = sb.ToString();
        }
    }
}
