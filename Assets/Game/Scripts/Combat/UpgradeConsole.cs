using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    public enum UpgradeType { DashCooldown, MoveSpeed, Damage, MaxHp, FireRate }

    // Пульт улучшения. Пока жива охраняющая турель — заблокирован (красный свет).
    // Турель уничтожена — горит зелёным; игрок подходит — получает случайное постоянное улучшение.
    public class UpgradeConsole : MonoBehaviour
    {
        public Light statusLight;
        [Tooltip("Радиус активации, м")]
        public float radius = 1.8f;

        public readonly List<Enemy> guards = new List<Enemy>();
        public bool Used { get; private set; }
        public bool Ready
        {
            get
            {
                if (Used) return false;
                foreach (var g in guards) if (g != null && !g.Health.IsDead) return false;
                return true;
            }
        }

        static readonly Color Locked = new Color(1f, 0.2f, 0.15f);
        static readonly Color Unlocked = new Color(0.2f, 1f, 0.45f);

        void Update()
        {
            if (Used) return;
            bool ready = Ready;
            if (statusLight != null)
            {
                statusLight.color = ready ? Unlocked : Locked;
                statusLight.intensity = (ready ? 4f : 2.5f) * (0.75f + 0.25f * Mathf.Sin(Time.time * (ready ? 6f : 2f)));
            }
            if (!ready) return;

            var gm = GameManager.Instance;
            if (gm == null || gm.Player == null || gm.State != GameState.Playing) return;
            var d = gm.Player.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude <= radius * radius) Activate(gm);
        }

        void Activate(GameManager gm)
        {
            Used = true;
            var type = (UpgradeType)Random.Range(0, 5);
            FloatingText.Show(gm.Player.ApplyUpgrade(type), FloatingText.Upgrade);
            Sfx.Play(SfxId.Upgrade);
            gm.CameraRig.AddTrauma(0.15f);
            if (statusLight != null) { statusLight.color = new Color(0.4f, 0.8f, 1f); statusLight.intensity = 1f; }
            gm.Spawner.OnConsoleUsed(this);
            Destroy(gameObject, 1.5f);
        }
    }
}
