using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Cards.Core;
using Cards.ChipTools;
using Cards.Net;

namespace Cards.UI
{
    /// <summary>
    /// Рисует карточки картинками — те самые, что печатают и кладут на стол.
    ///
    /// Собирается обычный интерфейс на отдельном слое, снимается своей
    /// камерой в текстуру и сохраняется в PNG. Так на карточке получается
    /// живой текст, а не попиксельная самоделка.
    /// </summary>
    public static class CardPrinter
    {
        /// <summary>Размер картинки. Пропорции обычной игральной карты.</summary>
        public const int Width = 660;
        public const int Height = 1040;

        /// <summary>Слой, на котором собирается карточка. Игровая камера его
        /// не видит, наша — только его: на снимок не попадёт ничего лишнего.</summary>
        const int Layer = 31;

        /// <summary>Нарисовать все карточки. Возвращает папку с картинками.</summary>
        public static string SaveAll(IReadOnlyList<Card> cards)
        {
            string folder = Path.Combine(Application.persistentDataPath, "Карточки");
            Directory.CreateDirectory(folder);

            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            GameObject rig = BuildRig(texture, out Camera camera, out RectTransform sheet);

            try
            {
                foreach (Card card in cards)
                {
                    Fill(sheet, card);
                    Canvas.ForceUpdateCanvases();
                    camera.Render();

                    RenderTexture was = RenderTexture.active;
                    RenderTexture.active = texture;
                    shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    shot.Apply();
                    RenderTexture.active = was;

                    string name = string.Format("{0:00} {1}.png", card.Seat,
                                                Safe(card.Name));
                    File.WriteAllBytes(Path.Combine(folder, name), shot.EncodeToPNG());
                }
            }
            finally
            {
                Object.Destroy(rig);
                Object.Destroy(shot);
                texture.Release();
                Object.Destroy(texture);
            }
            return folder;
        }

        /// <summary>Камера и холст, на котором собирается одна карточка.</summary>
        static GameObject BuildRig(RenderTexture target, out Camera camera,
                                   out RectTransform sheet)
        {
            var rig = new GameObject("Печать карточек");
            rig.transform.position = new Vector3(0f, -5000f, 0f);   // подальше от стола

            var cameraGo = new GameObject("Камера печати");
            cameraGo.transform.SetParent(rig.transform, false);
            camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.white;
            camera.targetTexture = target;
            camera.enabled = false;                 // снимаем вручную, по кадру

            var canvasGo = new GameObject("Лист", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(rig.transform, false);
            canvasGo.layer = Layer;

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 10f;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            sheet = UiKit.Column(canvasGo.transform, "Карточка", Color.white, 26, 14);
            UiKit.Stretch(sheet);
            Relayer(sheet, Layer);
            return rig;
        }

        /// <summary>Собрать лист под одну карточку.</summary>
        static void Fill(RectTransform sheet, Card card)
        {
            foreach (Transform child in sheet) Object.Destroy(child.gameObject);

            var ink = new Color(0.06f, 0.09f, 0.16f);
            var dim = new Color(0.42f, 0.47f, 0.55f);

            Rgb paint = Palette.Get(card.Colour);
            var tint = new Color(paint.R / 255f, paint.G / 255f, paint.B / 255f);

            // Полоса цвета игрока сверху — карточку видно в стопке с торца.
            RectTransform stripe = UiKit.Box(sheet, "Полоса", tint);
            UiKit.Fix(stripe, 26);

            Text name = UiKit.Label(sheet, card.Name, 54, ink,
                                    TextAnchor.MiddleCenter);
            UiKit.Fix((RectTransform)name.transform, 76);

            // Первая марка: чип. Он же номер места за столом.
            RectTransform markBox = UiKit.Box(sheet, "Марка", Color.white);
            UiKit.Fix(markBox, 420);
            var mark = new GameObject("Знак", typeof(RectTransform), typeof(Image));
            mark.transform.SetParent(markBox, false);
            var markRect = (RectTransform)mark.transform;
            markRect.anchorMin = new Vector2(0.5f, 0.5f);
            markRect.anchorMax = new Vector2(0.5f, 0.5f);
            markRect.sizeDelta = new Vector2(400, 400);
            mark.GetComponent<Image>().sprite = MarkTexture.BuildSprite(card.Colour, 512, 10);

            UiKit.Label(sheet, "чип " + card.Seat, 30, dim, TextAnchor.MiddleCenter);

            // Вторая марка: серийный номер, без нулей в начале.
            Text serial = UiKit.Label(sheet, Serial.Format(card.Serial),
                                      40, ink, TextAnchor.MiddleCenter);
            UiKit.Fix((RectTransform)serial.transform, 60);

            Sprite photo = CardPhotos.SpriteFor(card.Seat);
            if (photo != null)
            {
                RectTransform box = UiKit.Box(sheet, "Фото", Color.white);
                UiKit.Fix(box, 240);
                var image = new GameObject("Снимок", typeof(RectTransform), typeof(Image));
                image.transform.SetParent(box, false);
                var rect = (RectTransform)image.transform;
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(220, 220);
                Image drawn = image.GetComponent<Image>();
                drawn.sprite = photo;
                drawn.preserveAspect = true;
            }

            Relayer(sheet, Layer);
        }

        /// <summary>Перевести всё собранное на слой печати — иначе камера
        /// снимет пустоту, а игрок увидит карточку поверх стола.</summary>
        static void Relayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root) Relayer(child, layer);
        }

        /// <summary>Имя файла без того, что файловая система не терпит.</summary>
        static string Safe(string name)
        {
            if (string.IsNullOrEmpty(name)) return "карточка";
            foreach (char bad in Path.GetInvalidFileNameChars())
                name = name.Replace(bad, ' ');
            return name.Trim();
        }
    }
}
