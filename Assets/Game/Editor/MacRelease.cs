using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DungeonShooter.EditorTools
{
    public static class MacRelease
    {
        const string SettingsPath = "Assets/Game/Settings/OptimizationSettings.asset";

        public static void EnableOptimizations() => SaveSettings(true);
        public static void DisableOptimizations() => SaveSettings(false);

        static void SaveSettings(bool enabled)
        {
            var s = AssetDatabase.LoadAssetAtPath<OptimizationSettings>(SettingsPath);
            s.cacheComponents = s.allocFreeUI = s.simplePhysics = s.usePooling = s.optimizedAStar =
                s.usePathCache = s.precomputedPatterns = s.staticWalls = enabled;
            s.pathfinder = enabled ? PathfinderType.AStar : PathfinderType.Dijkstra;
            s.chunkFloor = enabled;
            s.leakMode = false;
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssetIfDirty(s);
        }

        public static void BuildMac() => Build(BuildOptions.None);
        public static void BuildMacSnapshot() => Build(BuildOptions.Development);

        static void Build(BuildOptions options)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-output");
            if (i < 0 || i + 1 >= args.Length || !args[i + 1].EndsWith(".app", StringComparison.Ordinal))
                throw new ArgumentException("Укажите -output <путь.app>");
            var output = Path.GetFullPath(args[i + 1]);
            if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Путь сборки уже существует: " + output);
            var settings = AssetDatabase.LoadAssetAtPath<OptimizationSettings>(SettingsPath);
            if (settings == null || settings.leakMode) throw new InvalidOperationException("Нужен OptimizationSettings.asset с leakMode=false");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0 || Path.GetFileNameWithoutExtension(scenes[0]) != SceneFlow.Menu ||
                !scenes.Any(s => Path.GetFileNameWithoutExtension(s) == SceneFlow.Game))
                throw new InvalidOperationException("Build Settings: нужны MainMenu (первая) и Game");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(scenes, output, BuildTarget.StandaloneOSX, options | BuildOptions.StrictMode);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Сборка не завершена: " + report.summary.result);
            Debug.Log($"[MOIP] {settings.BenchmarkVersion}: {output}, {report.summary.totalSize} bytes; {options}");
        }
    }
}
