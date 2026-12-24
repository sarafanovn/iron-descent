using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    // Взрыв + след на полу + тряска камеры при смерти врага. Размер и сила — от EnemyStats.deathScale.
    // Эффекты создаются через Pools (usePooling переключает пул / Instantiate-Destroy).
    public static class DeathFx
    {
        static readonly Queue<GameObject> Scorches = new Queue<GameObject>();

        public static void Reset() => Scorches.Clear();

        public static void Play(Vector3 position, float scale)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var cfg = gm.Config;
            var ground = new Vector3(position.x, 0f, position.z);

            if (cfg.explosionPrefab != null)
            {
                var fx = Pools.Spawn(cfg.explosionPrefab, ground + Vector3.up * 0.6f * scale, Quaternion.identity);
                fx.transform.localScale = Vector3.one * scale;
            }

            if (cfg.scorchPrefab != null && cfg.maxScorchMarks > 0)
            {
                var mark = Pools.Spawn(cfg.scorchPrefab, ground + Vector3.up * (0.015f + Random.value * 0.005f),
                    Quaternion.Euler(0f, Random.value * 360f, 0f));
                mark.transform.localScale = Vector3.one * scale * Random.Range(0.85f, 1.15f);
                Scorches.Enqueue(mark);
                while (Scorches.Count > cfg.maxScorchMarks)
                {
                    var old = Scorches.Dequeue();
                    if (old != null) Pools.Despawn(old);
                }
            }

            Sfx.Play(SfxId.Explosion, ground, Mathf.Clamp(0.25f * scale, 0.2f, 1f), Mathf.Clamp(1.3f - 0.2f * scale, 0.5f, 1.3f));

            // Тряска: сильнее для крупных врагов, слабее вдали от игрока.
            if (gm.CameraRig != null && gm.Player != null)
            {
                float dist = Vector3.Distance(ground, gm.Player.transform.position);
                float falloff = Mathf.Clamp01(1f - dist / 30f);
                gm.CameraRig.AddTrauma(Mathf.Clamp01(0.14f * scale) * falloff);
            }
        }
    }
}
