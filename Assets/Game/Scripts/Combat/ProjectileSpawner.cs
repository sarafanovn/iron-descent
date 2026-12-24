using UnityEngine;

namespace DungeonShooter
{
    // usePooling = false — Instantiate/Destroy «в лоб»; true — пул (Pools).
    public static class ProjectileSpawner
    {
        public static int ActiveCount { get; private set; }

        public static void ResetStats() => ActiveCount = 0;

        public static Projectile Spawn(Projectile prefab, Vector3 position, Vector3 direction, float speed, int damage)
        {
            var p = Pools.Spawn(prefab, position, Quaternion.LookRotation(direction));
            bool physics = !Opt.Settings.simplePhysics;
            p.Launch(direction, speed, damage, physics);
            ActiveCount++;
            return p;
        }

        public static void Despawn(Projectile p)
        {
            if (p == null || !p.IsAlive) return;
            p.MarkDead();
            ActiveCount--;
            Pools.Despawn(p.gameObject);
        }
    }
}
