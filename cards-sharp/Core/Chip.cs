using System;

namespace Cards.Core
{
    /// <summary>Цвет без UnityEngine. В Unity превращается в Color32 одной строкой.</summary>
    public readonly struct Rgb
    {
        public readonly byte R, G, B;
        public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }
        public override string ToString() => string.Format("#{0:X2}{1:X2}{2:X2}", R, G, B);
    }

    /// <summary>Клетка чипа: один цвет, либо два по диагонали (угол).</summary>
    public struct ChipCell
    {
        public int First;    // индекс цвета
        public int Second;   // -1, если клетка одноцветная

        public bool IsPair => Second >= 0;
        public static ChipCell Solid(int color) => new ChipCell { First = color, Second = -1 };
        public static ChipCell Pair(int outer, int inner) =>
            new ChipCell { First = outer, Second = inner };

        /// <summary>Пары сравниваем без учёта порядка: как лёг угол — неважно.</summary>
        public bool SamePair(int a, int b) =>
            IsPair && ((First == a && Second == b) || (First == b && Second == a));
    }

    /// <summary>
    /// Цветной чип карточки — тот же формат, что в chip.py настольной версии,
    /// поэтому один напечатанный лист годится всем трём версиям.
    ///
    ///     ┌─────┬─────┬─────┐
    ///     │ угол│ верх│ угол│   Углы двухцветные по диагонали. Все четыре
    ///     ├─────┼─────┼─────┤   пары разные, поэтому по ним виден поворот.
    ///     │ лево│центр│право│
    ///     ├─────┼─────┼─────┤   Верх/право/низ/лево — данные, центр — контроль.
    ///     │ угол│  низ│ угол│
    ///     └─────┴─────┴─────┘
    ///
    /// Четыре клетки данных дают пятеричное число: 5^4 = 625 разных чипов.
    /// </summary>
    public static class Chip
    {
        public const int Grid = 3;
        public const int Cells = Grid * Grid;
        public const int Base = 5;
        public const int Capacity = Base * Base * Base * Base;   // 625

        // Порядок задаёт цифры 0..4 — менять нельзя, разойдётся с chip.py.
        public static readonly Rgb[] Palette =
        {
            new Rgb(220,  30,  40),   // 0 — красный
            new Rgb(250, 220,  20),   // 1 — жёлтый
            new Rgb( 40, 170,  70),   // 2 — зелёный
            new Rgb(  0, 160, 230),   // 3 — синий
            new Rgb(165,  90, 190),   // 4 — фиолетовый
        };

        public const int Red = 0, Yellow = 1, Green = 2, Blue = 3, Purple = 4;

        public static int Index(int row, int col) => row * Grid + col;

        /// <summary>Углы: клетка -> (внешний цвет, внутренний).</summary>
        public static readonly (int Cell, int Outer, int Inner)[] Corners =
        {
            (Index(0, 0), Red,    Yellow),
            (Index(0, 2), Yellow, Blue),
            (Index(2, 2), Blue,   Purple),
            (Index(2, 0), Purple, Red),
        };

        /// <summary>Клетки данных в порядке разрядов, младший первым.</summary>
        public static readonly int[] DataCells =
        {
            Index(0, 1), Index(1, 2), Index(2, 1), Index(1, 0),
        };

        public static readonly int CheckCell = Index(1, 1);

        static int Checksum(int[] digits)
        {
            int sum = 0;
            foreach (int digit in digits) sum += digit;
            return sum % Base;
        }

        /// <summary>Число -> четыре пятеричные цифры, младшая первой.</summary>
        public static int[] Digits(int value)
        {
            var digits = new int[4];
            for (int i = 0; i < 4; i++) { digits[i] = value % Base; value /= Base; }
            return digits;
        }

        public static ChipCell[] Encode(int value)
        {
            if (value < 0) value = 0;
            if (value >= Capacity) value = Capacity - 1;

            var cells = new ChipCell[Cells];
            foreach (var corner in Corners)
                cells[corner.Cell] = ChipCell.Pair(corner.Outer, corner.Inner);

            int[] digits = Digits(value);
            for (int i = 0; i < DataCells.Length; i++)
                cells[DataCells[i]] = ChipCell.Solid(digits[i]);

            cells[CheckCell] = ChipCell.Solid(Checksum(digits));
            return cells;
        }

        /// <summary>Сетка -> номер. false, если это не наш чип.</summary>
        public static bool TryDecode(ChipCell[] cells, out int value)
        {
            value = -1;
            if (cells == null || cells.Length != Cells) return false;

            ChipCell[] view = (ChipCell[])cells.Clone();
            for (int rotation = 0; rotation < 4; rotation++)
            {
                if (TryReadUpright(view, out value)) return true;
                view = Turn(view);
            }
            value = -1;
            return false;
        }

        /// <summary>Читает сетку, считая, что она уже стоит ровно.</summary>
        public static bool TryReadUpright(ChipCell[] cells, out int value)
        {
            value = -1;
            foreach (var corner in Corners)
                if (!cells[corner.Cell].SamePair(corner.Outer, corner.Inner)) return false;

            var digits = new int[DataCells.Length];
            for (int i = 0; i < DataCells.Length; i++)
            {
                ChipCell cell = cells[DataCells[i]];
                if (cell.IsPair || cell.First < 0 || cell.First >= Base) return false;
                digits[i] = cell.First;
            }

            ChipCell check = cells[CheckCell];
            if (check.IsPair || check.First != Checksum(digits)) return false;

            int result = 0;
            for (int i = DataCells.Length - 1; i >= 0; i--) result = result * Base + digits[i];
            value = result;
            return true;
        }

        /// <summary>Поворот сетки на 90° по часовой стрелке.</summary>
        public static ChipCell[] Turn(ChipCell[] cells)
        {
            var result = new ChipCell[Cells];
            for (int row = 0; row < Grid; row++)
                for (int col = 0; col < Grid; col++)
                    result[Index(row, col)] = cells[Index(Grid - 1 - col, row)];
            return result;
        }

        /// <summary>Ближайший цвет чипа. -1, если ни на что не похоже.</summary>
        public static int NearestColor(Rgb sample)
        {
            // Нормируем яркость: под лампой всё темнее, но пропорции держатся.
            int max = Math.Max(sample.R, Math.Max(sample.G, sample.B));
            if (max < 24) return -1;                        // почти чёрное — это шов
            double scale = 255.0 / max;
            double r = sample.R * scale, g = sample.G * scale, b = sample.B * scale;

            int best = -1;
            double bestGap = double.MaxValue;
            for (int i = 0; i < Palette.Length; i++)
            {
                Rgb reference = Palette[i];
                double gap = (r - reference.R) * (r - reference.R)
                           + (g - reference.G) * (g - reference.G)
                           + (b - reference.B) * (b - reference.B);
                if (gap < bestGap) { bestGap = gap; best = i; }
            }
            // 90 единиц на канал — запас на дешёвую камеру и косой свет
            return bestGap <= 3.0 * 90 * 90 ? best : -1;
        }

        public static Rgb ColorOf(int index) =>
            Palette[index < 0 ? 0 : index >= Palette.Length ? Palette.Length - 1 : index];
    }
}
