using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Меню паузы (Esc): продолжить / заново + переключатели OptimizationSettings («наивно ↔ оптимизировано») и оверлея статистики.
    // Изменения пишутся прямо в ассет настроек, поэтому в редакторе сохраняются и после выхода из Play Mode.
    public class PauseMenu : MonoBehaviour
    {
        public GameObject panel;
        public Button resumeButton;
        public Button restartButton;
        public Button quitButton;
        public Button menuButton;
        public Toggle statsToggle;
        public StatsOverlay stats;

        [Header("Флаги оптимизаций")]
        public Toggle cacheComponents;
        public Toggle simplePhysics;
        public Toggle staticWalls;
        public Toggle leakMode;
        public Toggle allocFreeUI;
        public Toggle usePooling;
        public Toggle aStar;
        public Toggle optimizedAStar;
        public Toggle usePathCache;
        public Toggle precomputedPatterns;

        bool bound;

        void Start()
        {
            resumeButton.onClick.AddListener(() => GameManager.Instance.TogglePause());
            restartButton.onClick.AddListener(GameManager.Restart);
            quitButton.onClick.AddListener(GameManager.QuitGame);
            menuButton.onClick.AddListener(SceneFlow.ToMenu);
            panel.SetActive(false);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool paused = gm != null && gm.State == GameState.Paused;
            if (panel.activeSelf != paused)
            {
                panel.SetActive(paused);
                if (paused) Sync();
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es != null) es.SetSelectedGameObject(null);
            }
            // Для геймпада нужен выбранный элемент — иначе стиком/крестовиной нечего листать.
            // Выбираем RESUME, как только в паузе тронули геймпад (даже если паузу открыли с клавиатуры).
            if (paused && GameInput.UsingGamepad)
            {
                GameInput.Refresh();
                var es = UnityEngine.EventSystems.EventSystem.current;
                var current = es != null ? es.currentSelectedGameObject : null;
                if (es != null && (current == null || !current.activeInHierarchy)) es.SetSelectedGameObject(resumeButton.gameObject);
            }
        }

        // Заполняет галочки из ассета и один раз подписывает их на изменения.
        void Sync()
        {
            var s = GameManager.Instance.Settings;
            cacheComponents.SetIsOnWithoutNotify(s.cacheComponents);
            simplePhysics.SetIsOnWithoutNotify(s.simplePhysics);
            staticWalls.SetIsOnWithoutNotify(s.staticWalls);
            leakMode.SetIsOnWithoutNotify(s.leakMode);
            allocFreeUI.SetIsOnWithoutNotify(s.allocFreeUI);
            usePooling.SetIsOnWithoutNotify(s.usePooling);
            aStar.SetIsOnWithoutNotify(s.pathfinder == PathfinderType.AStar);
            optimizedAStar.SetIsOnWithoutNotify(s.optimizedAStar);
            usePathCache.SetIsOnWithoutNotify(s.usePathCache);
            precomputedPatterns.SetIsOnWithoutNotify(s.precomputedPatterns);
            statsToggle.SetIsOnWithoutNotify(stats.Visible);
            if (bound) return;
            bound = true;

            cacheComponents.onValueChanged.AddListener(v => s.cacheComponents = v);
            simplePhysics.onValueChanged.AddListener(v => s.simplePhysics = v);
            staticWalls.onValueChanged.AddListener(v => s.staticWalls = v);
            leakMode.onValueChanged.AddListener(v => s.leakMode = v);
            allocFreeUI.onValueChanged.AddListener(v => s.allocFreeUI = v);
            usePooling.onValueChanged.AddListener(v => s.usePooling = v);
            aStar.onValueChanged.AddListener(v => s.pathfinder = v ? PathfinderType.AStar : PathfinderType.Dijkstra);
            optimizedAStar.onValueChanged.AddListener(v => s.optimizedAStar = v);
            usePathCache.onValueChanged.AddListener(v => s.usePathCache = v);
            precomputedPatterns.onValueChanged.AddListener(v => s.precomputedPatterns = v);
            statsToggle.onValueChanged.AddListener(v => stats.Visible = v);
        }
    }
}
