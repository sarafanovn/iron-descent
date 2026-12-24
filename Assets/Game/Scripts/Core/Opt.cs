using UnityEngine;

namespace DungeonShooter
{
    // Доступ к флагам оптимизаций из любого места: в игре — ассет из GameManager,
    // на стендах (бенчмарки без GameManager) — экземпляр, который выставляет стенд.
    public static class Opt
    {
        static OptimizationSettings fallback;

        public static OptimizationSettings Settings
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm != null && gm.Settings != null) return gm.Settings;
                if (fallback == null) fallback = ScriptableObject.CreateInstance<OptimizationSettings>();
                return fallback;
            }
        }

        public static void UseForBench(OptimizationSettings settings) => fallback = settings;
    }
}
