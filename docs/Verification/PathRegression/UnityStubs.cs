// Только операции Unity API, нужные подключённым файлам; алгоритмы и карта не подменяются.
namespace UnityEngine
{
    public readonly record struct Vector2Int(int x, int y)
    {
        public static Vector2Int up => new(0, 1);
        public static Vector2Int down => new(0, -1);
        public static Vector2Int left => new(-1, 0);
        public static Vector2Int right => new(1, 0);
        public static Vector2Int operator +(Vector2Int a, Vector2Int b) => new(a.x + b.x, a.y + b.y);
        public static float Distance(Vector2Int a, Vector2Int b) =>
            MathF.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y));
    }
    public readonly record struct Vector2(float x, float y);
    public readonly record struct Vector3(float x, float y, float z);
    public readonly record struct RectInt(int x, int y, int width, int height)
    {
        public int xMin => x;
        public int xMax => x + width;
        public int yMin => y;
        public int yMax => y + height;
        public bool Contains(Vector2Int p) => p.x >= xMin && p.x < xMax && p.y >= yMin && p.y < yMax;
        public bool Overlaps(RectInt r) => xMin < r.xMax && xMax > r.xMin && yMin < r.yMax && yMax > r.yMin;
    }
    public static class Mathf
    {
        public static int Abs(int value) => Math.Abs(value);
        public static int RoundToInt(float value) => (int)MathF.Round(value);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Clamp(int value, int lo, int hi) => Math.Clamp(value, lo, hi);
    }
    public static class Time { public static float time; }
    public class ScriptableObject { public static T CreateInstance<T>() where T : new() => new(); }
    public sealed class CreateAssetMenuAttribute : Attribute { public string menuName; }
    public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string name) { } }
}
namespace Unity.Profiling
{
    public readonly struct ProfilerMarker
    {
        public ProfilerMarker(string name) { }
        public Scope Auto() => new();
        public readonly struct Scope : IDisposable { public void Dispose() { } }
    }
}
namespace DungeonShooter
{
    public sealed class GameManager
    {
        public static GameManager Instance => null;
        public OptimizationSettings Settings => null;
    }
}
