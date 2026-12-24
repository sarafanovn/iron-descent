using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.InputSystem.LowLevel;

namespace DungeonShooter.EditorTools
{
    // Запускает сцену Game в Play Mode на ~30 с с виртуальными клавиатурой и мышью (игрок ходит, стреляет, делает рывки),
    // снимает скриншоты игровой камеры вместе с UI, считает ошибки в логе и выходит.
    // CLI (без -quit!): Unity -batchmode -projectPath … -executeMethod DungeonShooter.EditorTools.PlaySmokeTest.RunCli
    // Состояние хранится в SessionState, потому что при входе в Play Mode перезагружается домен.
    [InitializeOnLoad]
    public static class PlaySmokeTest
    {
        const string ActiveKey = "DS_Smoke_Active";
        const string StartKey = "DS_Smoke_Start";
        const string ShotKey = "DS_Smoke_Shot";
        const string ErrorsKey = "DS_Smoke_Errors";
        const string OutDir = "Docs/Preview";
        static readonly float[] ShotTimes = { 2f, 5.15f, 9f, 16f, 26f };   // 5.15 — сразу после рывка (пыль)
        const float Duration = 30f;

        static Keyboard keyboard;
        static Mouse mouse;

        static PlaySmokeTest()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
        }

        public static void RunCli()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetFloat(StartKey, -1f);
            SessionState.SetInt(ShotKey, 0);
            SessionState.SetInt(ShotKey + "Pause", 0);
            SessionState.SetInt(ErrorsKey, 0);
            // -optimized: все флаги оптимизаций включены (в памяти; ассет на диск не сохраняется).
            bool optimized = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-optimized") >= 0;
            var s = AssetDatabase.LoadAssetAtPath<OptimizationSettings>("Assets/Game/Settings/OptimizationSettings.asset");
            s.cacheComponents = s.allocFreeUI = s.simplePhysics = s.usePooling = s.optimizedAStar = s.usePathCache = s.precomputedPatterns = s.staticWalls = optimized;
            s.pathfinder = optimized ? PathfinderType.AStar : PathfinderType.Dijkstra;
            s.leakMode = !optimized;
            Debug.Log("[Smoke] mode: " + (optimized ? "OPTIMIZED" : "NAIVE"));
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Game.unity");
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            SessionState.SetInt(ErrorsKey, SessionState.GetInt(ErrorsKey, 0) + 1);
            System.Console.WriteLine($"[Smoke] {type}: {message}\n{stackTrace}");
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            float now = (float)EditorApplication.timeSinceStartup;
            float start = SessionState.GetFloat(StartKey, -1f);
            if (start < 0f) { SessionState.SetFloat(StartKey, now); return; }
            float t = now - start;

            DriveInput(t);

            // Снимок меню паузы: на 7-й секунде ставим паузу, через полсекунды снимаем кадр и продолжаем.
            var gmPause = GameManager.Instance;
            int pauseStage = SessionState.GetInt(ShotKey + "Pause", 0);
            if (gmPause != null && pauseStage == 0 && t >= 7f && gmPause.State == GameState.Playing) { gmPause.TogglePause(); SessionState.SetInt(ShotKey + "Pause", 1); }
            else if (gmPause != null && pauseStage == 1 && t >= 7.5f)
            {
                Capture($"{OutDir}/play_pause.png");
                if (gmPause.State == GameState.Paused) gmPause.TogglePause();
                SessionState.SetInt(ShotKey + "Pause", 2);
            }

            int shot = SessionState.GetInt(ShotKey, 0);
            if (shot < ShotTimes.Length && t >= ShotTimes[shot])
            {
                Capture($"{OutDir}/play_{shot}_{ShotTimes[shot]:0.#}s.png");
                Report(t);
                SessionState.SetInt(ShotKey, shot + 1);
            }

