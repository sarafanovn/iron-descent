using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Надписи над головой игрока («DAMAGE +1», «SHIELD»…): всплывают, чуть поднимаются и гаснут.
    // Несколько надписей подряд выстраиваются столбиком. Шаблон текста создаёт UiBuilder.
    public class FloatingText : MonoBehaviour
    {
        public static readonly Color Upgrade = new Color(0.45f, 0.95f, 1f);
        public static readonly Color Heal = new Color(0.45f, 1f, 0.5f);
        public static readonly Color Shield = new Color(0.55f, 0.75f, 1f);
        public static readonly Color Buff = new Color(1f, 0.85f, 0.3f);

        public Text template;
        [Tooltip("Сколько секунд видна надпись")]
        public float duration = 2.2f;
        [Tooltip("Высота над игроком, м")]
        public float headHeight = 2.4f;
        [Tooltip("Насколько надпись поднимается за время жизни, px")]
        public float rise = 40f;
        [Tooltip("Расстояние между надписями в столбике, px")]
        public float spacing = 34f;

        static FloatingText instance;

        class Entry { public Text text; public float age; public Color color; }
        readonly List<Entry> entries = new List<Entry>();
        RectTransform canvasRect;

        void Awake()
        {
            instance = this;
            canvasRect = (RectTransform)GetComponentInParent<Canvas>().transform;
            template.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public static void Show(string message, Color color)
        {
            if (instance == null) return;
            var t = Instantiate(instance.template, instance.template.transform.parent);
            t.gameObject.SetActive(true);
            t.text = message;
            t.color = color;
            instance.entries.Add(new Entry { text = t, color = color });
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            var cam = Camera.main;
            if (gm == null || gm.Player == null || cam == null) return;

            var screen = cam.WorldToScreenPoint(gm.Player.transform.position + Vector3.up * headHeight);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var anchor);

            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                e.age += Time.unscaledDeltaTime;
                if (e.age >= duration)
                {
                    Destroy(e.text.gameObject);
                    entries.RemoveAt(i);
                    continue;
                }
                float k = e.age / duration;
                int slot = entries.Count - 1 - i;   // новые — ниже, старые выталкиваются вверх
                var rt = e.text.rectTransform;
                rt.anchoredPosition = anchor + new Vector2(0f, slot * spacing + rise * k);
                float pop = e.age < 0.12f ? Mathf.Lerp(1.4f, 1f, e.age / 0.12f) : 1f;
                rt.localScale = Vector3.one * pop;
                var c = e.color;
                c.a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                e.text.color = c;
            }
        }
    }
}
