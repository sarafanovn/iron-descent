using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DungeonShooter.EditorTools
{
    // Минималистичный HUD из спрайтов kenney UI pack (шрифт Kenney Future — только латиница, поэтому надписи на английском).
    public static partial class UiBuilder
    {
        const string Png = "Assets/Imported/kenney_ui-pack/PNG";
        const string Fonts = "Assets/Imported/kenney_ui-pack/Font";

        static readonly Color Dark = new Color(0.22f, 0.24f, 0.29f);
        static readonly Color Muted = new Color(0.45f, 0.48f, 0.55f);

        static Font font, fontNarrow;
        static Sprite greyPanel, bluePanel, keyCap, barBg, barRed, roundGrey, roundBlueFlat, roundBlue, greenButton, yellowBadge, star, checkBox, checkMark, arrow, redButton, greyButton;

        public static void Build()
        {
            LoadAssets();

            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = canvasGo.transform;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            // Без своего ассета действий модуль при старте сам назначает стандартные (навигация стиком/крестовиной, A, B).
            es.AddComponent<InputSystemUIInputModule>();

            var hud = canvasGo.AddComponent<Hud>();
            var soft = new Color(1f, 1f, 1f, 0.75f);

            // --- Игрок (сверху слева, без подложки): полоска HP, число, щит, кольцо рывка ---
            var player = Rect(root, "Player", TL, TL, new Vector2(28, -24), new Vector2(360, 40));
            var ringBack = Img(player, "DashRing", roundGrey, new Color(1f, 1f, 1f, 0.35f), TL, TL, Vector2.zero, new Vector2(36, 36), sliced: false);
            hud.dashRing = ringBack;
            var ringFill = Img(ringBack, "Fill", roundBlueFlat, Color.white, Center, Center, new Vector2(0, 1), new Vector2(26, 26), sliced: false);
            ringFill.type = Image.Type.Filled;
            ringFill.fillMethod = Image.FillMethod.Radial360;
            ringFill.fillOrigin = (int)Image.Origin360.Top;
            ringFill.fillClockwise = false;
            hud.dashFill = ringFill;
            var barBack = Img(player, "HpBack", barBg, new Color(1f, 1f, 1f, 0.45f), TL, TL, new Vector2(46, -11), new Vector2(210, 14));
            hud.hpFill = Filled(barBack, "Fill", barRed, Image.FillMethod.Horizontal);
            hud.hpText = Txt(player, "HpText", "5/5", font, 16, soft, TextAnchor.MiddleLeft, TL, TL, new Vector2(264, -8), new Vector2(60, 20));
            Shadow(hud.hpText.gameObject);
            var shield = Img(player, "Shield", roundBlue, Color.white, TL, TL, new Vector2(312, -6), new Vector2(24, 24), sliced: false);
            hud.shieldBadge = shield.gameObject;
            hud.shieldText = Txt(shield, "Value", "+1", font, 12, Color.white, TextAnchor.MiddleCenter, Stretch, Center, new Vector2(0, 1), Vector2.zero);
            var boost = Txt(player, "Boost", "Скорострельность", font, 14, new Color(1f, 0.85f, 0.3f, 0.9f), TextAnchor.MiddleLeft, TL, TL, new Vector2(46, -28), new Vector2(200, 18));
            Shadow(boost.gameObject);
            hud.boostBadge = boost.gameObject;

            // --- Таймер выживания (сверху по центру, полупрозрачный) ---
            hud.timerText = Txt(root, "Timer", "00:00", font, 26, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleCenter, TC, TC, new Vector2(0, -18), new Vector2(200, 36));
            Shadow(hud.timerText.gameObject);

            // --- Босс (тонкая полоска под таймером) ---
            var bossBar = Rect(root, "BossBar", TC, TC, new Vector2(0, -62), new Vector2(520, 30));
            hud.bossBar = bossBar.gameObject;
            var bossLabel = Txt(bossBar, "Label", "Босс", font, 14, soft, TextAnchor.MiddleCenter, TC, TC, Vector2.zero, new Vector2(200, 16));
            Shadow(bossLabel.gameObject);
            var bossBack = Img(bossBar, "Back", barBg, new Color(1f, 1f, 1f, 0.45f), TC, TC, new Vector2(0, -18), new Vector2(520, 10));
            hud.bossFill = Filled(bossBack, "Fill", barRed, Image.FillMethod.Horizontal);
            bossBar.gameObject.SetActive(false);

            // --- Подсказки управления (снизу слева, компактно; исчезают сами, H — вернуть) ---
            var controls = Img(root, "Controls", null, new Color(0f, 0f, 0f, 0.35f), BL, BL, new Vector2(20, 20), new Vector2(300, 176), sliced: false);
            hud.controls = controls.gameObject.AddComponent<CanvasGroup>();
            hud.controls.blocksRaycasts = false;
            string[,] lines =
            {
                { "WASD", "движение" }, { "мышь", "прицел" }, { "ЛКМ", "стрельба" }, { "Shift", "рывок" }, { "Esc", "пауза и настройки" }, { "F1 / H", "статистика / подсказки" },
            };
            hud.controlKeys = new Text[lines.GetLength(0)];
            hud.controlActions = new Text[lines.GetLength(0)];
            for (int i = 0; i < lines.GetLength(0); i++)
            {
                float y = -12 - i * 26;
                hud.controlKeys[i] = Txt(controls, "Key" + i, lines[i, 0], font, 15, Color.white, TextAnchor.MiddleLeft, TL, TL, new Vector2(14, y), new Vector2(120, 24));
                hud.controlActions[i] = Txt(controls, "Action" + i, lines[i, 1], font, 15, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft, TL, TL, new Vector2(130, y), new Vector2(160, 24));
            }

            // --- Статистика (F1, справа) ---
            var stats = Img(root, "StatsPanel", null, new Color(0f, 0f, 0f, 0.55f), MR, MR, new Vector2(-20, 40), new Vector2(560, 250), sliced: false);
            Txt(stats, "Title", "Статистика (F1)", font, 18, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft, TL, TL, new Vector2(18, -8), new Vector2(520, 30));
            var statsText = Txt(stats, "Text", "", fontNarrow, 18, Color.white, TextAnchor.UpperLeft, TL, TL, new Vector2(18, -42), new Vector2(520, 200));
            var overlay = canvasGo.AddComponent<StatsOverlay>();
            overlay.panel = stats.gameObject;
            overlay.text = statsText;
            stats.gameObject.SetActive(false);

            // --- Надписи над игроком и стрелки к целям за экраном ---
            var floatLayer = Rect(root, "FloatingText", Stretch, Center, Vector2.zero, Vector2.zero);
            var floating = floatLayer.gameObject.AddComponent<FloatingText>();
            floating.template = Txt(floatLayer, "Template", "Урон +1", font, 26, Color.white, TextAnchor.MiddleCenter, Center, Center, Vector2.zero, new Vector2(600, 40));
            Outline(floating.template.gameObject);

            var arrowLayer = Rect(root, "Indicators", Stretch, Center, Vector2.zero, Vector2.zero);
            var indicators = arrowLayer.gameObject.AddComponent<OffscreenIndicators>();
            indicators.arrowTemplate = Img(arrowLayer, "Arrow", arrow, Color.white, Center, Center, Vector2.zero, new Vector2(30, 30), sliced: false);

            BuildPauseMenu(canvasGo, root, overlay);

            // --- Конец игры ---
            var end = Img(root, "EndScreen", null, new Color(0f, 0f, 0f, 0.6f), Center, Center, Vector2.zero, Vector2.zero, sliced: false);
            StretchFull(end.rectTransform);
            hud.endPanel = end.gameObject;
            hud.endTitle = Txt(end, "Title", "Игра окончена", font, 72, Color.white, TextAnchor.MiddleCenter, Center, Center, new Vector2(0, 110), new Vector2(900, 100));
            Shadow(hud.endTitle.gameObject);
            hud.endStats = Txt(end, "Stats", "Время: 00:00     Убито врагов: 0", font, 26, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, Center, Center, new Vector2(0, 30), new Vector2(900, 40));
            hud.restartButton = TextButton(end.transform, "Restart", "Заново", Center, Center, new Vector2(0, -70), new Vector2(300, 84), 30);
            end.gameObject.SetActive(false);

            // --- Стартовый экран (поверх всего) ---
            var title = Img(root, "TitleScreen", null, Color.black, Center, Center, Vector2.zero, Vector2.zero, sliced: false);
            StretchFull(title.rectTransform);
            title.raycastTarget = true;
            hud.titleScreen = title.gameObject.AddComponent<CanvasGroup>();
            var name = Txt(title, "Name", "IRON DESCENT", font, 84, Color.white, TextAnchor.MiddleCenter, Center, Center, new Vector2(0, 70), new Vector2(1400, 120));
            Shadow(name.gameObject);
            hud.titlePrompt = Txt(title, "Prompt", "Нажмите любую кнопку", font, 26, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, Center, Center, new Vector2(0, -40), new Vector2(1000, 40));
        }

        // Пауза: затемнение, заголовок, галочки флагов оптимизаций (ЛР), переключатель статистики, кнопки.
        static void BuildPauseMenu(GameObject canvasGo, Transform root, StatsOverlay overlay)
        {
            var menu = canvasGo.AddComponent<PauseMenu>();
            menu.stats = overlay;

            var dim = Img(root, "PauseMenu", null, new Color(0f, 0f, 0f, 0.6f), Center, Center, Vector2.zero, Vector2.zero, sliced: false);
            StretchFull(dim.rectTransform);
            dim.raycastTarget = true;   // клики не проходят сквозь меню
            menu.panel = dim.gameObject;

            var title = Txt(dim, "Title", "Пауза", font, 56, Color.white, TextAnchor.MiddleCenter, TC, TC, new Vector2(0, -70), new Vector2(800, 80));
            Shadow(title.gameObject);

            var card = Img(dim, "Card", null, new Color(0.05f, 0.06f, 0.09f, 0.88f), Center, Center, new Vector2(0, -10), new Vector2(700, 560), sliced: false);
            Txt(card, "Section", "Оптимизации (галочка — включено)", font, 20, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft, TL, TL, new Vector2(28, -18), new Vector2(580, 28));

            float y = -60f;
            Toggle Row(string label, string tag, bool enabled)
            {
                var t = ToggleRow(card, label, tag, y, enabled);
                y -= 40f;
                return t;
            }
            menu.cacheComponents = Row("Кэширование компонентов", "компоненты", true);
            menu.simplePhysics = Row("Упрощённая физика пуль", "физика", true);
            menu.staticWalls = Row("Статический батчинг стен", "после «Заново»", true);
            menu.leakMode = Row("Утечки памяти (наивно)", "память", true);
            menu.allocFreeUI = Row("Интерфейс без выделения памяти", "интерфейс", true);
            menu.usePooling = Row("Пул объектов", "пулы", true);
            menu.aStar = Row("A* вместо Dijkstra", "поиск", true);
            menu.optimizedAStar = Row("Оптимизированный A* (куча)", "поиск", true);
            menu.usePathCache = Row("Кэш путей", "кэш", true);
            menu.precomputedPatterns = Row("Таблица направлений пуль", "паттерны", true);
            y -= 10f;
            menu.statsToggle = Row("Показать статистику", "F1", true);

            menu.resumeButton = Button(dim, "Resume", "Продолжить", new Vector2(-390, 70));
            menu.restartButton = Button(dim, "Restart", "Заново", new Vector2(-130, 70));
            menu.menuButton = Button(dim, "Menu", "В меню", new Vector2(130, 70));
            menu.quitButton = Button(dim, "Quit", "Выход", new Vector2(390, 70));
        }

        static Toggle ToggleRow(Image parent, string label, string tag, float y, bool enabled, float width = 640f)
        {
            var row = Rect(parent.transform, label, TL, TL, new Vector2(28, y), new Vector2(width, 34));
            var toggle = row.gameObject.AddComponent<Toggle>();
            toggle.transition = Selectable.Transition.None;   // подсветку делает UiSelectHighlight
            var bg = Img(row, "Highlight", null, new Color(1f, 1f, 1f, 0f), Stretch, Center, Vector2.zero, Vector2.zero, sliced: false);
            bg.rectTransform.offsetMin = new Vector2(-10f, -3f);
            bg.rectTransform.offsetMax = new Vector2(10f, 3f);
            var hl = row.gameObject.AddComponent<UiSelectHighlight>();
            hl.target = bg;
            var box = Img(row, "Box", checkBox, Color.white, TL, TL, Vector2.zero, new Vector2(32, 32), sliced: false);
            box.raycastTarget = true;
            var mark = Img(box, "Check", checkMark, Color.white, Center, Center, Vector2.zero, new Vector2(22, 22), sliced: false);
            toggle.targetGraphic = box;
            toggle.graphic = mark;
            toggle.interactable = enabled;
            var alpha = enabled ? 1f : 0.35f;
            float tagWidth = width >= 600f ? 200f : 110f;
            Txt(row, "Label", label, font, 22, new Color(1f, 1f, 1f, alpha), TextAnchor.MiddleLeft, TL, TL, new Vector2(46, 0), new Vector2(width - 46f - tagWidth, 34));
            Txt(row, "Tag", tag, font, 17, new Color(1f, 0.85f, 0.35f, enabled ? 0.9f : 0.5f), TextAnchor.MiddleRight, TR, TR, Vector2.zero, new Vector2(tagWidth, 34));
            return toggle;
        }

        static Button Button(Image parent, string name, string label, Vector2 bottomOffset)
        {
            return TextButton(parent.transform, name, label, BC, BC, bottomOffset, new Vector2(240, 76), 28);
        }

        static void LoadAssets()
        {
            // В шрифтах Kenney нет кириллицы — интерфейс на русском использует встроенный шрифт Unity.
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fontNarrow = font;
            greyPanel = SetupUtil.Sprite($"{Png}/Grey/Default/button_rectangle_depth_flat.png", 18);
            bluePanel = SetupUtil.Sprite($"{Png}/Blue/Default/button_rectangle_depth_flat.png", 18);
            keyCap = SetupUtil.Sprite($"{Png}/Grey/Default/button_square_depth_flat.png", 14);
            barBg = SetupUtil.Sprite($"{Png}/Grey/Default/slide_horizontal_grey.png", 6);
            barRed = SetupUtil.Sprite($"{Png}/Red/Default/slide_horizontal_color.png", 6);
            roundGrey = SetupUtil.Sprite($"{Png}/Grey/Default/button_round_depth_flat.png");
            roundBlueFlat = SetupUtil.Sprite($"{Png}/Blue/Default/button_round_flat.png");
            roundBlue = SetupUtil.Sprite($"{Png}/Blue/Default/button_round_depth_flat.png");
            greenButton = SetupUtil.Sprite($"{Png}/Green/Default/button_rectangle_depth_gradient.png", 18);
            yellowBadge = SetupUtil.Sprite($"{Png}/Yellow/Default/button_rectangle_flat.png", 16);
            star = SetupUtil.Sprite($"{Png}/Yellow/Default/star.png");
            checkBox = SetupUtil.Sprite($"{Png}/Grey/Default/check_square_grey.png");
            checkMark = SetupUtil.Sprite($"{Png}/Blue/Default/icon_checkmark.png");
            arrow = SetupUtil.Sprite($"{Png}/Grey/Default/arrow_basic_n.png");
            redButton = SetupUtil.Sprite($"{Png}/Red/Default/button_rectangle_depth_gradient.png", 18);
            greyButton = SetupUtil.Sprite($"{Png}/Grey/Default/button_rectangle_depth_gradient.png", 18);
        }

        // Якоря
        static readonly Vector2 TL = new Vector2(0, 1), TC = new Vector2(0.5f, 1), TR = new Vector2(1, 1);
        static readonly Vector2 BL = new Vector2(0, 0), BC = new Vector2(0.5f, 0), BR = new Vector2(1, 0);
        static readonly Vector2 MR = new Vector2(1, 0.5f), Center = new Vector2(0.5f, 0.5f);
        static readonly Vector2 Stretch = new Vector2(-1, -1);   // маркер: растянуть на родителя

        static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            if (anchor == Stretch)
            {
                StretchFull(rt);
                rt.anchoredPosition = pos;
            }
            else
            {
                rt.anchorMin = rt.anchorMax = anchor;
                rt.pivot = pivot;
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
            return rt;
        }

        static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = Center;
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
        }

        static Image Img(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool sliced = true)
        {
            var rt = Rect(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced && sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        static Image Img(RectTransform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool sliced = true) =>
            Img(parent.transform, name, sprite, color, anchor, pivot, pos, size, sliced);

        static Image Img(Image parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool sliced = true) =>
            Img(parent.transform, name, sprite, color, anchor, pivot, pos, size, sliced);

        static Image Filled(Image back, string name, Sprite sprite, Image.FillMethod method)
        {
            var img = Img(back.transform, name, sprite, Color.white, Stretch, Center, Vector2.zero, Vector2.zero, sliced: false);
            img.type = Image.Type.Filled;
            img.fillMethod = method;
            img.fillOrigin = 0;
            return img;
        }

        static Text Txt(Transform parent, string name, string value, Font f, int size, Color color, TextAnchor align,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 rectSize)
        {
            var rt = Rect(parent, name, anchor, pivot, pos, rectSize);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = f;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = value;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Text Txt(Image parent, string name, string value, Font f, int size, Color color, TextAnchor align,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 rectSize) =>
            Txt(parent.transform, name, value, f, size, color, align, anchor, pivot, pos, rectSize);

        static Text Txt(RectTransform parent, string name, string value, Font f, int size, Color color, TextAnchor align,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 rectSize) =>
            Txt(parent.transform, name, value, f, size, color, align, anchor, pivot, pos, rectSize);

        static void Shadow(GameObject go)
        {
            var sh = go.AddComponent<UnityEngine.UI.Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.5f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }

        static void Outline(GameObject go)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.6f);
            o.effectDistance = new Vector2(2f, -2f);
        }
    }
}
