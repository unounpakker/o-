using System;
using UnityEngine;
using UnityEngine.UI;
using Cards.Core;

namespace Cards.ChipTools
{
    /// <summary>
    /// Чтение марки с камеры. Игрок подносит карточку так, чтобы марка попала
    /// в рамку на экране.
    ///
    /// Марка несёт один изменяемый признак — цвет игрока в самой середине.
    /// Его и читаем: щупаем середину рамки и берём ближайший цвет палитры.
    /// Опознать карточку однозначно помогает серийный номер, а марка нужна,
    /// чтобы быстро понять, чья она.
    ///
    /// Почему рамка, а не автопоиск: найти произвольно повёрнутый
    /// четырёхугольник в кадре — это контуры и гомография, то есть OpenCV.
    /// Рамка даёт рабочее чтение без внешних зависимостей.
    /// </summary>
    public class ChipScanner : MonoBehaviour
    {
        [Header("Куда показывать картинку с камеры")]
        public RawImage preview;

        [Header("Рамка прицела, доля от меньшей стороны кадра")]
        [Range(0.2f, 0.95f)] public float frame = 0.6f;

        [Header("Сколько раз подряд должен совпасть цвет")]
        public int confirmations = 3;

        [Header("Пауза между чтениями, сек")]
        public float interval = 0.15f;

        /// <summary>Сработает, когда цвет прочитан уверенно.</summary>
        public event Action<int> ColourRecognized;

        WebCamTexture _camera;
        float _nextRead;
        int _candidate = -1;
        int _streak;

        public bool IsRunning => _camera != null && _camera.isPlaying;

        public void StartCamera(string deviceName = null)
        {
            if (WebCamTexture.devices.Length == 0)
            {
                Debug.LogWarning("[ChipScanner] камер не найдено");
                return;
            }
            string device = deviceName ?? WebCamTexture.devices[0].name;
            _camera = new WebCamTexture(device, 1280, 720, 30);
            _camera.Play();
            if (preview != null) preview.texture = _camera;
        }

        public void StopCamera()
        {
            if (_camera == null) return;
            _camera.Stop();
            if (preview != null) preview.texture = null;
            _camera = null;
            _streak = 0;
        }

        void OnDisable() => StopCamera();

        void Update()
        {
            if (!IsRunning || Time.time < _nextRead) return;
            if (_camera.width < 64) return;          // камера ещё не прогрелась
            _nextRead = Time.time + interval;

            int colour = ReadCentre();
            if (colour < 0) { _streak = 0; return; }

            if (colour == _candidate) _streak++;
            else { _candidate = colour; _streak = 1; }

            if (_streak >= confirmations)
            {
                _streak = 0;
                ColourRecognized?.Invoke(colour);
            }
        }

        /// <summary>Цвет из самой середины прицельной рамки, или -1.</summary>
        int ReadCentre()
        {
            int width = _camera.width, height = _camera.height;
            int side = Mathf.RoundToInt(Mathf.Min(width, height) * frame);

            // Цвет игрока занимает примерно девятую часть марки по стороне,
            // поэтому щупаем маленькое пятно ровно в середине.
            int patch = Mathf.Max(1, side / 14);
            int centreX = width / 2, centreY = height / 2;

            long r = 0, g = 0, b = 0;
            int taken = 0;
            for (int y = centreY - patch; y <= centreY + patch; y += 2)
            {
                if (y < 0 || y >= height) continue;
                for (int x = centreX - patch; x <= centreX + patch; x += 2)
                {
                    if (x < 0 || x >= width) continue;
                    Color pixel = _camera.GetPixel(x, y);
                    r += (long)(pixel.r * 255f);
                    g += (long)(pixel.g * 255f);
                    b += (long)(pixel.b * 255f);
                    taken++;
                }
            }
            if (taken == 0) return -1;

            var sample = new Rgb((byte)(r / taken), (byte)(g / taken), (byte)(b / taken));
            return Nearest(sample);
        }

        /// <summary>Ближайший цвет игрока. -1, если ни на что не похоже.</summary>
        static int Nearest(Rgb sample)
        {
            int max = Mathf.Max(sample.R, Mathf.Max(sample.G, sample.B));
            if (max < 24) return -1;                    // почти чёрное — это шов
            float scale = 255f / max;
            float sr = sample.R * scale, sg = sample.G * scale, sb = sample.B * scale;

            int best = -1;
            float bestGap = float.MaxValue;
            for (int i = 0; i < Palette.Colours.Length; i++)
            {
                Rgb one = Palette.Colours[i];
                float gap = (sr - one.R) * (sr - one.R)
                          + (sg - one.G) * (sg - one.G)
                          + (sb - one.B) * (sb - one.B);
                if (gap < bestGap) { bestGap = gap; best = i; }
            }
            return bestGap <= 3f * 80f * 80f ? best : -1;
        }
    }
}
