using UnityEngine;
using UnityEngine.SceneManagement;

namespace DungeonShooter
{
    // Имена сцен и переходы между ними.
    public static class SceneFlow
    {
        public const string Menu = "MainMenu";
        public const string Game = "Game";
        public const string Graphics = "GraphicsTest";
        public const string Paths = "PathBench";
        public const string Pooling = "PoolBench";
        public const string Streaming = "AssetStreamTest";
        public static bool OpenBenchmarksOnReturn { get; private set; }

        // Повышенный бюджет интеграции ассетов нужен только при переходе из меню.
        public static AsyncOperation LoadGameAsync()
        {
            var old = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.High;
            try
            {
                Sfx.Preload();
                var load = SceneManager.LoadSceneAsync(Game);
                load.completed += _ => Application.backgroundLoadingPriority = old;
                return load;
            }
            catch
            {
                Application.backgroundLoadingPriority = old;
                throw;
            }
        }

        public static void ToMenu() => LoadMenu(false);

        public static void ToBenchmarks() => LoadMenu(true);

        static void LoadMenu(bool benchmarks)
        {
            OpenBenchmarksOnReturn = benchmarks;
            Time.timeScale = 1f;
            SceneManager.LoadScene(Menu);
        }

        // Стенды: Esc / B / Start — назад в меню.
        public static void HandleBack()
        {
            GameInput.Refresh();
            if (GameInput.PausePressed || GameInput.BackPressed) ToBenchmarks();
        }
    }
}
