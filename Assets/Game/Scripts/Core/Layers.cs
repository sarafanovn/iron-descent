using UnityEngine;

namespace DungeonShooter
{
    // Слои создаёт ProjectSetup (индексы 6–10). Здесь — только константы.
    public static class Layers
    {
        public const int Wall = 6;
        public const int Player = 7;
        public const int Enemy = 8;
        public const int PlayerBullet = 9;
        public const int EnemyBullet = 10;

        public const int WallMask = 1 << Wall;
        public const int PlayerHitMask = (1 << Wall) | (1 << Enemy);   // во что попадают пули игрока
        public const int EnemyHitMask = (1 << Wall) | (1 << Player);   // во что попадают пули врагов

        // Пули не сталкиваются друг с другом и со «своими». Вызывается из ProjectSetup и при старте игры.
        public static void ConfigureCollisions()
        {
            Physics.IgnoreLayerCollision(PlayerBullet, PlayerBullet);
            Physics.IgnoreLayerCollision(EnemyBullet, EnemyBullet);
            Physics.IgnoreLayerCollision(PlayerBullet, EnemyBullet);
            Physics.IgnoreLayerCollision(PlayerBullet, Player);
            Physics.IgnoreLayerCollision(EnemyBullet, Enemy);
        }
    }
}