            if (t >= Duration)
            {
                Report(t);
                int errors = SessionState.GetInt(ErrorsKey, 0);
                Debug.Log($"[Smoke] finished, errors: {errors}");
                SessionState.SetBool(ActiveKey, false);
                EditorApplication.update -= Tick;
                EditorApplication.Exit(errors > 0 ? 1 : 0);
            }
        }

        // Сценарий: ходим кругами, всё время стреляем, курсор вращается вокруг игрока, рывок раз в ~2.5 с.
        internal static void DriveInput(float t)
        {
            // В batchmode нет окна Game в фокусе — без этих настроек ввод уходит редактору, а не игре.
            var settings = InputSystem.settings;
            if (settings.editorInputBehaviorInPlayMode != InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView)
            {
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            }
            if (keyboard == null || !keyboard.added) { keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent(); }
            if (mouse == null || !mouse.added) { mouse = InputSystem.AddDevice<Mouse>(); mouse.MakeCurrent(); }

            int phase = (int)(t / 1.5f) % 4;
            var keys = new System.Collections.Generic.List<Key> { phase switch { 0 => Key.D, 1 => Key.W, 2 => Key.A, _ => Key.S } };
            float dashPhase = t % 2.5f;
            if (dashPhase < 0.1f) keys.Add(Key.LeftShift);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));

            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            float a = t * 1.3f;
            var pos = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Min(Screen.width, Screen.height) * 0.3f;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pos, buttons = 1 });
        }

        static void Report(float t)
        {
            var gm = GameManager.Instance;
            if (gm == null) { Debug.Log($"[Smoke] t={t:0}s GameManager missing"); return; }
            var p = gm.Player;
            Debug.Log($"[Smoke] t={t:0.0}s state={gm.State} alive={gm.Spawner.AliveCount}/{gm.Spawner.MaxAlive} " +
                      $"interval={gm.Spawner.SpawnInterval:0.00} bullets={ProjectileSpawner.ActiveCount} kills={gm.Kills} " +
                      $"playerHp={(p != null ? p.Health.Current : -1)} pos={(p != null ? LevelGrid.WorldToCell(p.transform.position).ToString() : "-")} " +
                      $"dashCd={(p != null ? p.DashCooldownLeft : 0):0.0} pool={Pools.Created}/{Pools.Reused} subs={GameEvents.EnemyKilledSubscribers} " +
                      $"path={Pathfinder.AverageMs:0.000}ms fps≈{1f / Time.smoothDeltaTime:0} screen={Screen.width}x{Screen.height}");
        }

        // Рендер камеры в текстуру; Canvas на время съёмки переводится в Screen Space - Camera, чтобы UI попал в кадр.
        internal static void Capture(string path)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            const int w = 1920, h = 1080;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            // CanvasScaler подстраивает масштаб под экран batchmode (640×480) — на время съёмки масштаб 1:1 к 1920×1080,
            // иначе текст растеризуется мелко и в кадре получается мыльным.
            var prev = cam.targetTexture;
            var active = RenderTexture.active;
            var states = new List<(Canvas canvas, RenderMode mode, Camera camera, float distance, float scale, CanvasScaler scaler)>();
            var rt = new RenderTexture(w, h, 24);
            Texture2D tex = null;
            try
            {
                foreach (var c in canvases)
                {
                    var scaler = c.GetComponent<CanvasScaler>();
                    if (scaler == null || !scaler.enabled || !c.isRootCanvas) scaler = null;
                    states.Add((c, c.renderMode, c.worldCamera, c.planeDistance, c.scaleFactor, scaler));
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f;
                    if (scaler != null) { scaler.enabled = false; c.scaleFactor = 1f; }
                }
                cam.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = active;
                if (cam != null) cam.targetTexture = prev;
                Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);
                foreach (var s in states)
                {
                    if (s.canvas == null) continue;
                    s.canvas.worldCamera = s.camera;
                    s.canvas.planeDistance = s.distance;
                    s.canvas.renderMode = s.mode;
                    if (s.scaler != null) { s.canvas.scaleFactor = s.scale; s.scaler.enabled = true; }
                }
            }
        }
    }
}
