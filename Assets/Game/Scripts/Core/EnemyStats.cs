using UnityEngine;
using UnityEngine.Serialization;

namespace DungeonShooter
{
    // Параметры одного типа врага (Assets/Game/Settings/Stats/*.asset). Каждый тип использует только свои разделы:
    // все — «Здоровье/Движение/Ближний бой/Смерть»; стрелок, турель и босс — ещё «Стрельба»; босс — «Босс».
    [CreateAssetMenu(menuName = "DungeonShooter/Enemy Stats")]
    public class EnemyStats : ScriptableObject
    {
        [Header("Здоровье")]
        [Tooltip("HP в начале игры")]
        [Range(1, 500)] public int baseHp = 3;
        [Tooltip("Прирост HP за каждую минуту игры (0.15 = +15%)")]
        [FormerlySerializedAs("hpGrowthPerWave")]
        [Range(0f, 1f)] public float hpGrowthPerMinute = 0.15f;

        [Header("Движение")]
        [Tooltip("Скорость, м/с (0 — стоит на месте)")]
        [Range(0f, 15f)] public float moveSpeed = 3.5f;
        [Tooltip("Прирост скорости за минуту (0.03 = +3%)")]
        [FormerlySerializedAs("speedGrowthPerWave")]
        [Range(0f, 0.2f)] public float speedGrowthPerMinute = 0.03f;

        [Header("Ближний бой")]
        [Tooltip("Урон при касании игрока")]
        [Range(0, 10)] public int contactDamage = 1;
        [Tooltip("Дистанция касания, м")]
        [Range(0.3f, 4f)] public float contactRange = 1.2f;
        [Tooltip("Пауза между ударами, с")]
        [Range(0.1f, 5f)] public float contactCooldown = 1f;

        [Header("Стрельба (стрелок, турель, босс)")]
        [Tooltip("Скорость пули, м/с")]
        [Range(2f, 40f)] public float bulletSpeed = 8f;
        [Tooltip("Урон одной пули")]
        [Range(1, 10)] public int bulletDamage = 1;
        [Tooltip("Базовая пауза между залпами/очередями, с")]
        [Range(0.03f, 5f)] public float fireInterval = 1.8f;
        [Tooltip("Ускорение стрельбы за минуту (0.05 = +5%)")]
        [FormerlySerializedAs("fireRateGrowthPerWave")]
        [Range(0f, 0.3f)] public float fireRateGrowthPerMinute = 0.05f;
        [Tooltip("Стрелок: пуль в очереди")]
        [Range(1, 10)] public int burstCount = 3;
        [Tooltip("Стрелок: пауза между пулями в очереди, с")]
        [Range(0.02f, 1f)] public float burstInterval = 0.15f;
        [Tooltip("Дистанция, с которой начинает стрелять, м")]
        [Range(3f, 40f)] public float attackRange = 12f;

        [Header("Босс")]
        [Tooltip("Фаза 3: пауза между призывами стаи, с")]
        [Range(1f, 30f)] public float summonInterval = 6f;
        [Tooltip("Фаза 3: сколько быстрых врагов за призыв")]
        [Range(1, 10)] public int summonCount = 3;

        [Header("Смерть")]
        [Tooltip("Размер взрыва и следа, а также сила тряски экрана (1 — обычный враг)")]
        [Range(0.2f, 5f)] public float deathScale = 1f;

        public int HpAt(float minutes) => Mathf.Max(1, Mathf.RoundToInt(baseHp * (1f + hpGrowthPerMinute * minutes)));
        public float SpeedAt(float minutes) => moveSpeed * (1f + speedGrowthPerMinute * minutes);
        public float FireScaleAt(float minutes) => 1f + fireRateGrowthPerMinute * minutes;
    }
}
