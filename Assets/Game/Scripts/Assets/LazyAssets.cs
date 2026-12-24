using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace DungeonShooter
{
    // Ленивая загрузка ассетов из Resources по требованию (ЛР 2) с кэшем.
    // ЛР 5, утечка №3: в leakMode ReleaseAll «забывает» очистить статический кэш — ссылки остаются,
    // и Resources.UnloadUnusedAssets не может освободить память выгруженных ассетов.
    public static class LazyAssets
    {
        static readonly Dictionary<string, UnityEngine.Object> Cache = new Dictionary<string, UnityEngine.Object>();
        static readonly Dictionary<string, List<Action<UnityEngine.Object>>> Pending = new Dictionary<string, List<Action<UnityEngine.Object>>>();

        public static int LoadedCount => Cache.Count;
        public static int LoadsStarted { get; private set; }
        public static double LastLoadMs { get; private set; }

        public static bool TryGet<T>(string path, out T asset) where T : UnityEngine.Object
        {
            if (Cache.TryGetValue(path, out var o) && o != null) { asset = (T)o; return true; }
            asset = null;
            return false;
        }

        // Асинхронная загрузка; callback вызывается сразу, если ассет уже в кэше.
        public static void LoadAsync<T>(string path, Action<T> onLoaded) where T : UnityEngine.Object
        {
            if (TryGet<T>(path, out var cached)) { onLoaded?.Invoke(cached); return; }
            if (Pending.TryGetValue(path, out var waiters)) { if (onLoaded != null) waiters.Add(o => onLoaded((T)o)); return; }

            waiters = new List<Action<UnityEngine.Object>>();
            if (onLoaded != null) waiters.Add(o => onLoaded((T)o));
            Pending[path] = waiters;
            LoadsStarted++;
            var watch = Stopwatch.StartNew();
            var request = Resources.LoadAsync<T>(path);
            request.completed += _ =>
            {
                watch.Stop();
                LastLoadMs = watch.Elapsed.TotalMilliseconds;
                var asset = request.asset;
                if (asset != null) Cache[path] = asset;
                else UnityEngine.Debug.LogWarning($"[LazyAssets] not found: Resources/{path}");
                Pending.Remove(path);
                foreach (var w in waiters) w(asset);
            };
        }

        public static void Release(string path) => Cache.Remove(path);

        // Отпустить все ссылки и выгрузить неиспользуемое.
        public static AsyncOperation ReleaseAll()
        {
            if (!Opt.Settings.leakMode) Cache.Clear();   // утечка №3: в leakMode кэш не очищается
            return Resources.UnloadUnusedAssets();
        }

        public static void ClearForScene() => Cache.Clear();
    }
}
