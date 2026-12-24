using UnityEngine;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Индикатор строится из плоских сегментов, поэтому не зависит от текстуры или шрифта.
    public sealed class BenchRunIndicator : MonoBehaviour
    {
        int lastStep = -1;

        public static void SetBusy(Button button, bool busy)
        {
            button.interactable = !busy;
            var indicator = button.GetComponentInChildren<BenchRunIndicator>(true);
            if (indicator == null && busy)
            {
                var root = new GameObject("Индикатор замера", typeof(RectTransform), typeof(BenchRunIndicator));
                var rect = (RectTransform)root.transform;
                rect.SetParent(button.transform, false);
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
                rect.anchoredPosition = new Vector2(-32f, 3f);
                rect.sizeDelta = new Vector2(28f, 28f);
                indicator = root.GetComponent<BenchRunIndicator>();
                Color ink = button.GetComponentInChildren<Text>().color;
                for (int i = 0; i < 8; i++)
                {
                    var segment = new GameObject("Сегмент", typeof(RectTransform), typeof(Image));
                    var segmentRect = (RectTransform)segment.transform;
                    segmentRect.SetParent(rect, false);
                    float angle = i * 45f;
                    segmentRect.localRotation = Quaternion.Euler(0f, 0f, angle);
                    segmentRect.anchoredPosition = segmentRect.localRotation * new Vector3(0f, 10f);
                    segmentRect.sizeDelta = new Vector2(3f, 7f);
                    var image = segment.GetComponent<Image>();
                    ink.a = 1f - i * 0.105f;
                    image.color = ink;
                    image.raycastTarget = false;
                }
            }
            if (indicator != null) indicator.gameObject.SetActive(busy);
        }

        void Update()
        {
            int step = (int)(Time.unscaledTime * 12f) % 8;
            if (step == lastStep) return;
            transform.localRotation = Quaternion.Euler(0f, 0f, -step * 45f);
            lastStep = step;
        }
    }
}
