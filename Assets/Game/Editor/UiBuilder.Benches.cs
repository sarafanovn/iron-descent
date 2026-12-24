using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DungeonShooter.EditorTools
{
    // UI главного меню и стендов лабораторных — в том же стиле (kenney UI pack, шрифт Kenney Future).
    public static partial class UiBuilder
    {
        const float PanelWidth = 560f;
        static readonly Color ScreenInk = new Color32(237, 241, 245, 255);
        static readonly Color ScreenMuted = new Color32(174, 183, 194, 255);
        static readonly Color ScreenSurface = new Color32(32, 37, 45, 255);
        static readonly Color ScreenAccent = new Color32(94, 213, 227, 255);

        static Transform NewCanvas()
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
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
            return canvasGo.transform;
        }

        // ---------- Главное меню ----------

        public static void BuildMainMenu()
        {
            var root = NewCanvas();
            root.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var menu = root.gameObject.AddComponent<MainMenu>();

            var bg = Img(root, "Background", null, new Color(0.04f, 0.045f, 0.06f), Center, Center, Vector2.zero, Vector2.zero, sliced: false);
            StretchFull(bg.rectTransform);

            // Меню
            var list = Rect(root, "Menu", Stretch, Center, Vector2.zero, Vector2.zero);
            menu.menu = list.gameObject.AddComponent<CanvasGroup>();
            var name = Txt(list, "Name", "IRON DESCENT", font, 72, Color.white, TextAnchor.MiddleCenter, TC, TC, new Vector2(0, -110), new Vector2(1400, 100));
            Shadow(name.gameObject);
            menu.play = TextButton(list, "Play", "Играть", Center, Center, new Vector2(0, 90), new Vector2(560, 76), 26);
            menu.openBenchmarks = TextButton(list, "Benchmarks", "Бенчмарк", Center, Center, new Vector2(0, -2), new Vector2(560, 76), 26);
            menu.quit = TextButton(list, "Quit", "Выход", Center, Center, new Vector2(0, -94), new Vector2(560, 76), 26);
            BuildBenchmarks(root, menu);

            // Экран загрузки
            var loading = Rect(root, "Loading", Stretch, Center, Vector2.zero, Vector2.zero);
            menu.loading = loading.gameObject;
            menu.loadingText = Txt(loading, "Text", "Загрузка", font, 28, Color.white, TextAnchor.MiddleCenter, Center, Center, new Vector2(0, 40), new Vector2(1200, 40));
            var barBack = Img(loading, "Bar", null, ScreenSurface, Center, Center, new Vector2(0, -20), new Vector2(700, 12));
            menu.loadingFill = Img(barBack, "Fill", null, ScreenAccent, Stretch, Center, Vector2.zero, Vector2.zero);
            menu.loadingFill.rectTransform.anchorMax = Vector2.up;

            // «Нажмите любую кнопку»
            var title = Img(root, "Title", null, Color.black, Center, Center, Vector2.zero, Vector2.zero, sliced: false);
            StretchFull(title.rectTransform);
            menu.title = title.gameObject.AddComponent<CanvasGroup>();
            var tName = Txt(title, "Name", "IRON DESCENT", font, 84, Color.white, TextAnchor.MiddleCenter, Center, Center, new Vector2(0, 70), new Vector2(1400, 120));
            Shadow(tName.gameObject);
            menu.titlePrompt = Txt(title, "Prompt", "Нажмите любую кнопку", font, 26, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, Center, Center, new Vector2(0, -40), new Vector2(1000, 40));
        }

        static void BuildBenchmarks(Transform root, MainMenu menu)
        {
            const float width = 864f;
            var page = Rect(root, "Benchmarks", Center, TL, new Vector2(-width / 2f, 312), new Vector2(width, 624));
            menu.benchmarks = page.gameObject.AddComponent<CanvasGroup>();
            Txt(page, "Game", "Iron Descent / Стенды производительности", font, 24, ScreenMuted,
                TextAnchor.MiddleLeft, TL, TL, Vector2.zero, new Vector2(width, 32));
            Txt(page, "Title", "Бенчмарк", font, 44, ScreenInk,
                TextAnchor.MiddleLeft, TL, TL, new Vector2(0, -40), new Vector2(width, 56));

            menu.graphics = BenchEntry(page, 124, "Графика", "LOD, батчинг и освещение");
            menu.paths = BenchEntry(page, 220, "Поиск пути", "Dijkstra, A* и кэш путей");
            menu.pooling = BenchEntry(page, 316, "Пул объектов", "Instantiate / Destroy и повторное использование");
            menu.streaming = BenchEntry(page, 412, "Загрузка ассетов", "Сжатие, ленивая загрузка и выгрузка");
            menu.closeBenchmarks = TextButton(page, "CloseBenchmarks", "В главное меню (Esc)", TL, TL,
                new Vector2(0, -528), new Vector2(page.rect.width, 80), 24);
        }

        static Button BenchEntry(RectTransform page, float top, string label, string description)
        {
            var row = Img(page, label, greyButton, Color.white, TL, TL, new Vector2(0, -top), new Vector2(page.rect.width, 80));
            var button = StyleButton(row);
            Txt(row, "Label", label, font, 26, Dark, TextAnchor.MiddleLeft, TL, TL, new Vector2(28, -12), new Vector2(page.rect.width - 56, 34));
            Txt(row, "Description", description, font, 20, new Color(Dark.r, Dark.g, Dark.b, 0.72f),
                TextAnchor.MiddleLeft, TL, TL, new Vector2(28, -46), new Vector2(page.rect.width - 56, 26));
            return button;
        }

        // Единый стиль всех кнопок интерфейса: серая панель kenney, тёмная надпись и одна подсветка выбора.
        static Button StyleButton(Image img, float selectedScale = 1.03f)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            var hl = img.gameObject.AddComponent<UiSelectHighlight>();
            hl.target = img;
            hl.normalColor = Color.white;
            hl.selectedColor = new Color(1f, 0.95f, 0.75f);
            hl.selectedScale = selectedScale;
            return b;
        }

        static Button TextButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pivot,
            Vector2 pos, Vector2 size, int fontSize, float selectedScale = 1.03f)
        {
            var img = Img(parent, name, greyButton, Color.white, anchor, pivot, pos, size);
            var b = StyleButton(img, selectedScale);
            Txt(img, "Label", label, font, fontSize, Dark, TextAnchor.MiddleCenter, Stretch, Center, new Vector2(0, 3), Vector2.zero);
            return b;
        }

        // ---------- Общие элементы стендов ----------

        // Панель слева на всю высоту: заголовок, описание; возвращает панель и Y для следующих элементов.
        static Image BenchPanel(Transform root, string title, string description, out float y)
        {
            var panel = Img(root, "Panel", null, new Color(0f, 0f, 0f, 0.6f), TL, TL, Vector2.zero, new Vector2(PanelWidth, 1080), sliced: false);
            panel.rectTransform.anchorMin = new Vector2(0, 0);
            panel.rectTransform.anchorMax = new Vector2(0, 1);
            panel.rectTransform.pivot = new Vector2(0, 1);
            panel.rectTransform.sizeDelta = new Vector2(PanelWidth, 0);
            Txt(panel, "Title", title, font, 34, Color.white, TextAnchor.MiddleLeft, TL, TL, new Vector2(28, -24), new Vector2(PanelWidth - 40, 50));
            var d = Txt(panel, "Description", description, fontNarrow, 17, new Color(1f, 1f, 1f, 0.7f), TextAnchor.UpperLeft, TL, TL, new Vector2(28, -84), new Vector2(PanelWidth - 56, 60));
            d.horizontalOverflow = HorizontalWrapMode.Wrap;
            y = -160f;
            return panel;
        }

        static Button PanelButton(Image panel, string label, ref float y)
        {
            var b = TextButton(panel.transform, label, label, TL, TL, new Vector2(28, y), new Vector2(PanelWidth - 56, 60), 22);
            y -= 70f;
            return b;
        }

        static Text ButtonLabel(Button b) => b.GetComponentInChildren<Text>();

        static Toggle PanelToggle(Image panel, string label, string tag, ref float y)
        {
            var t = ToggleRow(panel, label, tag, y, true, PanelWidth - 56f);
            y -= 42f;
            return t;
        }

        static Text StatusLine(Transform root, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize = 18)
        {
            var t = Txt(root, "Status", "", fontNarrow, fontSize, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleLeft, anchor, anchor, pos, size);
            Shadow(t.gameObject);
            return t;
        }

        // Таблица справа: подложка + колонки заданной ширины.
        static TableView Table(Transform root, string name, Vector2 anchor, Vector2 pos, float[] widths, float height)
        {
            float total = 20f;
            foreach (var w in widths) total += w;
            var bg = Img(root, name, null, new Color(0f, 0f, 0f, 0.55f), anchor, anchor, pos, new Vector2(total, height), sliced: false);
            var view = bg.gameObject.AddComponent<TableView>();
            view.columns = new Text[widths.Length];
            float x = 12f;
            for (int i = 0; i < widths.Length; i++)
            {
                view.columns[i] = Txt(bg, "Col" + i, "", fontNarrow, 17, i == 0 ? Color.white : new Color(0.75f, 0.95f, 1f),
                    TextAnchor.UpperLeft, TL, TL, new Vector2(x, -10), new Vector2(widths[i] - 6, height - 20));
                x += widths[i];
            }
            return view;
        }

        // ---------- Стенд поиска пути (ЛР 4) ----------

        public static void BuildPathBenchUi(PathBench bench)
        {
            var root = NewCanvas();
            root.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var panel = BenchPanel(root, "Поиск пути",
                "Dijkstra, наивный A* и оптимизированный A* на картах 31–241; толпа врагов без кэша и с кэшем путей.", out float y);
            bench.runButton = PanelButton(panel, "Запустить замер", ref y);
            bench.algorithmButton = PanelButton(panel, "A* оптимизированный  ›", ref y);
            bench.previewButton = PanelButton(panel, "Показать поиск", ref y);
            bench.newMapButton = PanelButton(panel, "Другая карта", ref y);
            bench.backButton = PanelButton(panel, "К бенчмаркам (Esc)", ref y);
            var map = Rect(panel.transform, "Map", TL, TL, new Vector2(28, y - 8), new Vector2(427, 427));
            bench.mapView = map.gameObject.AddComponent<RawImage>();
            bench.mapView.raycastTarget = false;
            bench.previewInfo = StatusLine(panel.transform, TL, new Vector2(28, y - 442), new Vector2(500, 28), 21);
            var legend = Txt(panel, "Legend",
                "<color=#90DF8E>■</color> Старт    <color=#FFA477>■</color> Цель    <color=#316C7E>■</color> Раскрыто    <color=#5ED5E3>■</color> Путь",
                font, 20, ScreenMuted, TextAnchor.MiddleLeft, TL, TL, new Vector2(28, y - 475), new Vector2(500, 30));
            legend.supportRichText = true;

            bench.status = StatusLine(root, TL, new Vector2(PanelWidth + 30, -24), new Vector2(1300, 30), 20);
            bench.table = Table(root, "Results", TL, new Vector2(PanelWidth + 30, -70), new float[] { 110, 190, 140, 100, 200, 110 }, 272);
            bench.crowdTable = Table(root, "Crowd", TL, new Vector2(PanelWidth + 30, -362), new float[] { 110, 360, 150, 230 }, 218);
        }

        // ---------- Стенд пулинга (ЛР 5) ----------

        public static void BuildPoolBenchUi(PoolBench bench)
        {
            var root = NewCanvas();
            root.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var panel = BenchPanel(root, "Пул объектов",
                "Шторм пуль: Instantiate / Destroy против пула объектов. Настройте нагрузку перед замером.", out float y);
            bench.runButton = PanelButton(panel, "Запустить замер", ref y);
            bench.toggleButton = PanelButton(panel, "Пул объектов: выкл", ref y);
            bench.toggleLabel = ButtonLabel(bench.toggleButton);
            bench.backButton = PanelButton(panel, "К бенчмаркам (Esc)", ref y);
            bench.bulletCountLabel = Txt(panel, "BulletCount", "", font, 22, ScreenInk, TextAnchor.MiddleLeft,
                TL, TL, new Vector2(28, y - 18), new Vector2(PanelWidth - 56, 34));
            bench.bulletCountSlider = PoolLoadSlider(panel, y - 60);
            Txt(panel, "LoadMin", PoolBench.MinBulletsPerRing.ToString("N0"), font, 18, ScreenMuted, TextAnchor.MiddleLeft,
                TL, TL, new Vector2(28, y - 110), new Vector2(128, 28));
            Txt(panel, "LoadMax", PoolBench.MaxBulletsPerRing.ToString("N0"), font, 18, ScreenMuted, TextAnchor.MiddleRight,
                TR, TR, new Vector2(-28, y - 110), new Vector2(128, 28));

            bench.status = StatusLine(root, TL, new Vector2(PanelWidth + 30, -24), new Vector2(1300, 30), 20);
            bench.live = StatusLine(root, TL, new Vector2(PanelWidth + 30, -70), new Vector2(1300, 56), 18);
            bench.table = Table(root, "Results", BL, new Vector2(PanelWidth + 30, 30), new float[] { 235, 100, 100, 150, 90, 100, 110, 120, 155 }, 150);
            Txt(root, "ActiveNote", "¹ Среднее фактическое число активных пуль за кадр", font, 16, ScreenMuted,
                TextAnchor.MiddleLeft, BL, BL, new Vector2(PanelWidth + 42, 48), new Vector2(1100, 24));
        }

        static Slider PoolLoadSlider(Image panel, float y)
        {
            var track = Img(panel, "BulletCountSlider", null, new Color32(28, 33, 40, 255), TL, TL,
                new Vector2(28, y), new Vector2(PanelWidth - 56, 44));
            track.raycastTarget = true;
            var slider = track.gameObject.AddComponent<Slider>();
            var range = Rect(track.transform, "Range", Stretch, Center, Vector2.zero, Vector2.zero);
            range.offsetMin = new Vector2(12, 0);
            range.offsetMax = new Vector2(-12, 0);
            Img(range, "Rail", null, new Color32(67, 75, 85, 255), Stretch, Center, Vector2.zero, Vector2.zero)
                .rectTransform.sizeDelta = new Vector2(0, -36);
            var fill = Img(range, "Fill", null, ScreenAccent, Stretch, Center, Vector2.zero, Vector2.zero);
            fill.rectTransform.sizeDelta = new Vector2(0, -36);
            var handle = Img(range, "Handle", null, Color.white, Stretch, Center, Vector2.zero, Vector2.zero);
            handle.rectTransform.sizeDelta = new Vector2(20, -12);
            handle.raycastTarget = true;
            slider.targetGraphic = handle;
            slider.handleRect = handle.rectTransform;
            slider.fillRect = fill.rectTransform;
            var colors = slider.colors;
            colors.selectedColor = colors.highlightedColor = ScreenAccent;
            slider.colors = colors;
            return slider;
        }

        // ---------- Стенд загрузки ассетов (ЛР 5) ----------

        public static void BuildAssetStreamUi(AssetStreamBench bench)
        {
            var root = NewCanvas();
            var panel = BenchPanel(root, "Загрузка ассетов",
                "Одинаковые текстуры и звуки без сжатия и со сжатием; загрузка по требованию и выгрузка.", out float y);
            bench.loadRawButton = PanelButton(panel, "Загрузить без сжатия", ref y);
            bench.loadCompressedButton = PanelButton(panel, "Загрузить со сжатием", ref y);
            bench.unloadButton = PanelButton(panel, "Выгрузить всё", ref y);
            bench.compareButton = PanelButton(panel, "Сравнить", ref y);
            bench.leakToggle = PanelToggle(panel, "Утечка: кэш загрузчика не очищается", "", ref y);
            bench.backButton = PanelButton(panel, "К бенчмаркам (Esc)", ref y);

            bench.thumbnails = new RawImage[4];
            for (int i = 0; i < 4; i++)
            {
                var r = Rect(panel.transform, "Thumb" + i, TL, TL, new Vector2(28 + i * 128, y - 10), new Vector2(118, 118));
                bench.thumbnails[i] = r.gameObject.AddComponent<RawImage>();
                bench.thumbnails[i].color = Color.white;
            }

            bench.status = StatusLine(root, TL, new Vector2(PanelWidth + 30, -24), new Vector2(1300, 30), 20);
            bench.memoryText = StatusLine(root, TL, new Vector2(PanelWidth + 30, -62), new Vector2(1300, 30), 18);
            bench.assetTable = Table(root, "Assets", TL, new Vector2(PanelWidth + 30, -100), new float[] { 210, 110, 380, 150, 120 }, 300);
            bench.resultTable = Table(root, "Results", TL, new Vector2(PanelWidth + 30, -420), new float[] { 130, 170, 220, 200, 150 }, 260);
        }

        // ---------- Стенд графики (ЛР 3) ----------

        public static void BuildGraphicsUi(GraphicsBench bench)
        {
            var root = NewCanvas();
            var panel = BenchPanel(root, "Графика",
                "400 роботов с LOD, 16 источников света; камера всегда едет по одному маршруту.", out float y);
            bench.lodToggle = PanelToggle(panel, "LOD (3 уровня)", "", ref y);
            bench.staticBatchingToggle = PanelToggle(panel, "Статический батчинг", "", ref y);
            bench.instancingToggle = PanelToggle(panel, "GPU instancing", "", ref y);
            bench.srpBatcherToggle = PanelToggle(panel, "SRP Batcher", "", ref y);
            bench.occlusionToggle = PanelToggle(panel, "Occlusion culling", "", ref y);
            y -= 8f;
            bench.lightingLabel = Txt(panel, "LightingLabel", "Освещение", font, 18, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft, TL, TL, new Vector2(28, y), new Vector2(PanelWidth - 56, 30));
            y -= 40f;
            bench.lightingButtons = new[]
            {
                PanelButton(panel, "Реалтайм без теней", ref y),
                PanelButton(panel, "Реалтайм с тенями", ref y),
                PanelButton(panel, "Запечённое", ref y),
            };
            y -= 8f;
            bench.runButton = PanelButton(panel, "Запустить замер", ref y);
            bench.backButton = PanelButton(panel, "К бенчмаркам (Esc)", ref y);

            bench.status = StatusLine(root, TL, new Vector2(PanelWidth + 30, -24), new Vector2(1300, 30), 20);
            bench.live = StatusLine(root, TL, new Vector2(PanelWidth + 30, -60), new Vector2(1300, 30), 18);
            bench.table = Table(root, "Results", BR, new Vector2(-20, 20), new float[] { 420, 80, 100, 100, 100, 140 }, 330);
        }
    }
}
