using UnityEngine;

namespace DungeonShooter
{
    // Корень префаба эффекта (взрыв, попадание): гасит вспышку света и возвращает объект в пул (или уничтожает), когда частицы отыграли.
    public class ExplosionFx : MonoBehaviour, IPoolable
    {
        public Light flash;
        public float lifetime = 2.2f;
        public float flashDuration = 0.18f;

        float t, baseIntensity, baseRange;
        bool captured, done;
        ParticleSystem[] systems;

        void Awake()
        {
            systems = GetComponentsInChildren<ParticleSystem>(true);
            if (flash != null && !captured) { baseIntensity = flash.intensity; baseRange = flash.range; captured = true; }
        }

        public void OnSpawned()
        {
            t = 0f;
            done = false;
            foreach (var ps in systems) { ps.Clear(true); ps.Play(true); }
        }

        public void OnDespawned() { }

        void Update()
        {
            if (done) return;
            t += Time.deltaTime;
            if (flash != null)
            {
                flash.range = baseRange * transform.localScale.x;
                flash.intensity = baseIntensity * Mathf.Clamp01(1f - t / flashDuration);
            }
            if (t >= lifetime) { done = true; Pools.Despawn(gameObject); }
        }
    }
}
