using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DungeonShooter
{
    public enum GameState { Title, Playing, Paused, Lost }

    // Singleton: собирает уровень, спавнит игрока, запускает бесконечное появление врагов, перезапускает сцену.
    [RequireComponent(typeof(LevelBuilder), typeof(EnemySpawner))]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] OptimizationSettings settings;
        [SerializeField] GameConfig config;
        [SerializeField] CameraRig cameraRig;

        public OptimizationSettings Settings => settings;
        public GameConfig Config => config;
        public CameraRig CameraRig => cameraRig;
        public LevelGrid Level { get; private set; }
        public Player Player { get; private set; }
        public EnemySpawner Spawner { get; private set; }
        public LevelBuilder Builder { get; private set; }
        public GameState State { get; private set; }
        public int Kills { get; private set; }
        public int Seed { get; private set; }
        public int PlayStartFrame { get; private set; } = -1;

        // Стартовый экран показывается только при первом запуске (сбрасывается вместе с доменом при входе в Play Mode).
        // Если игра запущена из главного меню, экран уже показан там.
        public static bool TitleShown { get; set; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            GameEvents.ResetAll();
            Layers.ConfigureCollisions();
            ProjectileSpawner.ResetStats();
            Pathfinder.ResetStats();
            DeathFx.Reset();
            Pools.Clear();
            Spawner = GetComponent<EnemySpawner>();
            Builder = GetComponent<LevelBuilder>();
        }

        void Start()
        {
            // Префабы создаёт ProjectSetup; если после изменения кода его не запустили — одно понятное сообщение вместо лавины исключений.
            if (config.consolePrefab == null || config.explosionPrefab == null || config.playerPrefab == null)
            {
                Debug.LogError("[DungeonShooter] В GameConfig нет префабов. Выйдите из Play и запустите меню DungeonShooter → Setup Project.");
                enabled = false;
                Spawner.enabled = false;
                return;
            }
            Seed = ReleaseBenchmark.Active ? ReleaseBenchmark.Seed : config.seed != 0 ? config.seed : System.Environment.TickCount;
            Level = LevelGenerator.Generate(config.mapSize, Seed);
            LevelDecorator.Decorate(Level, Seed, KindsOf(config));
            Builder.Build(Level, config, settings);

            Player = Instantiate(config.playerPrefab, LevelGrid.CellToWorld(Level.PlayerStartCell), Quaternion.identity);
            cameraRig.Follow(Player);

            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.PlayerDied += OnPlayerDied;
            if (!ReleaseBenchmark.Active) Spawner.Begin();
            if (TitleShown) StartGameplay();
            else { State = GameState.Title; Time.timeScale = 0f; }
        }

        public static LevelDecorator.Kinds KindsOf(GameConfig c) => new LevelDecorator.Kinds
        {
            blocking = c.blockingProps.Length,
            decal = c.decalProps.Length,
            wallTop = c.wallTopProps.Length,
            wallFace = c.wallFaceProps.Length,
        };

        void OnDestroy()
        {
            GameEvents.EnemyKilled -= OnEnemyKilled;
            GameEvents.PlayerDied -= OnPlayerDied;
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (ReleaseBenchmark.Active) return;
            GameInput.Refresh();
            Cursor.visible = !GameInput.UsingGamepad;
            if (State == GameState.Title) { if (GameInput.AnyPressed) StartGameplay(); }
            else if (State == GameState.Lost) { if (GameInput.RestartPressed) Restart(); }
            else if (GameInput.PausePressed || (State == GameState.Paused && GameInput.BackPressed)) TogglePause();
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) { State = GameState.Paused; Time.timeScale = 0f; }
            else if (State == GameState.Paused) { State = GameState.Playing; Time.timeScale = 1f; }
        }

        void StartGameplay()
        {
            TitleShown = true;
            State = GameState.Playing;
            Time.timeScale = 1f;
            PlayStartFrame = Time.frameCount;   // нажатие «любой кнопки» не должно сразу стрелять или делать рывок
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public static void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void OnEnemyKilled(Enemy e) => Kills++;
        void OnPlayerDied() => State = GameState.Lost;
    }
}
