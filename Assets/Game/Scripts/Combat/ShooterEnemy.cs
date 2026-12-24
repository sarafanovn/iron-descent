using UnityEngine;

namespace DungeonShooter
{
    // Всегда бежит на игрока; при прямой видимости и дистанции < attackRange стреляет очередями с упреждением на ходу.
    public class ShooterEnemy : Enemy
    {
        public Transform muzzle;

        float cooldown = 1f;
        float burstTimer;
        int shotsLeft;

        public override void OnSpawned()
        {
            base.OnSpawned();
            cooldown = 1f;
            burstTimer = 0f;
            shotsLeft = 0;
        }

        protected override void Update()
        {
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) return;
            var player = FindPlayer();
            if (player == null) return;

            var target = player.transform.position;
            var from = muzzle.position;
            var toPlayer = target + Vector3.up - from;
            bool inRange = toPlayer.magnitude < stats.attackRange;
            bool visible = inRange && !Physics.Raycast(from, toPlayer.normalized, toPlayer.magnitude, Layers.WallMask);

            ChaseTarget(target);
            if (visible) Shoot(player);
            TryContactDamage(player);
        }

        void Shoot(Player player)
        {
            float dt = Time.deltaTime;
            if (shotsLeft == 0)
            {
                cooldown -= dt;
                if (cooldown > 0f) return;
                shotsLeft = stats.burstCount;
                burstTimer = 0f;
                cooldown = stats.fireInterval / stats.FireScaleAt(minutes);
            }
            burstTimer -= dt;
            if (burstTimer > 0f) return;
            burstTimer = stats.burstInterval;
            shotsLeft--;
            Fire(muzzle, Aim.Lead(muzzle.position, player.transform.position, player.Velocity, stats.bulletSpeed));
        }
    }
}
