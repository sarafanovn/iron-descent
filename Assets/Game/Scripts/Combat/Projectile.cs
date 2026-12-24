using UnityEngine;

namespace DungeonShooter
{
    // Два режима (флаг simplePhysics):
    //  • наивный — Rigidbody + выпуклый MeshCollider, попадания через OnCollisionEnter;
    //  • простой — движение в коде + Raycast по маске слоёв, физический движок не участвует.
    public class Projectile : MonoBehaviour, IPoolable
    {
        public float speed = 12f;
        public float lifetime = 4f;
        public int damage = 1;
        public int hitMask = Layers.EnemyHitMask;
        [Tooltip("Эффект попадания (искры цвета пули); при истечении времени жизни играется уменьшенным")]
        public GameObject impactPrefab;

        public bool IsAlive { get; private set; }

        Vector3 direction;
        float age;
        bool usePhysics;
        Rigidbody body;
        Collider col;
        float radius;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            col = GetComponent<Collider>();
            radius = transform.lossyScale.x * 0.5f;   // пуля — сфера диаметром scale
        }

        public void Launch(Vector3 dir, float launchSpeed, int launchDamage, bool physics)
        {
            IsAlive = true;
            damage = launchDamage;
            age = 0f;
            direction = dir;
            speed = launchSpeed;
            usePhysics = physics && body != null;
            transform.rotation = Quaternion.LookRotation(dir);

            if (col != null) col.enabled = usePhysics;
            if (body != null)
            {
                body.isKinematic = !usePhysics;
                body.detectCollisions = usePhysics;
                if (usePhysics) body.linearVelocity = dir * launchSpeed;
            }
        }

        void Update()
        {
            if (!IsAlive) return;
            age += Time.deltaTime;
            if (age >= lifetime)
            {
                SpawnImpact(transform.position, -direction, 0.5f);   // погасла в воздухе — маленькое облачко
                ProjectileSpawner.Despawn(this);
                return;
            }
            if (usePhysics) return;

            float step = speed * Time.deltaTime;
            // SphereCast с радиусом пули: луч нулевой толщины проскакивает над низкими врагами.
            if (Physics.SphereCast(transform.position, radius, direction, out var hit, step, hitMask, QueryTriggerInteraction.Ignore))
            {
                Hit(hit.collider, hit.point, hit.normal);
                return;
            }
            transform.position += direction * step;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!IsAlive || !usePhysics) return;
            var contact = collision.GetContact(0);
            Hit(collision.collider, contact.point, contact.normal);
        }

        void Hit(Collider other, Vector3 point, Vector3 normal)
        {
            SpawnImpact(point, normal, 1f);
            if ((hitMask & (1 << other.gameObject.layer)) != 0)
            {
                var health = other.GetComponentInParent<Health>();
                if (health != null && health.TakeDamage(damage) && other.gameObject.layer == Layers.Enemy)
                    Sfx.Play(SfxId.Hit, point, 0.4f);
            }
            ProjectileSpawner.Despawn(this);
        }

        void SpawnImpact(Vector3 point, Vector3 normal, float scale)
        {
            if (impactPrefab == null) return;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-4f) normal = -direction;
            var fx = Pools.Spawn(impactPrefab, point, Quaternion.LookRotation(normal.normalized));
            fx.transform.localScale = Vector3.one * scale;
        }

        public void OnSpawned() { }

        public void OnDespawned()
        {
            IsAlive = false;
            if (body != null && !body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }

        internal void MarkDead() => IsAlive = false;
    }
}
