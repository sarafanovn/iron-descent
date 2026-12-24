using UnityEngine;

namespace DungeonShooter
{
    // Три фазы по доле HP: веер → двойная спираль → кольца + призыв стаи быстрых преследователей.
    public class Boss : Enemy
    {
        public Transform muzzle;

        float fireTimer, summonTimer, angle;

        public override void OnSpawned()
        {
            base.OnSpawned();
            fireTimer = 1f;
            summonTimer = stats.summonInterval;
            angle = 0f;
        }

        public int Phase => Health.Current > Health.Max * 2 / 3 ? 1 : Health.Current > Health.Max / 3 ? 2 : 3;

        protected override void Update()
        {
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) return;
            var player = FindPlayer();
            if (player == null) return;

            ChaseTarget(player.transform.position);
            TryContactDamage(player);

            float dt = Time.deltaTime;
            float interval = stats.fireInterval;   // базовая пауза фазы 1
            fireTimer -= dt;
            if (fireTimer <= 0f)
            {
                int n;
                var toPlayer = player.transform.position - muzzle.position;
                toPlayer.y = 0f;
                switch (Phase)
                {
                    case 1:
                        n = BulletPatterns.FanInto(toPlayer.normalized, 7, 60f, 0);
                        fireTimer = interval;
                        break;
                    case 2:
                        angle += 11f;
                        n = BulletPatterns.RingInto(5, angle, 0);
                        n = BulletPatterns.RingInto(5, -angle, n);
                        fireTimer = interval * 0.25f;
                        break;
                    default:
                        angle += 7.5f;
                        n = BulletPatterns.RingInto(24, angle, 0);
                        fireTimer = interval * 1.35f;
                        break;
                }
                for (int i = 0; i < n; i++) Fire(muzzle, BulletPatterns.Buffer[i]);
            }

            if (Phase == 3)
            {
                summonTimer -= dt;
                if (summonTimer <= 0f)
                {
                    summonTimer = stats.summonInterval;
                    gm.Spawner.SummonNear(this, stats.summonCount);
                }
            }
        }
    }
}
