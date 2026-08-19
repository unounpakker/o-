using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Cards.UI
{
    /// <summary>
    /// Выбор из списка — вместо UnityEngine.UI.Dropdown.
    ///
    /// Родной Dropdown раскрывает список по своим правилам: он считает его
    /// размер и место по шаблону, и в панелях, собранных кодом, список уезжал
    /// вбок на весь экран, а надпись оставалась пустой. Здесь список рисуется
    /// сам: он всегда под кнопкой, шириной с неё и ровно на столько строк,
    /// сколько в нём есть.
    /// </summary>
    public class Picker : MonoBehaviour
    {
        /// <summary>Что можно выбрать.</summary>
        public readonly List<string> Options = new List<string>();

        /// <summary>Какой пункт выбран сейчас.</summary>
        public int value { get; private set; }

        /// <summary>Дёргается при выборе человеком, но не при подстановке.</summary>
        public event Action<int> Changed;

        /// <summary>Выбранная строка, или пусто, если выбирать нечего.</summary>
        public string Selected =>
            value >= 0 && value < Options.Count ? Options[value] : "";

        Text _caption;
        RectTransform _list;      // раскрытый список, пока он открыт
        GameObject _blocker;      // подложка, гасящая список по клику мимо

        const int Line = 34;      // высота строки списка
        const int MostLines = 9;  // дальше список прокручивается

        public static Picker Build(Transform parent, int width)
        {
            RectTransform box = UiKit.Box(parent, "Выбор", UiKit.Sunken);
            var picker = box.gameObject.AddComponent<Picker>();

            Text caption = UiKit.Label(box, "—", 16, UiKit.Ink, TextAnchor.MiddleLeft);
            var rect = (RectTransform)caption.transform;
            UiKit.Stretch(rect);
            rect.offsetMin = new Vector2(10, 2);
            rect.offsetMax = new Vector2(-24, -2);
            // Длинную строку ужимаем: «— на усмотрение суда —» разъезжалось
            // на две строчки и вылезало за края.
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 9;
            caption.resizeTextMaxSize = 16;
            picker._caption = caption;

            Text arrow = UiKit.Label(box, "▾", 16, UiKit.Dim, TextAnchor.MiddleRight);
            var arrowRect = (RectTransform)arrow.transform;
            UiKit.Stretch(arrowRect);
            arrowRect.offsetMax = new Vector2(-8, -2);

            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box.GetComponent<Image>();
            button.onClick.AddListener(picker.Toggle);

            var element = box.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.minWidth = width;
            UiKit.Fix(box, 40);
            return picker;
        }

        // ------------------------------------------------------------ список

        public void ClearOptions()
        {
            Options.Clear();
            Close();
            RefreshShownValue();
        }

        public void AddOptions(List<string> more)
        {
            Options.AddRange(more);
            if (value >= Options.Count) value = Options.Count > 0 ? 0 : -1;
            if (value < 0 && Options.Count > 0) value = 0;
            RefreshShownValue();
        }

        /// <summary>Подставить выбор молча — событие не дёргается.</summary>
        public void SetValueWithoutNotify(int pick)
        {
            value = Options.Count == 0 ? -1 : Mathf.Clamp(pick, 0, Options.Count - 1);
            RefreshShownValue();
        }

        public void RefreshShownValue()
        {
            if (_caption == null) return;
            _caption.text = Options.Count == 0 ? "—" : Selected;
        }

        void Choose(int pick)
        {
            SetValueWithoutNotify(pick);
            Close();
            Changed?.Invoke(value);
        }

        void Toggle()
        {
            if (_list != null) { Close(); return; }
            if (Options.Count == 0) return;
            Open();
        }

        /// <summary>
        /// Раскрыть список.
        ///
        /// Кладём его в корень холста: панели прокручиваются и обрезают всё,
        /// что вылезло за край, а список обрезать нельзя.
        /// </summary>
        void Open()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            RectTransform root = (RectTransform)canvas.rootCanvas.transform;

            // Подложка во весь экран: клик мимо списка закрывает его.
            _blocker = new GameObject("Гасилка", typeof(RectTransform), typeof(Image),
                                      typeof(Button));
            _blocker.transform.SetParent(root, false);
            var blockerRect = (RectTransform)_blocker.transform;
            UiKit.Stretch(blockerRect);
            _blocker.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            _blocker.GetComponent<Button>().onClick.AddListener(Close);

            // Не Column: раскладка колонки подмяла бы под себя окно прокрутки.
            RectTransform column = UiKit.Box(root, "Список", UiKit.Panel);
            _list = column;

            int shown = Mathf.Min(Options.Count, MostLines);
            var self = (RectTransform)transform;
            Rect area = Area(self, root);

            // Список шире кнопки: имена и названия в неё не влезают, а
            // обрезанную строку выбирать наугад — то ещё удовольствие.
            column.anchorMin = column.anchorMax = new Vector2(0.5f, 0.5f);
            column.pivot = new Vector2(0f, 1f);
            column.sizeDelta = new Vector2(Mathf.Max(area.width, 320f), shown * Line + 10);

            // Обычно список падает вниз, но у нижнего края экрана — вверх,
            // иначе он уедет за пределы окна.
            float below = area.yMin - column.sizeDelta.y;
            float top = below < -root.rect.height / 2f
                ? area.yMax + column.sizeDelta.y
                : area.yMin;
            column.anchoredPosition = new Vector2(area.xMin, top);

            var scroll = column.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = UiKit.Box(column, "Окно", Color.clear);
            UiKit.Stretch(viewport);
            viewport.offsetMin = new Vector2(4, 4);
            viewport.offsetMax = new Vector2(-4, -4);
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = UiKit.Column(viewport, "Строки", Color.clear, 0, 2);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);

            // Ширина — ровно по окну списка. Без этого у колонки оставался
            // размер по умолчанию, строки вылезали за края и маска срезала у
            // них начало: «сбережения» читалось как «еня».
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 25f;

            for (int i = 0; i < Options.Count; i++)
            {
                int pick = i;
                Button line = UiKit.Button(content, Options[i],
                    pick == value ? UiKit.Blue : UiKit.Sunken,
                    () => Choose(pick), 15);
                UiKit.Fix((RectTransform)line.transform, Line);
                line.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            }

            // Список поверх всего, включая подложку.
            var over = column.gameObject.AddComponent<Canvas>();
            over.overrideSorting = true;
            over.sortingOrder = 30000;
            column.gameObject.AddComponent<GraphicRaycaster>();
        }

        /// <summary>Место кнопки в координатах холста — туда ляжет список.</summary>
        static Rect Area(RectTransform self, RectTransform root)
        {
            var corners = new Vector3[4];
            self.GetWorldCorners(corners);
            Vector2 low = root.InverseTransformPoint(corners[0]);
            Vector2 high = root.InverseTransformPoint(corners[2]);
            return new Rect(low.x, low.y, high.x - low.x, high.y - low.y);
        }

        public void Close()
        {
            if (_list != null) Destroy(_list.gameObject);
            if (_blocker != null) Destroy(_blocker);
            _list = null;
            _blocker = null;
        }

        void OnDisable() => Close();
        void OnDestroy() => Close();
    }
}
