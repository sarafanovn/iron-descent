using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    public enum SfxId { PlayerShoot, EnemyShoot, Explosion, Hit, Dash, Pickup, Upgrade, Hurt }

    // Звуки: клипы грузятся лениво (Resources/Sfx/<id>) при первом использовании — пример lazy loading (ЛР 2).
    // Воспроизведение — через небольшой пул AudioSource; частые одинаковые звуки ограничены по частоте.
    public static class Sfx
    {
        const int Voices = 24;
        const float MinRepeat = 0.035f;   // не чаще, чем раз в 35 мс на один звук (иначе сотни выстрелов сливаются в шум)
        const float HearingRange = 32f;

        static readonly Dictionary<SfxId, AudioClip> Clips = new Dictionary<SfxId, AudioClip>();
        static readonly Dictionary<SfxId, float> LastPlay = new Dictionary<SfxId, float>();
        static AudioSource[] voices;
        static int next;

        public static float MasterVolume = 0.7f;

        public static void Play(SfxId id, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (!Application.isPlaying) return;
            if (LastPlay.TryGetValue(id, out var last) && Time.unscaledTime - last < MinRepeat) return;

            if (!Clips.TryGetValue(id, out var clip))
            {
                // Первый запрос: запускаем асинхронную загрузку, этот раз звук пропускаем.
                LazyAssets.LoadAsync<AudioClip>("Sfx/" + id, c => { if (c != null) Clips[id] = c; });
                return;
            }
            if (clip == null) return;

            float attenuation = 1f;
            var gm = GameManager.Instance;
            if (gm != null && gm.Player != null)
                attenuation = Mathf.Clamp01(1f - Vector3.Distance(position, gm.Player.transform.position) / HearingRange);
            if (attenuation <= 0.01f) return;

            EnsureVoices();
            var src = voices[next];
            next = (next + 1) % voices.Length;
            src.pitch = pitch * Random.Range(0.94f, 1.06f);
            src.PlayOneShot(clip, volume * attenuation * MasterVolume);
            LastPlay[id] = Time.unscaledTime;
        }

        public static void Play(SfxId id, float volume = 1f, float pitch = 1f)
        {
            var gm = GameManager.Instance;
            Play(id, gm != null && gm.Player != null ? gm.Player.transform.position : Vector3.zero, volume, pitch);
        }

        // Все клипы разом (например, на экране загрузки) — чтобы первый выстрел не был беззвучным.
        public static void Preload()
        {
            foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
                if (!Clips.ContainsKey(id))
                    LazyAssets.LoadAsync<AudioClip>("Sfx/" + id, c => { if (c != null) Clips[id] = c; });
        }

        public static void ClearForScene()
        {
            Clips.Clear();
            LastPlay.Clear();
            voices = null;
        }

        static void EnsureVoices()
        {
            if (voices != null && voices[0] != null) return;
            var go = new GameObject("[Sfx]");
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                voices[i] = s;
            }
        }
    }
}
