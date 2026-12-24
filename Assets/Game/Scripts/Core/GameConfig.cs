using UnityEngine;

namespace DungeonShooter
{
    [CreateAssetMenu(menuName = "DungeonShooter/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Карта")]
        public int mapSize = 61;
        [Tooltip("0 — случайный seed при каждом запуске")]
        public int seed;
        public GameObject wallPrefab;
        public GameObject floorPrefab;
        public Material wallSharedMaterial;
        [Tooltip("Материал сплошной породы вокруг комнат")]
        public Material rockMaterial;
        [Tooltip("Окружение-укрытия у стен комнат (блокируют клетку)")]
        public GameObject[] blockingProps;
        [Tooltip("Разметка на полу (не блокирует)")]
        public GameObject[] decalProps;
        [Tooltip("Предметы на верху стен")]
        public GameObject[] wallTopProps;
        [Tooltip("Пульты/экраны у стен (модель смотрит вдоль +Z)")]
        public GameObject[] wallFaceProps;

        [Header("Сущности")]
        public Player playerPrefab;
        public Enemy chaserPrefab;
        public Enemy fastPrefab;
        public ShooterEnemy shooterPrefab;
        public Turret turretPrefab;
        public Boss bossPrefab;
        public Projectile playerBulletPrefab;
        public Projectile enemyBulletPrefab;
        public Pickup[] pickupPrefabs;
        [Range(0f, 1f)] public float pickupDropChance = 0.06f;

        [Header("Появление врагов (бесконечно, за краем экрана)")]
        [Tooltip("Пауза между появлениями в начале игры, с")]
        [Range(0.1f, 5f)] public float startSpawnInterval = 1.6f;
        [Tooltip("Фора сложности, с: игра начинается так, будто уже прошло столько секунд (темп, лимит, открытые типы, рост HP). Таймер и босс — по реальному времени.")]
        [Range(0f, 300f)] public float difficultyHeadStart = 40f;
        [Tooltip("Минимальная пауза между появлениями, с")]
        [Range(0.02f, 2f)] public float minSpawnInterval = 0.12f;
        [Tooltip("Через сколько секунд пауза сокращается вдвое")]
        [Range(10f, 600f)] public float spawnIntervalHalfLife = 90f;
        [Tooltip("Сколько врагов одновременно в начале")]
        [Range(1, 100)] public int startMaxAlive = 12;
        [Tooltip("Прирост лимита живых врагов за минуту")]
        [Range(0f, 100f)] public float maxAliveGrowthPerMinute = 18f;
        [Tooltip("Абсолютный лимит живых врагов")]
        [Range(10, 400)] public int maxAliveCap = 150;
        [Tooltip("С какой секунды появляются быстрые враги")]
        public float fastUnlockTime = 20f;
        [Tooltip("С какой секунды появляются стрелки")]
        public float shooterUnlockTime = 45f;

        [Header("Турели")]
        [Tooltip("Как часто появляется новая турель, с")]
        [Range(5f, 120f)] public float turretInterval = 20f;
        [Tooltip("Ближе этого (клеток) к игроку турель не ставится")]
        public int turretMinDistance = 12;
        [Tooltip("Дальше этого (клеток) от игрока турель не ставится")]
        public int turretMaxDistance = 20;
        [Tooltip("Радиус ауры турели, м: враги внутри бегут быстрее")]
        [Range(2f, 30f)] public float turretAuraRadius = 10f;
        [Tooltip("Прибавка скорости врагов в ауре (0.35 = +35%)")]
        [Range(0f, 2f)] public float turretAuraSpeedBonus = 0.35f;
        [Tooltip("Каждая живая турель ускоряет появление врагов (0.25 = +25%)")]
        [Range(0f, 1f)] public float turretSpawnBonus = 0.25f;

        [Header("Пульты улучшений")]
        public UpgradeConsole consolePrefab;
        [Tooltip("Сколько пультов одновременно на карте")]
        [Range(0, 6)] public int consoleCount = 2;
        [Tooltip("Пауза перед появлением нового пульта, с")]
        [Range(0f, 120f)] public float consoleRespawnDelay = 15f;
        public int consoleMinDistance = 14;
        public int consoleMaxDistance = 34;

        [Header("Босс")]
        [Tooltip("Как часто приходит босс, с")]
        [Range(30f, 900f)] public float bossInterval = 180f;

        [Header("Эффекты")]
        public GameObject explosionPrefab;
        public GameObject scorchPrefab;
        [Tooltip("Сколько следов от взрывов хранить на полу")]
        [Range(0, 1000)] public int maxScorchMarks = 200;
    }
}
