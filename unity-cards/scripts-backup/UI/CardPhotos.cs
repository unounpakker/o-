using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Cards.UI
{
    /// <summary>
    /// Фотографии на карточках. Картинка ужимается до маленького JPEG и
    /// уходит по сети всем — иначе её увидел бы только тот, кто вставил.
    ///
    /// Откуда берём файл:
    ///   в редакторе — обычное окно выбора файла;
    ///   в собранной игре — папка Photos рядом с сохранениями, потому что
    ///   системного диалога у Unity без сторонних плагинов просто нет.
    /// </summary>
    public static class CardPhotos
    {
        /// <summary>Сторона картинки после сжатия.</summary>
        public const int Side = 96;

        /// <summary>Больше этого по сети не пустим — транспорт не резиновый.</summary>
        public const int MaxBytes = 8000;

        static readonly Dictionary<int, Texture2D> Loaded = new Dictionary<int, Texture2D>();

        /// <summary>Исходный JPEG — он нужен, чтобы запомнить игрока
        /// в аккаунтах вместе с фотографией.</summary>
        static readonly Dictionary<int, byte[]> Raw = new Dictionary<int, byte[]>();

        public static byte[] Bytes(int seat) =>
            Raw.TryGetValue(seat, out byte[] jpeg) ? jpeg : null;

        /// <summary>Дёргается, когда у какой-то карточки сменилось фото.</summary>
        public static event Action<int> Changed;

        public static Texture2D Get(int seat) =>
            Loaded.TryGetValue(seat, out Texture2D texture) ? texture : null;

        public static Sprite SpriteFor(int seat)
        {
            Texture2D texture = Get(seat);
            if (texture == null) return null;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                                 new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Принять фото, пришедшее по сети.</summary>
        public static void Apply(int seat, byte[] jpeg)
        {
            if (jpeg == null || jpeg.Length == 0)
            {
                Loaded.Remove(seat);
                Raw.Remove(seat);
                Changed?.Invoke(seat);
                return;
            }
            Raw[seat] = jpeg;

            var texture = new Texture2D(2, 2, TextureFormat.RGB24, true);
            if (!texture.LoadImage(jpeg))
            {
                UnityEngine.Object.Destroy(texture);
                return;
            }
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.Apply(true);

            if (Loaded.TryGetValue(seat, out Texture2D old) && old != null)
                UnityEngine.Object.Destroy(old);
            Loaded[seat] = texture;
            Changed?.Invoke(seat);
        }

        public static void Clear()
        {
            foreach (Texture2D texture in Loaded.Values)
                if (texture != null) UnityEngine.Object.Destroy(texture);
            Loaded.Clear();
            Raw.Clear();
        }

        // ------------------------------------------------------------- выбор

        /// <summary>Путь к выбранному файлу, или null, если выбор отменён.</summary>
        public static string PickFile()
        {
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel(
                "Фото на карточку", "", "png,jpg,jpeg");
            return string.IsNullOrEmpty(path) ? null : path;
#else
            // В сборке системного диалога нет — берём по кругу из папки Photos.
            string folder = PhotoFolder();
            var files = new List<string>();
            foreach (string mask in new[] { "*.png", "*.jpg", "*.jpeg" })
                files.AddRange(Directory.GetFiles(folder, mask));
            if (files.Count == 0) return null;
            files.Sort();
            _next = (_next + 1) % files.Count;
            return files[_next];
#endif
        }

        static int _next = -1;

        /// <summary>Папка, куда класть фото в собранной игре. Создаётся сама.</summary>
        public static string PhotoFolder()
        {
            string folder = Path.Combine(Application.persistentDataPath, "Photos");
            Directory.CreateDirectory(folder);
            return folder;
        }

        // ------------------------------------------------------------ сжатие

        /// <summary>Файл -> маленький JPEG, готовый к отправке. null при неудаче.</summary>
        public static byte[] Prepare(string path)
        {
            byte[] raw;
            try { raw = File.ReadAllBytes(path); }
            catch (Exception error) { Debug.LogWarning("[Фото] " + error.Message); return null; }

            var source = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!source.LoadImage(raw))
            {
                UnityEngine.Object.Destroy(source);
                Debug.LogWarning("[Фото] не похоже на картинку: " + path);
                return null;
            }

            Texture2D square = CropToSquare(source, Side);
            UnityEngine.Object.Destroy(source);

            // Ужимаем, пока не влезет: качество, потом размер.
            foreach (int quality in new[] { 70, 45, 25 })
            {
                byte[] jpeg = square.EncodeToJPG(quality);
                if (jpeg.Length <= MaxBytes)
                {
                    UnityEngine.Object.Destroy(square);
                    return jpeg;
                }
            }

            Texture2D smaller = CropToSquare(square, Side / 2);
            UnityEngine.Object.Destroy(square);
            byte[] last = smaller.EncodeToJPG(35);
            UnityEngine.Object.Destroy(smaller);
            return last.Length <= MaxBytes ? last : null;
        }

        /// <summary>Обрезает по центру в квадрат и уменьшает до side.</summary>
        static Texture2D CropToSquare(Texture2D source, int side)
        {
            int edge = Mathf.Min(source.width, source.height);
            int left = (source.width - edge) / 2;
            int bottom = (source.height - edge) / 2;

            var result = new Texture2D(side, side, TextureFormat.RGB24, false);
            var pixels = new Color[side * side];
            for (int y = 0; y < side; y++)
            {
                float v = (bottom + (y + 0.5f) * edge / side) / source.height;
                for (int x = 0; x < side; x++)
                {
                    float u = (left + (x + 0.5f) * edge / side) / source.width;
                    pixels[y * side + x] = source.GetPixelBilinear(u, v);
                }
            }
            result.SetPixels(pixels);
            result.Apply();
            return result;
        }
    }
}
