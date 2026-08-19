using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Cards.Core;

namespace Cards.Gui
{
    /// <summary>
    /// Рисует марку карточки: зелёная крестовина, углы по диагонали, а в
    /// середине — такая же марка поменьше и перевёрнутая. В самой глубине
    /// стоит цвет игрока.
    /// </summary>
    public static class ChipView
    {
        /// <summary>Во сколько раз шов вокруг середины тоньше внешних.
        /// 1 — такой же, 4 — вчетверо тоньше.</summary>
        public static int CentreSeamPart = 2;

        /// <summary>Во сколько раз шов вокруг самой глубины — вокруг цвета
        /// игрока — шире, чем шов вокруг остальных середин.</summary>
        public static int DeepSeamScale = 2;

        /// <param name="colour">цвет игрока — индекс в Palette</param>
        /// <param name="side">сторона картинки в пикселях</param>
        /// <param name="seam">толщина чёрных швов</param>
        public static Bitmap Draw(int colour, int side = 90, int seam = 3)
        {
            if (side < 24) side = 24;
            var image = new Bitmap(side, side);

            using var canvas = Graphics.FromImage(image);
            canvas.SmoothingMode = SmoothingMode.None;     // диагонали без мыла
            canvas.Clear(Color.Black);

            Paint(canvas, new Rectangle(0, 0, side, side), 0, colour, seam);
            return image;
        }

        /// <summary>Один уровень марки. Дойдя до глубины — заливает цветом игрока.</summary>
        static void Paint(Graphics canvas, Rectangle area, int level, int colour, int seam)
        {
            if (level >= ChipMark.Depth)
            {
                using var brush = new SolidBrush(Tint(Palette.Get(colour)));
                canvas.FillRectangle(brush, area);
                return;
            }

            int grid = ChipMark.Grid;
            int cell = (area.Width - (grid + 1) * seam) / grid;
            if (cell < 2)
            {
                // Уже так мелко, что швы не нарисовать — заливаем цветом игрока,
                // чтобы вместо каши была видна хотя бы принадлежность карточки.
                using var brush = new SolidBrush(Tint(Palette.Get(colour)));
                canvas.FillRectangle(brush, area);
                return;
            }

            // Сначала всё кольцо, а середину — последней. Она заходит на
            // соседей, и если рисовать её в общем порядке, правая и нижняя
            // стороны затирались бы следующими клетками.
            Rectangle centre = Rectangle.Empty;

            for (int row = 0; row < grid; row++)
            {
                for (int col = 0; col < grid; col++)
                {
                    int x = area.X + seam + col * (cell + seam);
                    int y = area.Y + seam + row * (cell + seam);
                    var box = new Rectangle(x, y, cell, cell);

                    if (ChipMark.IsCentre(row, col)) { centre = box; continue; }

                    if (!ChipMark.IsCorner(row, col))
                    {
                        // Крестовина. Одинаково зелёная на любой марке.
                        using var green = new SolidBrush(Tint(Chip.ColorOf(ChipMark.Cross)));
                        canvas.FillRectangle(green, box);
                        continue;
                    }

                    PaintCorner(canvas, box, ChipMark.CornerAt(row, col, level));
                }
            }

            if (centre.IsEmpty) return;

            // Середина — та же марка, уменьшенная и отражённая. Шов вокруг неё
            // тоньше внешних, но видимый: так середина не сливается с
            // крестовиной, но и не выглядит отдельной наклейкой.
            int thin = Math.Max(1, seam / Math.Max(1, CentreSeamPart));

            // Вокруг самой глубины — цвета игрока — шов шире, чем вокруг
            // остальных середин: цвет должен читаться как отдельное пятно.
            int gap = level + 1 >= ChipMark.Depth ? thin * DeepSeamScale : thin;

            int inflate = Math.Max(0, seam - gap);
            Rectangle target = Rectangle.Inflate(centre, inflate, inflate);

            Paint(canvas, target, level + 1, colour, thin);
        }

        /// <summary>Угол делится по диагонали на два цвета.</summary>
        static void PaintCorner(Graphics canvas, Rectangle box, ChipMark.Corner corner)
        {
            int x = box.X, y = box.Y, size = box.Width;

            Point[] first, second;
            if (corner.Slash)
            {
                // ╱ — внешний цвет сверху слева
                first = new[] { new Point(x, y), new Point(x + size, y), new Point(x, y + size) };
                second = new[] { new Point(x + size, y), new Point(x + size, y + size), new Point(x, y + size) };
            }
            else
            {
                // ╲ — внешний цвет сверху справа
                first = new[] { new Point(x, y), new Point(x + size, y), new Point(x + size, y + size) };
                second = new[] { new Point(x, y), new Point(x, y + size), new Point(x + size, y + size) };
            }

            // Внешний цвет смотрит наружу марки — правило из chip.py.
            Color one = Tint(Chip.ColorOf(corner.OuterFirst ? corner.Outer : corner.Inner));
            Color two = Tint(Chip.ColorOf(corner.OuterFirst ? corner.Inner : corner.Outer));

            using var brushOne = new SolidBrush(one);
            using var brushTwo = new SolidBrush(two);
            canvas.FillPolygon(brushOne, first);
            canvas.FillPolygon(brushTwo, second);
        }

        static Color Tint(Rgb colour) => Color.FromArgb(colour.R, colour.G, colour.B);
    }
}
