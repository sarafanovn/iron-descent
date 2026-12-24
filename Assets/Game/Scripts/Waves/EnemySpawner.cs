using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    // Бесконечное появление врагов за краем экрана. Чем дольше игра, тем чаще появляются враги,
    // тем больше их одновременно и тем они сильнее (EnemyStats.*PerMinute).
    // Плюс «цели»: турели по таймеру (усиливают орду, пока живы; из них всегда выпадает бонус)
    // и пульты улучшений, которые охраняет турель.
    public class EnemySpawner : MonoBehaviour
    {
        const int MaxSpawnDistance = 18;   // клеток: достаточно далеко, чтобы быть за экраном, и близко, чтобы быстро добежать

        public struct IndicatorTarget { public Vector3 position; public Color color; }

        public int AliveCount => alive.Count;
        public int MaxAlive { get; private set; }
        public float SpawnInterval { get; private set; }
        // Elapsed — реальное время выживания (таймер); DifficultyTime — время для расчёта сложности (с форой).
        public float Elapsed { get; private set; }
        public float DifficultyTime => Elapsed + GameManager.Instance.Config.difficultyHeadStart;
        public float Minutes => DifficultyTime / 60f;
        public Boss CurrentBoss { get; private set; }
        public int TurretCount => turrets.Count;

        readonly HashSet<Enemy> alive = new HashSet<Enemy>();
        readonly List<Turret> turrets = new List<Turret>();
        readonly List<UpgradeConsole> consoles = new List<UpgradeConsole>();
        readonly List<IndicatorTarget> targets = new List<IndicatorTarget>();
        System.Random rng;
        float spawnTimer, turretTimer, consoleTimer;
        float nextBossTime;
        bool running;
        Camera cam;

        public void Begin()
        {
            var cfg = GameManager.Instance.Config;
            rng = new System.Random(GameManager.Instance.Seed + 1);
            GameEvents.EnemyKilled += OnEnemyKilled;
            cam = Camera.main;
            nextBossTime = cfg.bossInterval;
            spawnTimer = 0.5f;
            turretTimer = cfg.turretInterval * 0.5f;
            consoleTimer = 2f;
            running = true;
        }

        internal void SpawnBenchmarkCrowd(IReadOnlyList<Vector2Int> cells)
        {
            var gm = GameManager.Instance;
            rng = new System.Random(gm.Seed + 1);
            foreach (var cell in cells)
            {
                var enemy = SpawnEnemy(gm.Config.chaserPrefab, LevelGrid.CellToWorld(cell));
                enemy.Health.Invulnerable = true;
            }
        }

        void OnDestroy() => GameEvents.EnemyKilled -= OnEnemyKilled;

        void Update()
        {
            var gm = GameManager.Instance;
            if (!running || gm.State != GameState.Playing) return;
            var cfg = gm.Config;
            float dt = Time.deltaTime;
            Elapsed += dt;

            // Каждая живая турель ускоряет появление врагов.
            float baseInterval = Mathf.Max(cfg.minSpawnInterval, cfg.startSpawnInterval * Mathf.Pow(0.5f, DifficultyTime / cfg.spawnIntervalHalfLife));
            SpawnInterval = Mathf.Max(cfg.minSpawnInterval, baseInterval / (1f + cfg.turretSpawnBonus * turrets.Count));
            MaxAlive = Mathf.Min(cfg.maxAliveCap, cfg.startMaxAlive + Mathf.RoundToInt(cfg.maxAliveGrowthPerMinute * Minutes));

            if (Elapsed >= nextBossTime && (CurrentBoss == null || CurrentBoss.Health.IsDead))
            {
                nextBossTime += cfg.bossInterval;
                var bossCell = PickOffscreenCell(gm, 1.5f);
                if (bossCell.HasValue) SpawnEnemy(cfg.bossPrefab, LevelGrid.CellToWorld(bossCell.Value));
            }

            turretTimer -= dt;
            if (turretTimer <= 0f)
            {
                turretTimer = cfg.turretInterval;
                var cell = PickRoomCell(gm, cfg.turretMinDistance, cfg.turretMaxDistance);
                if (cell.HasValue) SpawnEnemy(cfg.turretPrefab, LevelGrid.CellToWorld(cell.Value));
            }

            consoles.RemoveAll(c => c == null || c.Used);
            if (consoles.Count < cfg.consoleCount)
            {
                consoleTimer -= dt;
                if (consoleTimer <= 0f)
                {
                    consoleTimer = cfg.consoleRespawnDelay;
                    PlaceConsole(gm);
                }
            }

            spawnTimer -= dt;
            while (spawnTimer <= 0f)
            {
                spawnTimer += SpawnInterval;
                if (AliveCount >= MaxAlive) continue;
                var cell = PickOffscreenCell(gm, 1f);
                if (cell.HasValue) SpawnEnemy(PickPrefab(cfg), LevelGrid.CellToWorld(cell.Value));
            }
        }

        Enemy PickPrefab(GameConfig cfg)
        {
            float t = DifficultyTime;
            var options = new List<Enemy> { cfg.chaserPrefab, cfg.chaserPrefab };
            if (t >= cfg.fastUnlockTime) { options.Add(cfg.fastPrefab); options.Add(cfg.fastPrefab); }
            if (t >= cfg.shooterUnlockTime) options.Add(cfg.shooterPrefab);
            return options[rng.Next(options.Count)];
        }

        // Пульт в комнате подальше от игрока + охраняющая турель рядом.
        void PlaceConsole(GameManager gm)
        {
            var cfg = gm.Config;
            var cell = PickRoomCell(gm, cfg.consoleMinDistance, cfg.consoleMaxDistance);
            if (!cell.HasValue) return;
            var console = Instantiate(cfg.consolePrefab, LevelGrid.CellToWorld(cell.Value), Quaternion.Euler(0f, rng.Next(4) * 90f, 0f));
            int guardCount = Minutes >= 3f ? 2 : 1;
            for (int i = 0; i < guardCount; i++)
            {
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    var g = cell.Value + new Vector2Int(rng.Next(-3, 4), rng.Next(-3, 4));
                    if ((g - cell.Value).sqrMagnitude < 4 || !gm.Level.IsWalkable(g)) continue;
                    console.guards.Add(SpawnEnemy(cfg.turretPrefab, LevelGrid.CellToWorld(g)));
                    break;
                }
            }
            consoles.Add(console);
        }

        public void OnConsoleUsed(UpgradeConsole console)
        {
            consoles.Remove(console);
            consoleTimer = GameManager.Instance.Config.consoleRespawnDelay;
        }

        // Враги в радиусе ауры живой турели бегут быстрее.
        public float SpeedMultiplierAt(Vector3 position)
        {
            var cfg = GameManager.Instance.Config;
            float r2 = cfg.turretAuraRadius * cfg.turretAuraRadius;
            foreach (var t in turrets)
            {
                if (t == null) continue;
                var d = t.transform.position - position;
                d.y = 0f;
                if (d.sqrMagnitude <= r2) return 1f + cfg.turretAuraSpeedBonus;
            }
            return 1f;
        }

        // Цели для стрелок у края экрана: турели и пульты.
        public List<IndicatorTarget> IndicatorTargets()
        {
            targets.Clear();
            foreach (var t in turrets)
                if (t != null) targets.Add(new IndicatorTarget { position = t.transform.position, color = OffscreenIndicators.TurretColor });
            foreach (var c in consoles)
                if (c != null && !c.Used)
                    targets.Add(new IndicatorTarget
                    {
                        position = c.transform.position,
                        color = c.Ready ? OffscreenIndicators.ConsoleReady : OffscreenIndicators.ConsoleLocked,
                    });
            return targets;
        }

        // Проходимая клетка вне поля зрения камеры (с запасом margin по краям), не дальше MaxSpawnDistance клеток от игрока.
        Vector2Int? PickOffscreenCell(GameManager gm, float sizeMargin)
        {
            var grid = gm.Level;
            var playerCell = LevelGrid.WorldToCell(gm.Player.transform.position);
            for (int i = 0; i < 60; i++)
            {
                var c = playerCell + new Vector2Int(rng.Next(-MaxSpawnDistance, MaxSpawnDistance + 1), rng.Next(-MaxSpawnDistance, MaxSpawnDistance + 1));
                if (!grid.IsWalkable(c)) continue;
                if (!IsOffscreen(LevelGrid.CellToWorld(c), 0.08f * sizeMargin)) continue;
                return c;
            }
            return null;
        }

        // Свободная клетка внутри комнаты (не у стены), вне экрана, на расстоянии [min, max] клеток от игрока.
        Vector2Int? PickRoomCell(GameManager gm, int minDistance, int maxDistance)
        {
            var grid = gm.Level;
            var playerCell = LevelGrid.WorldToCell(gm.Player.transform.position);
            for (int i = 0; i < 80; i++)
            {
                var room = grid.Rooms[rng.Next(grid.Rooms.Count)];
                var c = new Vector2Int(rng.Next(room.xMin + 1, room.xMax - 1), rng.Next(room.yMin + 1, room.yMax - 1));
                int d = Mathf.Abs(c.x - playerCell.x) + Mathf.Abs(c.y - playerCell.y);
                if (d < minDistance || d > maxDistance || !grid.IsWalkable(c)) continue;
                if (!IsOffscreen(LevelGrid.CellToWorld(c), 0.05f)) continue;
                return c;
            }
            return null;
        }

        bool IsOffscreen(Vector3 world, float margin)
        {
            if (cam == null) return true;
            var v = cam.WorldToViewportPoint(world + Vector3.up);
            return v.z < 0f || v.x < -margin || v.x > 1f + margin || v.y < -margin || v.y > 1f + margin;
        }

        Enemy SpawnEnemy(Enemy prefab, Vector3 position)
        {
            var e = Pools.Spawn(prefab, position, Quaternion.Euler(0f, rng.Next(0, 360), 0f));
            e.Init(Minutes);
            if (e is Boss boss) CurrentBoss = boss;
            if (e is Turret turret) turrets.Add(turret);
            alive.Add(e);
            return e;
        }

        public void SummonNear(Enemy source, int count)
        {
            if (AliveCount >= MaxAlive) return;
            var gm = GameManager.Instance;
            var center = LevelGrid.WorldToCell(source.transform.position);
            var playerCell = LevelGrid.WorldToCell(gm.Player.transform.position);
            for (int i = 0; i < count; i++)
            {
                var c = center + new Vector2Int(rng.Next(-3, 4), rng.Next(-3, 4));
                if (gm.Level.IsWalkable(c) && (c - playerCell).sqrMagnitude > 4)
                    SpawnEnemy(gm.Config.fastPrefab, LevelGrid.CellToWorld(c));
            }
        }

        void OnEnemyKilled(Enemy e)
        {
            if (!alive.Remove(e)) return;
            var cfg = GameManager.Instance.Config;
            bool isTurret = e is Turret;
            if (isTurret) turrets.Remove((Turret)e);
            // Турель — гарантированный бонус; остальные — с шансом.
            if (cfg.pickupPrefabs.Length > 0 && (isTurret || rng.NextDouble() < cfg.pickupDropChance))
            {
                var prefab = cfg.pickupPrefabs[rng.Next(cfg.pickupPrefabs.Length)];
                var pos = e.transform.position;
                Pools.Spawn(prefab, new Vector3(pos.x, 0.5f, pos.z), Quaternion.identity);
            }
        }
    }
}
