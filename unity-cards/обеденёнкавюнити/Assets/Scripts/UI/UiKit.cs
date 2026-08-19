using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Cards.UI
{
    /// <summary>
    /// Сборка интерфейса кодом. Ничего не надо перетаскивать в инспекторе:
    /// панели, кнопки и поля создаются на лету, поэтому сцена собирается
    /// одним объектом и сразу работает.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(0.97f, 0.98f, 0.99f);
        public static readonly Color Dim = new Color(0.58f, 0.64f, 0.72f);
        public static readonly Color Panel = new Color(0.07f, 0.09f, 0.15f, 0.94f);
        // Не «Field» — это имя занято методом, который делает поле ввода.
        public static readonly Color Sunken = new Color(0.13f, 0.16f, 0.24f);
        public static readonly Color Blue = new Color(0.23f, 0.51f, 0.96f);
        public static readonly Color Green = new Color(0.13f, 0.77f, 0.37f);
        public static readonly Color Amber = new Color(0.96f, 0.62f, 0.04f);
        public static readonly Color Red = new Color(0.94f, 0.27f, 0.27f);
        public static readonly Color Violet = new Color(0.55f, 0.36f, 0.96f);
        public static readonly Color Slate = new Color(0.28f, 0.33f, 0.41f);
        public static readonly Color Teal = new Color(0.05f, 0.58f, 0.53f);

        static Font _font;

        /// <summary>Встроенный шрифт: в 2022+ он зовётся иначе, чем раньше.</summary>
        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                        ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                return _font;
            }
        }

        /// <summary>
        /// Телефон ли это — по устройству, а не по размеру окна.
        ///
        /// Размер окна на столе меняют мышкой, а вот сенсорный экран без
        /// мыши бывает только у телефона и планшета.
        /// </summary>
        public static bool Phone =>
            Application.isMobilePlatform ||
            (Core.TouchBridge.Present && Screen.width < 1300);

        /// <summary>Узкий ли экран: на нём панели ставятся иначе.</summary>
        public static bool Narrow => (float)Screen.width / Mathf.Max(1, Screen.height) < 1.5f;

        /// <summary>Канвас на весь экран. EventSystem создаётся, если его нет,
        /// иначе клики по кнопкам просто не дойдут.</summary>
        public static Canvas CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler),
                                    typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Без этого элементы садятся на дробные пиксели и всё выглядит
            // мылким: масштаб канваса почти никогда не бывает целым.
            canvas.pixelPerfect = true;

            // Разрешение-образец нарочно небольшое: чем оно меньше, тем крупнее
            // выходит интерфейс на настоящем экране. На телефоне берём ещё
            // меньше — там экран близко к глазам, но сам по себе маленький, и
            // настольные кнопки на нём выходят с ноготь.
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Phone
                ? new Vector2(720, 405) : new Vector2(1152, 648);

            // На узком экране тянемся по ширине: по высоте там места больше.
            scaler.matchWidthOrHeight = Narrow ? 0f : 0.5f;
            scaler.referencePixelsPerUnit = 100f;

            EnsureEventSystem();
            return canvas;
        }

        /// <summary>Без EventSystem кнопки не нажимаются. Модуль ввода должен
        /// совпадать с системой ввода проекта, иначе UI молча не откликается.</summary>
        public static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        public static RectTransform Box(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.color = color;

            // Прозрачные подложки не должны ловить мышь. Игровая панель
            // растянута на весь экран, и её невидимый Image перехватывал бы
            // все клики — до стола они бы просто не доходили.
            image.raycastTarget = color.a > 0.01f;

            return (RectTransform)go.transform;
        }

        /// <summary>Колонка с автораскладкой — дети встают друг под другом.</summary>
        public static RectTransform Column(Transform parent, string name, Color color,
                                           int padding = 12, int spacing = 6)
        {
            RectTransform box = Box(parent, name, color);
            var layout = box.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            return box;
        }

        /// <summary>
        /// Прокручиваемая колонка: снаружи панель нужного размера, внутри
        /// содержимое любой длины.
        ///
        /// Возвращает колонку для содержимого, а панель отдаёт через outer —
        /// её и надо ставить на место через Dock.
        /// </summary>
        public static RectTransform ScrollColumn(Transform parent, string name, Color color,
                                                 out RectTransform outer,
                                                 int padding = 12, int spacing = 6)
        {
            outer = Box(parent, name, color);
            var scroll = outer.gameObject.AddComponent<ScrollRect>();

            RectTransform viewport = Box(outer, "Viewport", Color.clear);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(2, 2);
            viewport.offsetMax = new Vector2(-2, -2);
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            mask.padding = Vector4.zero;

            RectTransform content = Column(viewport, "Содержимое", Color.clear, padding, spacing);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.sizeDelta = new Vector2(0, 0);

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            return content;
        }

        /// <summary>Строка с автораскладкой — дети встают в ряд.</summary>
        public static RectTransform Row(Transform parent, int spacing = 8, int height = 44)
        {
            RectTransform box = Box(parent, "Row", Color.clear);
            var layout = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childForceExpandWidth = true;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            Fix(box, height);
            return box;
        }

        public static Text Label(Transform parent, string text, int size = 18,
                                 Color? color = null, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.font = Font;
            label.fontSize = size;
            label.color = color ?? Ink;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = text;
            label.supportRichText = true;
            return label;
        }

        public static Button Button(Transform parent, string caption, Color color,
                                    UnityAction onClick, int size = 16)
        {
            RectTransform box = Box(parent, "Button", color);
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box.GetComponent<Image>();
            if (onClick != null) button.onClick.AddListener(onClick);

            Text label = Label(box, caption, size, Color.white, TextAnchor.MiddleCenter);
            Stretch((RectTransform)label.transform);

            // Длинную надпись ужимаем, а не ломаем на строки: «ЗА БИЗНЕСЫ»
            // разъезжалось на три строчки и вылезало за края кнопки.
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = size;

            Fix(box, Phone ? 54 : 44);      // пальцем в мелкую кнопку не попасть
            return button;
        }

        public static InputField Field(Transform parent, string value, int width = 110,
                                       bool numeric = true)
        {
            RectTransform box = Box(parent, "Field", Sunken);
            var input = box.gameObject.AddComponent<InputField>();

            Text text = Label(box, value, 18, Ink, TextAnchor.MiddleCenter);
            var rect = (RectTransform)text.transform;
            Stretch(rect);
            rect.offsetMin = new Vector2(10, 2);
            rect.offsetMax = new Vector2(-10, -2);

            input.textComponent = text;
            input.text = value;
            input.contentType = numeric
                ? InputField.ContentType.IntegerNumber
                : InputField.ContentType.Standard;

            var element = box.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.minWidth = width;
            Fix(box, Phone ? 52 : 40);
            return input;
        }

        /// <summary>Выбор из списка. Свой, не UGUI-шный — см. Picker.</summary>
        public static Picker Dropdown(Transform parent, int width = 190) =>
            Picker.Build(parent, width);

        public static Toggle Toggle(Transform parent, string caption, bool value)
        {
            RectTransform box = Box(parent, "Toggle", Color.clear);
            var toggle = box.gameObject.AddComponent<Toggle>();

            RectTransform mark = Box(box, "Mark", Sunken);
            mark.anchorMin = new Vector2(0, 0.5f);
            mark.anchorMax = new Vector2(0, 0.5f);
            mark.sizeDelta = new Vector2(20, 20);
            mark.anchoredPosition = new Vector2(12, 0);

            RectTransform tick = Box(mark, "Tick", Green);
            Stretch(tick);
            tick.offsetMin = new Vector2(4, 4);
            tick.offsetMax = new Vector2(-4, -4);

            toggle.targetGraphic = mark.GetComponent<Image>();
            toggle.graphic = tick.GetComponent<Image>();
            toggle.isOn = value;

            Text label = Label(box, caption, 13, Dim);
            var labelRect = (RectTransform)label.transform;
            Stretch(labelRect);
            labelRect.offsetMin = new Vector2(30, 0);

            Fix(box, Phone ? 44 : 34);
            return toggle;
        }

        /// <summary>Прокручиваемая лента — под историю операций.</summary>
        public static Text ScrollingLog(Transform parent, int height)
        {
            RectTransform box = Box(parent, "Log", new Color(0.01f, 0.02f, 0.09f, 0.9f));
            Fix(box, height);

            RectTransform viewport = Box(box, "Viewport", Color.clear);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(8, 6);
            viewport.offsetMax = new Vector2(-8, -6);

            // Именно RectMask2D, а не Mask: обычная маска режет по картинке
            // подложки, а подложка тут прозрачная — и она срезала всё
            // содержимое подчистую. Лента была на месте, но невидимая.
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = Box(viewport, "Content", Color.clear);
            content.pivot = new Vector2(0.5f, 0f);
            content.anchorMin = new Vector2(0, 0);
            content.anchorMax = new Vector2(1, 0);
            content.sizeDelta = new Vector2(0, 0);

            // Раскладка + фиттер: лента растёт вниз по мере записей.
            // Голый Stretch с фиттером не дружит — высота не пересчитывается.
            var stack = content.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.childForceExpandHeight = false;
            stack.childControlHeight = true;
            stack.childControlWidth = true;

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Text text = Label(content, "", 15, Dim, TextAnchor.LowerLeft);

            var scroll = box.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;
            return text;
        }

        // ------------------------------------------------------------- мелочи

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Прибить высоту намертво — и как желаемую, и как наименьшую.
        ///
        /// Без наименьшей раскладка сплющивает строку, когда содержимого
        /// больше, чем места: поле ввода превращалось в полоску.</summary>
        public static void Fix(RectTransform rect, int height)
        {
            LayoutElement element = rect.GetComponent<LayoutElement>()
                                    ?? rect.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
        }

        public static void Dock(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
                                Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
