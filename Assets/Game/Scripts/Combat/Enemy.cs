using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace DungeonShooter
{
    // Базовый враг-преследователь. Все числа — в ассете EnemyStats (Assets/Game/Settings/Stats).
    // Переиспользуется пулом (IPoolable). Флаги оптимизаций:
    //  • cacheComponents — кэш ссылок вместо FindAnyObjectByType/GetComponentsInChildren каждый кадр (ЛР 1);
    //  • usePathCache — путь пересчитывается раз в RepathInterval и берётся из кэша (ЛР 2, 4), иначе — каждый кадр;
    //  • leakMode — две намеренные утечки (ЛР 5): копии материала при вспышке и неотписанное событие.
    [RequireComponent(typeof(Health))]
    public class Enemy : MonoBehaviour, IPoolable
    {
        public EnemyStats stats;

        const float RepathInterval = 0.3f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("DS.Enemy.Update");

        public Health Health { get; private set; }
        public EnemyAnimator Animator { get; private set; }

        protected float minutes;
        protected float moveSpeed;
        float contactTimer;
        IReadOnlyList<Vector2Int> path;
        int pathIndex;
        float repathTimer;
        Vector2Int lastTargetCell = new Vector2Int(int.MinValue, 0);
        Renderer[] cachedRenderers;
        Color[] originalColors;
        Coroutine flashRoutine;
        MaterialPropertyBlock block;
        bool usedMaterialCopies;
        bool subscribed;
        float rage;   // ярость: союзник погиб рядом → чуть быстрее (повод для подписки на событие)

        protected virtual void Awake()
        {
            Health = GetComponent<Health>();
            Animator = GetComponent<EnemyAnimator>();
            moveSpeed = stats.moveSpeed;
            cachedRenderers = GetComponentsInChildren<Renderer>();
            // Исходные цвета берём один раз из общих материалов — иначе при двух быстрых попаданиях «исходным» станет белый.
            originalColors = new Color[cachedRenderers.Length];
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                var shared = cachedRenderers[i].sharedMaterial;
                originalColors[i] = shared != null && shared.HasProperty(BaseColorId) ? shared.GetColor(BaseColorId) : Color.white;
            }
            Health.Died += _ => Die();
            Health.Damaged += () =>
            {
                if (flashRoutine != null) StopCoroutine(flashRoutine);
                flashRoutine = StartCoroutine(Flash());
                if (Animator != null) Animator.Hit();
            };
        }

        // ЛР 5, утечка №1: в leakMode подписка на глобальное событие не снимается — делегат удерживает
        // уничтоженного врага («Leaked Managed Shell» в Memory Profiler), а при пуле подписки ещё и копятся.
        void OnEnable()
        {
            if (Opt.Settings.leakMode) { GameEvents.EnemyKilled += OnAllyKilled; return; }
            if (!subscribed) { GameEvents.EnemyKilled += OnAllyKilled; subscribed = true; }
        }

        void OnDisable()
        {
            if (!subscribed) return;
            GameEvents.EnemyKilled -= OnAllyKilled;
            subscribed = false;
        }

        void OnAllyKilled(Enemy other)
        {
            if (this == null || other == this || !isActiveAndEnabled) return;   // уничтоженный объект (утечка) — ничего не делаем
            if ((other.transform.position - transform.position).sqrMagnitude < 64f) rage = Mathf.Min(rage + 0.05f, 0.3f);
        }

        // minutesPlayed — сколько минут идёт игра: от этого растут HP, скорость и темп стрельбы.
        public virtual void Init(float minutesPlayed)
        {
            minutes = minutesPlayed;
            Health.SetMax(stats.HpAt(minutes));
            Health.Invulnerable = false;
            moveSpeed = stats.SpeedAt(minutes);
        }

        public virtual void OnSpawned()
        {
            contactTimer = 0f;
            rage = 0f;
            path = null; // Путь принадлежит кэшу или общему буферу A*, а не врагу.
            pathIndex = 0;
            repathTimer = Random.value * RepathInterval;   // разносим пересчёты разных врагов по кадрам
            lastTargetCell = new Vector2Int(int.MinValue, 0);
        }

        public virtual void OnDespawned()
        {
            StopAllCoroutines();
            flashRoutine = null;
            foreach (var r in cachedRenderers)
            {
                if (r == null) continue;
                r.SetPropertyBlock(null);
            }
            if (usedMaterialCopies)
                for (int i = 0; i < cachedRenderers.Length; i++) cachedRenderers[i].material.SetColor(BaseColorId, originalColors[i]);
        }

        protected Player FindPlayer()
        {
            var gm = GameManager.Instance;
            // ЛР 1: без кэширования — поиск по сцене каждый кадр.
            return gm.Settings.cacheComponents ? gm.Player : FindAnyObjectByType<Player>();
        }

        protected virtual void Update()
        {
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) return;
            using (UpdateMarker.Auto())
            {
                var player = FindPlayer();
                if (player == null) return;
                ChaseTarget(player.transform.position);
                TryContactDamage(player);
            }
        }

        protected void TryContactDamage(Player player)
        {
            contactTimer -= Time.deltaTime;
            if (contactTimer > 0f || stats.contactDamage <= 0) return;
            var delta = player.transform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude <= stats.contactRange * stats.contactRange && player.Health.TakeDamage(stats.contactDamage))
                contactTimer = stats.contactCooldown;
        }

        protected void ChaseTarget(Vector3 target)
        {
            if (moveSpeed <= 0f) return;
            var grid = GameManager.Instance.Level;
            var myCell = LevelGrid.WorldToCell(transform.position);
            var targetCell = LevelGrid.WorldToCell(target);

            if (!Opt.Settings.usePathCache)
            {
                // Наивно: полный поиск пути каждый кадр.
                path = Pathfinder.FindPath(grid, myCell, targetCell);
                pathIndex = 1;
                lastTargetCell = new Vector2Int(int.MinValue, 0);
            }
            else
            {
                // Пустой или пройденный путь не сбрасывает таймер: иначе у цели поиск идёт каждый кадр.
                repathTimer -= Time.deltaTime;
                if (path == null || repathTimer <= 0f || targetCell != lastTargetCell)
                {
                    path = Pathfinder.FindPathCached(grid, myCell, targetCell);
                    pathIndex = 1;
                    repathTimer = lastTargetCell.x == int.MinValue ? RepathInterval + Mathf.Max(0f, repathTimer) : RepathInterval;
                    lastTargetCell = targetCell;
                }
                // Идём по сохранённому пути: пропускаем уже достигнутые точки.
                while (pathIndex < path.Count && (LevelGrid.CellToWorld(path[pathIndex]) - transform.position).sqrMagnitude < 0.09f)
                    pathIndex++;
            }

            Vector3 waypoint;
            if (pathIndex >= path.Count) waypoint = target; // нет следующей клетки — идём прямо к цели
            else waypoint = LevelGrid.CellToWorld(path[pathIndex]);

            MoveTowards(waypoint);
        }

        protected void MoveTowards(Vector3 point)
        {
            var delta = point - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.0025f) return;
            var dir = delta.normalized;
            float speed = moveSpeed * (1f + rage) * GameManager.Instance.Spawner.SpeedMultiplierAt(transform.position);   // аура турели
            transform.position += dir * Mathf.Min(speed * Time.deltaTime, delta.magnitude);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
        }

        protected void FaceTowards(Vector3 point)
        {
            var d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 540f * Time.deltaTime);
        }

        protected void Fire(Transform muzzle, Vector3 dir)
        {
            ProjectileSpawner.Spawn(GameManager.Instance.Config.enemyBulletPrefab, muzzle.position, dir, stats.bulletSpeed * (1f + 0.03f * minutes), stats.bulletDamage);
            if (Animator != null) Animator.Recoil();
            Sfx.Play(SfxId.EnemyShoot, muzzle.position, 0.35f);
        }

        // ЛР 5, утечка №2: в leakMode renderer.material создаёт копию материала, которая не уничтожается вместе с врагом.
        // Без утечки — MaterialPropertyBlock (копий нет).
        IEnumerator Flash()
        {
            var settings = GameManager.Instance.Settings;
            var renderers = settings.cacheComponents ? cachedRenderers : GetComponentsInChildren<Renderer>();
            if (settings.leakMode)
            {
                usedMaterialCopies = true;
                foreach (var r in renderers) r.material.SetColor(BaseColorId, Color.white);
                yield return new WaitForSeconds(0.08f);
                for (int i = 0; i < renderers.Length && i < originalColors.Length; i++)
                    if (renderers[i] != null) renderers[i].material.SetColor(BaseColorId, originalColors[i]);
            }
            else
            {
                block ??= new MaterialPropertyBlock();
                block.SetColor(BaseColorId, Color.white);
                foreach (var r in renderers) r.SetPropertyBlock(block);
                yield return new WaitForSeconds(0.08f);
                foreach (var r in renderers) if (r != null) r.SetPropertyBlock(null);
            }
            flashRoutine = null;
        }

        protected virtual void Die()
        {
            GameEvents.RaiseEnemyKilled(this);
            DeathFx.Play(transform.position, stats.deathScale);
            Pools.Despawn(gameObject);
        }
    }
}
