using UnityEngine;

namespace DungeonShooter
{
    public static class Aim
    {
        // Решает |target + v·t − shooter| = speed·t. Нет решения → стреляем прямо в цель.
        public static Vector3 Lead(Vector3 shooter, Vector3 target, Vector3 targetVelocity, float bulletSpeed)
        {
            Vector3 d = target - shooter;
            d.y = 0f;
            Vector3 v = targetVelocity;
            v.y = 0f;

            float a = Vector3.Dot(v, v) - bulletSpeed * bulletSpeed;
            float b = 2f * Vector3.Dot(d, v);
            float c = Vector3.Dot(d, d);
            float t = -1f;

            if (Mathf.Abs(a) < 1e-4f)
            {
                if (Mathf.Abs(b) > 1e-4f) t = -c / b;
            }
            else
            {
                float disc = b * b - 4f * a * c;
                if (disc >= 0f)
                {
                    float sq = Mathf.Sqrt(disc);
                    float t1 = (-b - sq) / (2f * a);
                    float t2 = (-b + sq) / (2f * a);
                    t = Mathf.Min(t1, t2);
                    if (t < 0f) t = Mathf.Max(t1, t2);
                }
            }

            Vector3 aimPoint = t > 0f ? d + v * t : d;
            return aimPoint.sqrMagnitude < 1e-6f ? Vector3.forward : aimPoint.normalized;
        }
    }
}
