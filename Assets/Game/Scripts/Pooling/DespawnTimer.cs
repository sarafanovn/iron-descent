using UnityEngine;

namespace DungeonShooter
{
    // Отложенный возврат в пул (замена Destroy(go, t)); работает и для выключенных в пул объектов.
    public class DespawnTimer : MonoBehaviour
    {
        float left;
        bool active;

        public void Begin(float delay)
        {
            left = delay;
            active = true;
        }

        void Update()
        {
            if (!active) return;
            left -= Time.deltaTime;
            if (left > 0f) return;
            active = false;
            Pools.Despawn(gameObject);
        }
    }
}
