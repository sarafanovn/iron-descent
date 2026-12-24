using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter.EditorTools
{
    // CLI-прогон стенда: открывает сцену, входит в Play Mode, нажимает RUN BENCHMARK / RUN COMPARE, ждёт «DONE»,
    // снимает скриншоты (с UI) и выходит с кодом 1, если в логе были ошибки.
    // Unity -batchmode -projectPath … -executeMethod DungeonShooter.EditorTools.BenchSmokeTest.RunCli -scene PathBench -timeout 120
    [InitializeOnLoad]
    public static class BenchSmokeTest
    {
        const string Key = "DS_Bench_";
        static string OutDir => BenchReport.CliFolder ?? "docs/Preview";

        static BenchSmokeTest()
        {
            if (!SessionState.GetBool(Key + "Active", false)) return;
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
        }

        public static void RunCli()
        {
            string scene = "PathBench";
            float timeout = 120f;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-scene") scene = args[i + 1];
                if (args[i] == "-timeout") float.TryParse(args[i + 1], out timeout);
            }
            SessionState.SetBool(Key + "Active", true);
            SessionState.SetString(Key + "Scene", scene);
            SessionState.SetFloat(Key + "Timeout", timeout);
            SessionState.SetFloat(Key + "Start", -1f);
            SessionState.SetInt(Key + "Stage", 0);
            SessionState.SetInt(Key + "Errors", 0);
            EditorSceneManager.OpenScene($"Assets/Game/Scenes/{scene}.unity");
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            SessionState.SetInt(Key + "Errors", SessionState.GetInt(Key + "Errors", 0) + 1);
            System.Console.WriteLine($"[BenchSmoke] {type}: {message}\n{stack}");
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try { Advance(); }
            catch (System.Exception ex)
            {
                EditorApplication.update -= Tick;
                SessionState.SetBool(Key + "Active", false);
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        static void Advance()
        {
            float now = (float)EditorApplication.timeSinceStartup;
            float start = SessionState.GetFloat(Key + "Start", -1f);
            if (start < 0f) { SessionState.SetFloat(Key + "Start", now); return; }
            float t = now - start;
            string scene = SessionState.GetString(Key + "Scene", "");
            int stage = SessionState.GetInt(Key + "Stage", 0);

            if (stage == 0 && t > 2f)
            {
                Capture($"{OutDir}/bench_{scene}_start.png");
                var run = FindRunButton();
                if (run != null) run.onClick.Invoke();
                Debug.Log($"[BenchSmoke] {scene}: pressed {(run != null ? run.name : "nothing")}");
                SessionState.SetInt(Key + "Stage", 1);
                return;
            }

            if (stage == 1)
            {
                var status = FindStatus();
                bool done = status != null && status.text.StartsWith("Готово");
                if (done || t > SessionState.GetFloat(Key + "Timeout", 120f))
                {
                    Capture($"{OutDir}/bench_{scene}_end.png");
                    Debug.Log($"[BenchSmoke] {scene}: {(done ? "finished" : "TIMEOUT")} status='{status?.text}' errors={SessionState.GetInt(Key + "Errors", 0)}");
                    SessionState.SetBool(Key + "Active", false);
                    EditorApplication.update -= Tick;
                    EditorApplication.Exit(SessionState.GetInt(Key + "Errors", 0) > 0 || !done ? 1 : 0);
                }
            }
        }

        static Button FindRunButton()
        {
            var a = Object.FindAnyObjectByType<AssetStreamBench>();
            if (a != null) return a.compareButton;
            var p = Object.FindAnyObjectByType<PathBench>();
            if (p != null) return p.runButton;
            var pool = Object.FindAnyObjectByType<PoolBench>();
            if (pool != null) return pool.runButton;
            var g = Object.FindAnyObjectByType<GraphicsBench>();
            if (g != null) return g.runButton;
            return null;
        }

        static Text FindStatus()
        {
            var a = Object.FindAnyObjectByType<AssetStreamBench>();
            if (a != null) return a.status;
            var p = Object.FindAnyObjectByType<PathBench>();
            if (p != null) return p.status;
            var pool = Object.FindAnyObjectByType<PoolBench>();
            if (pool != null) return pool.status;
            var g = Object.FindAnyObjectByType<GraphicsBench>();
            return g != null ? g.status : null;
        }

        static void Capture(string path) => PlaySmokeTest.Capture(path);
    }
}
