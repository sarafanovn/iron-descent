using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Минималистичный HUD (элементы создаёт UiBuilder): тонкая полоска HP с индикатором рывка, таймер,
    // полоска босса только при боссе, подсказки управления первые секунды (H — показать/скрыть).
    // Наивно: строки пересобираются каждый кадр (ЛР 1/5 — GC Alloc в профайлере).
    public class Hud : MonoBehaviour
    {
        [Header("Игрок")]
        public Image hpFill;
        public Text hpText;
        public GameObject shieldBadge;
        public Text shieldText;
        public Image dashFill;
        public Image dashRing;
        public GameObject boostBadge;

        [Header("Время")]
        public Text timerText;

        [Header("Босс")]
        public GameObject bossBar;
        public Image bossFill;

        [Header("Конец игры")]
        public GameObject endPanel;
        public Text endTitle;
        public Text endStats;
        public Button restartButton;

        [Header("Стартовый экран")]
        public CanvasGroup titleScreen;
        public Text titlePrompt;

        [Header("Подсказки")]
        public CanvasGroup controls;
        public Text[] controlKeys;
        public Text[] controlActions;
        [Tooltip("Сколько секунд подсказки видны в начале игры")]
        public float controlsAutoHide = 10f;

        bool controlsVisible = true;

        void Start()
        {
            if (restartButton != null)
                restartButton.onClick.AddListener(GameManager.Restart);
        }

        void Update()
        {
            GameInput.Refresh();
            var gm = GameManager.Instance;
            UpdateTitle(gm);
            if (gm == null || gm.Player == null) return;
            var player = gm.Player;
            var h = player.Health;
            float elapsed = gm.Spawner.Elapsed;
            if (gm.State == GameState.Paused) { controls.alpha = 0f; return; }

            // Подсказки: сами прячутся через controlsAutoHide секунд, H переключает.
            if (GameInput.HelpPressed) controlsVisible = !controlsVisible;
            else if (controlsVisible && elapsed > controlsAutoHide && elapsed - Time.deltaTime <= controlsAutoHide) controlsVisible = false;
            controls.alpha = Mathf.MoveTowards(controls.alpha, controlsVisible ? 1f : 0f, Time.deltaTime * 2f);
            UpdateControlLabels();

            hpFill.fillAmount = h.Max > 0 ? (float)h.Current / h.Max : 0f;
            // allocFreeUI: строки обновляются только когда значение изменилось (и берутся из кэша); иначе — каждый кадр.
            bool allocFree = Opt.Settings.allocFreeUI;
            if (!allocFree || h.Current != lastHp || h.Max != lastMaxHp)
            {
                lastHp = h.Current;
                lastMaxHp = h.Max;
                hpText.text = allocFree ? CachedHp(h.Current, h.Max) : h.Current + "/" + h.Max;
            }
            shieldBadge.SetActive(h.Shield > 0);
            if (!allocFree || h.Shield != lastShield)
            {
                lastShield = h.Shield;
                shieldText.text = "+" + h.Shield;
            }

            float dashReady = 1f - player.DashCooldownFraction;
            dashFill.fillAmount = dashReady;
            dashRing.color = dashReady >= 1f ? new Color(1f, 1f, 1f, 0.9f) : new Color(1f, 1f, 1f, 0.35f);
            boostBadge.SetActive(player.FireRateMultiplier > 1f);

            int second = Mathf.FloorToInt(elapsed);
            if (!allocFree || second != lastSecond)
            {
                lastSecond = second;
                timerText.text = FormatTime(elapsed);
            }

            var boss = gm.Spawner.CurrentBoss;
            bool bossAlive = boss != null && !boss.Health.IsDead;
            bossBar.SetActive(bossAlive);
            if (bossAlive) bossFill.fillAmount = (float)boss.Health.Current / boss.Health.Max;

            bool over = gm.State == GameState.Lost;
            endPanel.SetActive(over);
            if (over)
            {
                endTitle.text = "Игра окончена";
                endStats.text = "Время: " + FormatTime(elapsed) + "     Убито врагов: " + gm.Kills;
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es != null && GameInput.UsingGamepad && es.currentSelectedGameObject == null)
                    es.SetSelectedGameObject(restartButton.gameObject);
            }
        }

        // Чёрный экран «PRESS ANY BUTTON»: мигающая надпись, после старта — плавное исчезновение (в реальном времени, игра на паузе).
        void UpdateTitle(GameManager gm)
        {
            if (titleScreen == null) return;
            bool onTitle = gm != null && gm.State == GameState.Title;
            if (onTitle)
            {
                titleScreen.gameObject.SetActive(true);
                titleScreen.alpha = 1f;
                var c = titlePrompt.color;
                c.a = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
                titlePrompt.color = c;
                titlePrompt.text = "Нажмите любую кнопку";
            }
            else if (titleScreen.gameObject.activeSelf)
            {
                titleScreen.alpha = Mathf.MoveTowards(titleScreen.alpha, 0f, Time.unscaledDeltaTime / 0.6f);
                if (titleScreen.alpha <= 0f) titleScreen.gameObject.SetActive(false);
            }
        }

        static readonly string[,] KeyboardControls =
        {
            { "WASD", "движение" }, { "мышь", "прицел" }, { "ЛКМ", "стрельба" }, { "Shift", "рывок" }, { "Esc", "пауза и настройки" }, { "F1 / H", "статистика / подсказки" },
        };
        static readonly string[,] GamepadControls =
        {
            { "левый стик", "движение" }, { "правый стик", "прицел и огонь" }, { "RT / R1", "стрельба" }, { "A / LB", "рывок" }, { "Start", "пауза и настройки" }, { "Select / Y", "статистика / подсказки" },
        };
        bool labelsForGamepad;
        bool labelsSet;

        // Подсказки под активное устройство.
        void UpdateControlLabels()
        {
            if (controlKeys == null || (labelsSet && labelsForGamepad == GameInput.UsingGamepad)) return;
            labelsSet = true;
            labelsForGamepad = GameInput.UsingGamepad;
            var table = labelsForGamepad ? GamepadControls : KeyboardControls;
            for (int i = 0; i < controlKeys.Length && i < table.GetLength(0); i++)
            {
                controlKeys[i].text = table[i, 0];
                controlActions[i].text = table[i, 1];
            }
        }

        int lastHp = -1, lastMaxHp = -1, lastShield = -1, lastSecond = -1;
        static readonly System.Collections.Generic.Dictionary<int, string> HpStrings = new System.Collections.Generic.Dictionary<int, string>();

        static string CachedHp(int hp, int max)
        {
            int key = hp * 1000 + max;
            if (!HpStrings.TryGetValue(key, out var s)) HpStrings[key] = s = hp + "/" + max;
            return s;
        }

        static string FormatTime(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
    }
}
