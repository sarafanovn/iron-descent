using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Результаты стендов: таблица на экране + Markdown-файл (в редакторе — docs/Results рядом с проектом,
    // в сборке — persistentDataPath/Results).
    public static class BenchReport
    {
        public static string CliFolder
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                int i = System.Array.IndexOf(args, "-benchOutput");
                return i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]) : null;
            }
        }

        public static string Folder
        {
            get
            {
                var dir = Application.isEditor
                    ? CliFolder ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "Results"))
                    : Path.Combine(Application.persistentDataPath, "Results");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        // Короткий путь для строки статуса.
        public static string Short(string fullPath) =>
            Application.isEditor ? Path.GetRelativePath(Path.Combine(Application.dataPath, ".."), fullPath) : fullPath;

        public static string Save(string fileName, string title, string intro, IList<string[]> rows, string folder = null)
        {
            var sb = new StringBuilder();
            sb.Append("# ").Append(title).Append("\n\n");
            sb.Append("_").Append(System.DateTime.Now.ToString("yyyy-MM-dd HH:mm")).Append(", Unity ").Append(Application.unityVersion)
              .Append(", ").Append(SystemInfo.processorType).Append(", ").Append(SystemInfo.graphicsDeviceName).Append("_\n\n");
            if (!string.IsNullOrEmpty(intro)) sb.Append(intro).Append("\n\n");
            // Строка из одной пустой ячейки — разделитель: следующая строка начинает новую таблицу.
            bool header = true;
            foreach (var row in rows)
            {
                if (row.Length <= 1 && string.IsNullOrEmpty(row.Length == 0 ? null : row[0])) { sb.Append('\n'); header = true; continue; }
                int n = row.Length;
                while (n > 1 && string.IsNullOrEmpty(row[n - 1])) n--;
                sb.Append("| ").Append(string.Join(" | ", row, 0, n)).Append(" |\n");
                if (header)
                {
                    sb.Append('|');
                    for (int c = 0; c < n; c++) sb.Append(" --- |");
                    sb.Append('\n');
                    header = false;
                }
            }
            var path = Path.Combine(folder ?? Folder, fileName);
            File.WriteAllText(path, sb.ToString());
            Debug.Log($"[Bench] saved {path}");
            return path;
        }
    }

}
