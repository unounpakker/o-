using System;

namespace Cards.Core
{
    /// <summary>
    /// Марка карточки — то, что печатается на карте и читается камерой.
    ///
    ///   ┌─────┬─────┬─────┐
    ///   │ ╲   │зелён│   ╱ │   Углы двухцветные по диагонали, верхние
    ///   ├─────┼─────┼─────┤   отражены по вертикали относительно нижних.
    ///   │зелён│чип  │зелён│
    ///   ├─────┼─────┼─────┤   Крестовина всегда зелёная — она одинакова
    ///   │ ╱   │зелён│   ╲ │   на любой марке и служит опорой для глаза.
    ///   └─────┴─────┴─────┘
    ///
    /// В середине — такая же марка, только уменьшенная и отражённая. Так
    /// повторяется Depth раз, а в самой глубине — цвет игрока, единственное,
    /// что на марке меняется.
    ///
    /// Угол описывается тем, в какой из четырёх половинок клетки лежит
    /// внешний цвет. Из этого сами собой выводятся и направление разреза, и
    /// порядок цветов, поэтому отражения считаются честно и без путаницы.
    /// </summary>
    public static class ChipMark
    {
        public const int Grid = 3;

        /// <summary>Сколько вложенных марок до цвета игрока.</summary>
        public const int Depth = 2;

        /// <summary>Крестовина — верх, право, низ, лево.</summary>
        public const int Cross = Chip.Green;

        // Половинки клетки, в которых может лежать внешний цвет.
        public const int TopLeft = 0, TopRight = 1, BottomRight = 2, BottomLeft = 3;

        public readonly struct Corner
        {
            public readonly int Row, Col;
            public readonly int Outer, Inner;

            /// <summary>В какой половинке клетки лежит внешний цвет.</summary>
            public readonly int OuterHalf;

            public Corner(int row, int col, int outer, int inner, int outerHalf)
            {
                Row = row; Col = col; Outer = outer; Inner = inner; OuterHalf = outerHalf;
            }

            /// <summary>true — разрез «╱», false — «╲».</summary>
            public bool Slash => OuterHalf == TopLeft || OuterHalf == BottomRight;

            /// <summary>Ложится ли внешний цвет на верхнюю половинку.</summary>
            public bool OuterFirst => OuterHalf == TopLeft || OuterHalf == TopRight;
        }

        /// <summary>Внешнее кольцо марки — оно уже утверждено.</summary>
        public static readonly Corner[] Corners =
        {
            new Corner(0, 0, Chip.Red,    Chip.Yellow, BottomLeft),
            new Corner(0, 2, Chip.Yellow, Chip.Blue,   TopLeft),
            new Corner(2, 2, Chip.Blue,   Chip.Purple, TopRight),
            new Corner(2, 0, Chip.Purple, Chip.Red,    BottomRight),
        };

        /// <summary>
        /// Вложенная марка повёрнута на 180° — то есть отражена сразу по
        /// вертикали и по горизонтали.
        ///
        /// Остальные развороты (без отражения, только по горизонтали, только
        /// по вертикали, по диагонали) были отвергнуты глазами.
        /// </summary>
        public const int CentreMirror = 3;

        public static bool IsCorner(int row, int col) => row != 1 && col != 1;
        public static bool IsCentre(int row, int col) => row == 1 && col == 1;

        /// <summary>Угол в этой клетке на этом уровне вложения.</summary>
        public static Corner CornerAt(int row, int col, int level)
        {
            int mode = level == 0 ? 0 : CentreMirror;
            MapCell(row, col, mode, out int fromRow, out int fromCol);

            foreach (Corner corner in Corners)
                if (corner.Row == fromRow && corner.Col == fromCol)
                    return new Corner(row, col, corner.Outer, corner.Inner,
                                      MapHalf(corner.OuterHalf, mode));

            throw new ArgumentException("это не угол");
        }

        /// <summary>Откуда взять угол. Все отражения обратимы сами себе,
        /// поэтому одно и то же отображение годится в обе стороны.</summary>
        static void MapCell(int row, int col, int mode, out int fromRow, out int fromCol)
        {
            if (mode == 3)                       // поворот на 180°
            {
                fromRow = Grid - 1 - row;
                fromCol = Grid - 1 - col;
                return;
            }
            fromRow = row;
            fromCol = col;
        }

        /// <summary>Куда переезжает половинка с внешним цветом.</summary>
        static int MapHalf(int half, int mode)
        {
            if (mode != 3) return half;

            // Поворот на 180°: каждая половинка уезжает в противоположную.
            return half == TopLeft ? BottomRight
                 : half == BottomRight ? TopLeft
                 : half == TopRight ? BottomLeft
                 : TopRight;
        }
    }

    /// <summary>Цвета игроков — то единственное, что на марке меняется.</summary>
    public static class Palette
    {
        public static readonly Rgb[] Colours =
        {
            new Rgb( 59, 130, 246),   // 0 синий
            new Rgb(239,  68,  68),   // 1 красный
            new Rgb( 34, 197,  94),   // 2 зелёный
            new Rgb(234, 179,   8),   // 3 жёлтый
            new Rgb(168,  85, 247),   // 4 фиолетовый
            new Rgb(  6, 182, 212),   // 5 бирюзовый
            new Rgb(249, 115,  22),   // 6 оранжевый
            new Rgb(236,  72, 153),   // 7 розовый
            new Rgb(148, 163, 184),   // 8 серый
            new Rgb(132, 204,  18),   // 9 салатовый
        };

        public static readonly string[] Names =
        {
            "синий", "красный", "зелёный", "жёлтый", "фиолетовый",
            "бирюзовый", "оранжевый", "розовый", "серый", "салатовый",
        };

        public static int Wrap(int index) =>
            ((index % Colours.Length) + Colours.Length) % Colours.Length;

        public static Rgb Get(int index) => Colours[Wrap(index)];
        public static string Name(int index) => Names[Wrap(index)];
    }
}
