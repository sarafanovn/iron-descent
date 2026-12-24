using UnityEngine;

namespace DungeonShooter
{
    public enum TurretPattern { Spiral, Fan, Ring, DoubleSpiral }

    // Стоит на месте; когда игрок ближе attackRange — разворачивается к нему и стреляет паттернами.
    // fireInterval в EnemyStats — пауза для спирали; остальные паттерны используют кратные ей паузы.
    public class Turret : Enemy
    {
        public TurretPattern pattern = TurretPattern.Spiral;
        public Transform muzzle;

        float timer;
        float angle;

        public override void OnSpawned()
        {
            base.OnSpawned();
            timer = 0.5f;
            angle = 0f;
        }

        public override void Init(float minutesPlayed)
        {
            base.Init(minutesPlayed);
            pattern = (TurretPattern)Random.Range(0, 4);
        }

        protected override void Update()
        {
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) return;
            var player = FindPlayer();
            if (player == null) return;
            var delta = player.transform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > stats.attackRange * stats.attackRange) return;
            FaceTowards(player.transform.position);   // в радиусе поражения стволы всегда смотрят на игрока

            float scale = stats.FireScaleAt(minutes);
            float baseInterval = stats.fireInterval;
            timer -= Time.deltaTime;
            if (timer > 0f) return;

            int n;
            switch (pattern)
            {
                case TurretPattern.Spiral:
                    angle += 17f;
                    n = BulletPatterns.RingInto(3, angle, 0);
                    timer = baseInterval / scale;
                    break;
                case TurretPattern.DoubleSpiral:
                    angle += 13f;
                    n = BulletPatterns.RingInto(4, angle, 0);
                    n = BulletPatterns.RingInto(4, -angle, n);
                    timer = baseInterval * 1.5f / scale;
                    break;
                case TurretPattern.Fan:
                    n = BulletPatterns.FanInto(delta.normalized, 5 + (int)minutes, 70f, 0);
                    timer = baseInterval * 7.5f / scale;
                    break;
                default:
                    angle += 7f;
                    n = BulletPatterns.RingInto(12 + (int)(minutes * 2f), angle, 0);
                    timer = baseInterval * 11f / scale;
                    break;
            }
            for (int i = 0; i < n; i++) Fire(muzzle, BulletPatterns.Buffer[i]);
        }
    }
}
