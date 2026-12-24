using UnityEngine;

namespace DungeonShooter
{
    public enum PathfinderType { Dijkstra, AStar }

    // Все флаги: false = «наивно», true = «оптимизировано». Исключение — leakMode (true = утечки включены).
    [CreateAssetMenu(menuName = "DungeonShooter/Optimization Settings")]
    public class OptimizationSettings : ScriptableObject
    {
        [Header("ЛР 1")]
        public bool cacheComponents;
        public bool allocFreeUI;
        public bool simplePhysics;
        [Header("ЛР 1, 2, 5")]
        public bool usePooling;
        [Header("ЛР 4")]
        public PathfinderType pathfinder = PathfinderType.Dijkstra;
        public bool optimizedAStar;
        public bool usePathCache;
        [Header("ЛР 2")]
        public bool precomputedPatterns;
        [Header("ЛР 1, 3")]
        public bool staticWalls;
        [Header("Курсовой проект")]
        public bool chunkFloor;
        [Header("ЛР 5")]
        public bool leakMode = true;

        public int BenchmarkMask => (cacheComponents ? 1 : 0) | (allocFreeUI ? 2 : 0) |
            (simplePhysics ? 4 : 0) | (usePooling ? 8 : 0) | (pathfinder == PathfinderType.AStar ? 16 : 0) |
            (optimizedAStar ? 32 : 0) | (usePathCache ? 64 : 0) | (precomputedPatterns ? 128 : 0) |
            (staticWalls ? 256 : 0) | (leakMode ? 512 : 0);
        public string BenchmarkVersion => BenchmarkMask == 0 ? "before" : BenchmarkMask == 511 ? "after" : "custom";
    }
}
