using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Стрелки у края экрана, указывающие на цели за кадром: турели (красные) и пульты улучшений (голубые/зелёные).
    public class OffscreenIndicators : MonoBehaviour
    {
        public Image arrowTemplate;
        [Tooltip("Отступ стрелок от края экрана, px (в единицах Canvas)")]
        public float edgeMargin = 46f;

        public static readonly Color TurretColor = new Color(1f, 0.3f, 0.25f, 0.85f);
        public static readonly Color ConsoleLocked = new Color(0.4f, 0.8f, 1f, 0.85f);
        public static readonly Color ConsoleReady = new Color(0.3f, 1f, 0.5f, 0.95f);

        readonly List<Image> pool = new List<Image>();
        RectTransform canvasRect;

        void Awake()
        {
            canvasRect = (RectTransform)GetComponentInParent<Canvas>().transform;
            arrowTemplate.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            var cam = Camera.main;
            int used = 0;
            if (gm != null && cam != null && gm.State != GameState.Lost)
            {
                foreach (var target in gm.Spawner.IndicatorTargets())
                    if (Place(cam, target.position, target.color, used)) used++;
            }
            for (int i = used; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        }

        bool Place(Camera cam, Vector3 world, Color color, int index)
        {
            var v = cam.WorldToViewportPoint(world + Vector3.up);
            bool behind = v.z < 0f;
            if (!behind && v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 0.98f) return false;   // в кадре — стрелка не нужна

            var dir = new Vector2(v.x - 0.5f, v.y - 0.5f);
            if (behind) dir = -dir;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;

            // Направление в координатах Canvas (учитываем соотношение сторон), затем точка на прямоугольнике края.
            var size = canvasRect.rect.size;
            dir = new Vector2(dir.x * size.x, dir.y * size.y);
            var half = size * 0.5f - new Vector2(edgeMargin, edgeMargin);
            float scale = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(dir.x), 1e-4f), half.y / Mathf.Max(Mathf.Abs(dir.y), 1e-4f));
            var pos = dir * scale;

            var arrow = Get(index);
            arrow.gameObject.SetActive(true);
            arrow.rectTransform.anchoredPosition = pos;
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            arrow.color = color;
            return true;
        }

        Image Get(int index)
        {
            while (pool.Count <= index)
                pool.Add(Instantiate(arrowTemplate, arrowTemplate.transform.parent));
            return pool[index];
        }
    }
}
