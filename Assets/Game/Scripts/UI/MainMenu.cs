using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Главное меню: «нажмите любую кнопку» → список (игра и стенды лабораторных) → экран загрузки.
    // ЛР 2: сцена грузится асинхронно (LoadSceneAsync) с прогресс-баром; параллельно лениво подгружаются звуки.
    public class MainMenu : MonoBehaviour
    {
        [Header("Экраны")]
        public CanvasGroup title;
        public Text titlePrompt;
        public CanvasGroup menu;
        public CanvasGroup benchmarks;
        public GameObject loading;
        public Image loadingFill;
        public Text loadingText;

        [Header("Кнопки")]
        public Button play;
        public Button openBenchmarks;
        public Button closeBenchmarks;
        public Button graphics;
        public Button paths;
        public Button pooling;
        public Button streaming;
        public Button quit;

        [Tooltip("Минимальное время показа экрана загрузки, с (чтобы прогресс-бар был виден даже на быстрой машине)")]
        public float minLoadingTime = 0.8f;

        bool onTitle = true;
        bool busy;

        void Start()
        {
            Time.timeScale = 1f;
            play.onClick.AddListener(() => Load(SceneFlow.Game, "игры"));
            graphics.onClick.AddListener(() => Load(SceneFlow.Graphics, "стенда графики"));
            paths.onClick.AddListener(() => Load(SceneFlow.Paths, "стенда поиска пути"));
            pooling.onClick.AddListener(() => Load(SceneFlow.Pooling, "стенда пула объектов"));
            streaming.onClick.AddListener(() => Load(SceneFlow.Streaming, "стенда загрузки ассетов"));
            quit.onClick.AddListener(GameManager.QuitGame);
            openBenchmarks.onClick.AddListener(() => ShowBenchmarks(true));
            closeBenchmarks.onClick.AddListener(() => ShowBenchmarks(false));

            // Повторный заход в меню (из игры/стенда) — сразу список, без «нажмите кнопку».
            bool returnToBenchmarks = SceneFlow.OpenBenchmarksOnReturn;
            onTitle = !GameManager.TitleShown && !returnToBenchmarks;
            title.gameObject.SetActive(onTitle);
            menu.gameObject.SetActive(!onTitle && !returnToBenchmarks);
            benchmarks.gameObject.SetActive(!onTitle && returnToBenchmarks);
            loading.SetActive(false);
            if (!onTitle) Select(returnToBenchmarks ? graphics : play);
            if (ReleaseBenchmark.TryStart()) busy = true;
        }

        void Update()
        {
            GameInput.Refresh();
            Cursor.visible = !GameInput.UsingGamepad;
            if (busy) return;

            if (onTitle)
            {
                var c = titlePrompt.color;
                c.a = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
                titlePrompt.color = c;
                titlePrompt.text = "Нажмите любую кнопку";
                if (GameInput.AnyPressed)
                {
                    onTitle = false;
                    GameManager.TitleShown = true;
                    title.gameObject.SetActive(false);
                    menu.gameObject.SetActive(true);
                    Select(play);
                }
                return;
            }

            if (benchmarks.gameObject.activeSelf && (GameInput.PausePressed || GameInput.BackPressed))
            {
                ShowBenchmarks(false);
                return;
            }

            var es = EventSystem.current;
            if (GameInput.UsingGamepad && es != null && es.currentSelectedGameObject == null)
                Select(benchmarks.gameObject.activeSelf ? graphics : play);
        }

        void ShowBenchmarks(bool show)
        {
            menu.gameObject.SetActive(!show);
            benchmarks.gameObject.SetActive(show);
            Select(show ? graphics : openBenchmarks);
        }

        void Select(Button b)
        {
            var es = EventSystem.current;
            if (es != null) es.SetSelectedGameObject(GameInput.UsingGamepad ? b.gameObject : null);
        }

        void Load(string scene, string label)
        {
            if (busy) return;
            busy = true;
            StartCoroutine(LoadRoutine(scene, label));
        }

        IEnumerator LoadRoutine(string scene, string label)
        {
            menu.gameObject.SetActive(false);
            benchmarks.gameObject.SetActive(false);
            SetProgress(0f);
            loadingText.text = $"Загрузка {label}   0%";
            loading.SetActive(true);
            yield return null;
            if (scene == SceneFlow.Game) Sfx.Preload();   // lazy loading звуков заранее, пока идёт загрузка сцены

            var op = SceneManager.LoadSceneAsync(scene);
            op.allowSceneActivation = false;
            float t = 0f;
            while (true)
            {
                t += Time.unscaledDeltaTime;
                float real = Mathf.Clamp01(op.progress / 0.9f);          // 0.9 — сцена загружена, ждёт активации
                SetProgress(real);
                loadingText.text = "Загрузка " + label + "   " + Mathf.FloorToInt(real * 100f) + "%";
                if (real >= 1f && t >= minLoadingTime) break;
                yield return null;
            }
            yield return null;
            op.allowSceneActivation = true;
        }

        void SetProgress(float progress) => loadingFill.rectTransform.anchorMax = new Vector2(progress, 1f);
    }
}
