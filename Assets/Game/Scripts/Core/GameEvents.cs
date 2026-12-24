using System;

namespace DungeonShooter
{
    // Observer: глобальные игровые события. Подписчики обязаны отписываться (иначе — утечка, см. ЛР 5).
    public static class GameEvents
    {
        public static event Action<Enemy> EnemyKilled;
        public static event Action PlayerDied;

        public static void RaiseEnemyKilled(Enemy e) => EnemyKilled?.Invoke(e);

        // Сколько обработчиков висит на событии — растёт при утечке подписок (ЛР 5).
        public static int EnemyKilledSubscribers => EnemyKilled?.GetInvocationList().Length ?? 0;
        public static void RaisePlayerDied() => PlayerDied?.Invoke();

        // Вызывается при старте сцены: статические события переживают перезагрузку сцены.
        public static void ResetAll()
        {
            EnemyKilled = null;
            PlayerDied = null;
        }
    }
}
