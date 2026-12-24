using UnityEngine;

namespace DungeonShooter
{
    public enum PickupType { Heal, FireRate, Shield }

    // Подбирается по дистанции — без триггеров и физики.
    public class Pickup : MonoBehaviour, IPoolable
    {
        public PickupType type;
        public float radius = 1.2f;
        public float lifetime = 20f;
        float left;

        public void OnSpawned() => left = lifetime;
        public void OnDespawned() { }

        void Update()
        {
            transform.Rotate(0f, 90f * Time.deltaTime, 0f);
            left -= Time.deltaTime;
            if (left <= 0f) { Pools.Despawn(gameObject); return; }

            var player = GameManager.Instance.Player;
            if (player == null || player.Health.IsDead) return;
            var d = player.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude <= radius * radius)
            {
                player.ApplyPickup(type);
                Pools.Despawn(gameObject);
            }
        }
    }
}
