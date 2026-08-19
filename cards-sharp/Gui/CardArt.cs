using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using Cards.Core;

namespace Cards.Gui
{
    /// <summary>
    /// Рисует карточку целиком — то, что печатается и кладётся на стол.
    ///
    /// Пропорции банковской карты: 85.6 × 54 мм. При ширине 1010 точек это
    /// ровно 300 точек на дюйм, то есть можно печатать как есть.
    /// </summary>
    public static class CardArt
    {
        /// <summary>Ширина в точках для печати 300 dpi.</summary>
        public const int PrintWidth = 1010;

        public static Bitmap Draw(Card card, int width = PrintWidth)
        {
            if (width < 200) width = 200;
            int height = (int)Math.Round(width * 54.0 / 85.6);

            var image = new Bitmap(width, height);
            using var canvas = Graphics.FromImage(image);
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;

            Color accent = Tint(Palette.Get(card.Colour));
            int pad = width / 24;

            // подложка и цветная полоса сверху — по ней карточку видно издалека
            using (var back = new SolidBrush(Color.FromArgb(17, 24, 39)))
                canvas.FillRectangle(back, 0, 0, width, height);
            using (var stripe = new SolidBrush(accent))
                canvas.FillRectangle(stripe, 0, 0, width, height / 9);

            // Правый край занимают марка сверху и фото снизу, левый — имя
            // сверху и серийный номер внизу. Так ничего не налезает друг на
            // друга даже с длинным именем.
            int header = height / 9;
            int markSide = (int)(height * 0.42);
            int photoSide = height / 3;
            int rightEdge = width - pad - Math.Max(markSide, photoSide);
            int textRoom = rightEdge - pad * 2;

            using (Bitmap mark = ChipView.Draw(card.Colour, markSide, Math.Max(2, markSide / 40)))
                canvas.DrawImage(mark, width - pad - markSide, header + pad, markSide, markSide);

            using (var nameFont = Fit(canvas, card.Name, textRoom, height / 6f))
            using (var ink = new SolidBrush(Color.White))
                canvas.DrawString(card.Name, nameFont, ink, pad, header + pad);

            using (var small = new Font("Segoe UI", height / 26f, FontStyle.Regular,
                                        GraphicsUnit.Pixel))
            using (var dim = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                canvas.DrawString("чип " + card.Chip + " · " + Palette.Name(card.Colour),
                                  small, dim, pad, header + pad + height / 5);
                canvas.DrawString("серийный номер", small, dim, pad, height - pad - height / 4);
            }

            // Номер моноширинным: его диктуют вслух и набирают руками.
            using (var serialFont = Fit(canvas, card.SerialText, textRoom, height / 11f, "Consolas"))
            using (var bright = new SolidBrush(Color.FromArgb(226, 232, 240)))
                canvas.DrawString(card.SerialText, serialFont, bright,
                                  pad, height - pad - height / 7);

            if (card.Photo != null && card.Photo.Length > 0)
            {
                var box = new Rectangle(width - pad - photoSide, height - pad - photoSide,
                                        photoSide, photoSide);
                try
                {
                    using var stream = new MemoryStream(card.Photo);
                    using Image photo = Image.FromStream(stream);
                    canvas.DrawImage(photo, box);
                    using var frame = new Pen(accent, Math.Max(2f, width / 300f));
                    canvas.DrawRectangle(frame, box);
                }
                catch { /* не картинка — просто не рисуем */ }
            }

            return image;
        }

        /// <summary>Подбирает размер шрифта, чтобы строка влезла по ширине.</summary>
        static Font Fit(Graphics canvas, string text, int room, float start,
                        string family = "Segoe UI")
        {
            float size = start;
            while (size > 9f)
            {
                var font = new Font(family, size, FontStyle.Bold, GraphicsUnit.Pixel);
                if (canvas.MeasureString(text, font).Width <= room) return font;
                font.Dispose();
                size -= 1f;
            }
            return new Font(family, 9f, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        /// <summary>Сохраняет все карточки партии в папку. Возвращает путь.</summary>
        public static string SaveAll(Game game, string folder = null)
        {
            folder ??= System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Karto4ki");
            Directory.CreateDirectory(folder);

            foreach (Card card in game.Cards)
            {
                using Bitmap art = Draw(card);
                string safe = Safe(card.Name);
                art.Save(System.IO.Path.Combine(folder, card.Seat + "-" + safe + ".png"),
                         ImageFormat.Png);
            }
            return folder;
        }

        /// <summary>Имя годное для файла: в названии карточки бывает что угодно.</summary>
        static string Safe(string name)
        {
            var clean = new System.Text.StringBuilder();
            foreach (char symbol in name.Trim())
                clean.Append(Array.IndexOf(System.IO.Path.GetInvalidFileNameChars(), symbol) >= 0
                    ? '_' : symbol);
            string result = clean.ToString();
            return result.Length == 0 ? "card" : result;
        }

        static Color Tint(Rgb colour) => Color.FromArgb(colour.R, colour.G, colour.B);
    }
}
