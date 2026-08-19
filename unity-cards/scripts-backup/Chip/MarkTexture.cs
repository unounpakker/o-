using UnityEngine;
using Cards.Core;

namespace Cards.ChipTools
{
    /// <summary>
    /// Рисует марку карточки текстурой — тот же вид, что в настольной версии:
    /// зелёная крестовина, углы по диагонали, в середине такая же марка
    /// поменьше и перевёрнутая, а в самой глубине цвет игрока.
    ///
    /// Раскладку берём из Cards.Core.ChipMark, здесь только рисование.
    /// </summary>
    public static class MarkTexture
    {
        /// <summary>Во сколько раз шов вокруг середины тоньше внешних.</summary>
        public const int CentreSeamPart = 2;

        /// <summary>Во сколько раз шов вокруг цвета игрока шире предыдущего.</summary>
        public const int DeepSeamScale = 2;

        public static Texture2D Build(int colour, int side = 128, int seam = 4)
        {
            if (side < 24) side = 24;

            var texture = new Texture2D(side, side, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[side * side];
            var black = new Color32(0, 0, 0, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = black;

            Paint(pixels, side, new RectInt(0, 0, side, side), 0, colour, seam);

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        public static Sprite BuildSprite(int colour, int side = 128, int seam = 4)
        {
            Texture2D texture = Build(colour, side, seam);
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                                 new Vector2(0.5f, 0.5f), 100f);
        }

        static void Paint(Color32[] pixels, int width, RectInt area, int level,
                          int colour, int seam)
        {
            if (level >= ChipMark.Depth) { Fill(pixels, width, area, Tint(Palette.Get(colour))); return; }

            int grid = ChipMark.Grid;
            int cell = (area.width - (grid + 1) * seam) / grid;
            if (cell < 2) { Fill(pixels, width, area, Tint(Palette.Get(colour))); return; }

            // Середину рисуем последней: она заходит на соседей, и в общем
            // порядке правую с нижней стороной затирали бы следующие клетки.
            var centre = new RectInt(0, 0, 0, 0);

            for (int row = 0; row < grid; row++)
            {
                for (int col = 0; col < grid; col++)
                {
                    int x = area.x + seam + col * (cell + seam);

                    // Строка 0 — верхняя, а у текстуры ось Y растёт вверх.
                    // Без этого разворота вся марка встаёт зеркально по
                    // вертикали: углы режутся не в ту сторону.
                    int y = area.y + area.height - seam - cell - row * (cell + seam);
                    var box = new RectInt(x, y, cell, cell);

                    if (ChipMark.IsCentre(row, col)) { centre = box; continue; }

                    if (!ChipMark.IsCorner(row, col))
                    {
                        Fill(pixels, width, box, Tint(Chip.ColorOf(ChipMark.Cross)));
                        continue;
                    }
                    Corner(pixels, width, box, ChipMark.CornerAt(row, col, level));
                }
            }

            if (centre.width == 0) return;

            int thin = Mathf.Max(1, seam / CentreSeamPart);
            int gap = level + 1 >= ChipMark.Depth ? thin * DeepSeamScale : thin;
            int grow = Mathf.Max(0, seam - gap);

            var target = new RectInt(centre.x - grow, centre.y - grow,
                                     centre.width + grow * 2, centre.height + grow * 2);
            Paint(pixels, width, target, level + 1, colour, thin);
        }

        /// <summary>Угол делится по диагонали на два цвета.</summary>
        static void Corner(Color32[] pixels, int width, RectInt box, ChipMark.Corner corner)
        {
            Color32 outer = Tint(Chip.ColorOf(corner.Outer));
            Color32 inner = Tint(Chip.ColorOf(corner.Inner));
            Color32 first = corner.OuterFirst ? outer : inner;
            Color32 second = corner.OuterFirst ? inner : outer;

            for (int y = 0; y < box.height; y++)
            {
                for (int x = 0; x < box.width; x++)
                {
                    // локальные координаты считаем сверху вниз, как в ядре,
                    // а у текстуры начало координат снизу
                    int u = x, v = box.height - 1 - y;
                    bool inFirst = corner.Slash ? u + v <= box.width - 1 : u >= v;
                    Put(pixels, width, box.x + x, box.y + y, inFirst ? first : second);
                }
            }
        }

        static void Fill(Color32[] pixels, int width, RectInt box, Color32 colour)
        {
            for (int y = 0; y < box.height; y++)
                for (int x = 0; x < box.width; x++)
                    Put(pixels, width, box.x + x, box.y + y, colour);
        }

        static void Put(Color32[] pixels, int width, int x, int y, Color32 colour)
        {
            if (x < 0 || y < 0 || x >= width) return;
            int at = y * width + x;
            if (at < 0 || at >= pixels.Length) return;
            pixels[at] = colour;
        }

        static Color32 Tint(Rgb colour) => new Color32(colour.R, colour.G, colour.B, 255);
    }
}
