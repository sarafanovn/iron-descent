using UnityEngine;

namespace DungeonShooter
{
    // Все параметры игрока в одном ассете (Assets/Game/Settings/Stats/Player.asset).
    // Значения читаются каждый кадр — их можно менять прямо во время игры.
    [CreateAssetMenu(menuName = "DungeonShooter/Player Stats")]
    public class PlayerStats : ScriptableObject
    {
        [Header("Здоровье")]
        [Tooltip("Максимум HP. Регенерации нет.")]
        [Range(1, 20)] public int maxHp = 5;
        [Tooltip("Неуязвимость после полученного удара, с (модель мигает)")]
        [Range(0f, 3f)] public float hurtInvulnerability = 1f;

        [Header("Движение")]
        [Tooltip("Скорость ходьбы, м/с")]
        [Range(1f, 15f)] public float moveSpeed = 6f;
        [Tooltip("Как быстро ноги разворачиваются по направлению движения, °/с")]
        [Range(90f, 1440f)] public float legsTurnSpeed = 720f;

        [Header("Рывок (Shift)")]
        [Tooltip("Скорость во время рывка, м/с")]
        [Range(5f, 40f)] public float dashSpeed = 18f;
        [Tooltip("Длительность рывка, с. Всё это время игрок неуязвим.")]
        [Range(0.05f, 0.6f)] public float dashDuration = 0.18f;
        [Tooltip("Перезарядка рывка, с")]
        [Range(0.2f, 6f)] public float dashCooldown = 2f;

        [Header("Стрельба (ЛКМ)")]
        [Tooltip("Пауза между выстрелами, с (меньше — чаще)")]
        [Range(0.03f, 1f)] public float fireInterval = 0.12f;
        [Tooltip("Скорость пули, м/с")]
        [Range(5f, 60f)] public float bulletSpeed = 22f;
        [Tooltip("Урон одной пули")]
        [Range(1, 20)] public int bulletDamage = 1;
        [Tooltip("Случайный разброс, ° (0 — точно в курсор)")]
        [Range(0f, 20f)] public float spreadDeg = 2f;
        [Tooltip("Высота, с которой вылетают пули, м")]
        [Range(0.3f, 2f)] public float muzzleHeight = 1f;

        [Header("Верхняя часть тела")]
        [Tooltip("Максимальный поворот корпуса относительно ног, °. Больше — разворачиваются и ноги.")]
        [Range(30f, 180f)] public float maxTorsoTwist = 110f;

        [Header("Бонусы")]
        [Tooltip("Множитель скорострельности от бонуса")]
        [Range(1f, 3f)] public float fireRateBoost = 1.6f;
        [Tooltip("Длительность бонуса скорострельности, с")]
        [Range(1f, 30f)] public float fireRateBoostDuration = 8f;
    }
}
