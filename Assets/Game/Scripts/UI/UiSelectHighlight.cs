using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DungeonShooter
{
    // Заметная подсветка выбранного элемента меню (для геймпада и наведения мышью): цвет фона + лёгкое увеличение.
    public class UiSelectHighlight : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Graphic target;
        public Color normalColor = new Color(1f, 1f, 1f, 0f);
        public Color selectedColor = new Color(0.3f, 0.8f, 1f, 0.35f);
        [Range(1f, 1.3f)] public float selectedScale = 1f;

        bool selected, hovered;

        void OnEnable() => Apply();

        public void OnSelect(BaseEventData e) { selected = true; Apply(); }
        public void OnDeselect(BaseEventData e) { selected = false; Apply(); }
        public void OnPointerEnter(PointerEventData e) { hovered = true; Apply(); }
        public void OnPointerExit(PointerEventData e) { hovered = false; Apply(); }

        void Apply()
        {
            bool on = selected || hovered;
            if (target != null) target.color = on ? selectedColor : normalColor;
            transform.localScale = Vector3.one * (on ? selectedScale : 1f);
        }
    }
}
