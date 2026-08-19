namespace Cards.Core
{
    /// <summary>
    /// Раздача земли на старте.
    ///
    /// Каждому даётся надел 3×3 — девять клеток — и стоит он у своего края
    /// стола, чтобы соседи не толкались и было куда расти внутрь поля.
    /// Ни одной ссылки на движок: те же числа считает и Unity.
    /// </summary>
    public static class Land
    {
        /// <summary>Сторона стартового надела в клетках.</summary>
        public const int StartSide = 3;

        /// <summary>Сколько клеток в стартовом наделе.</summary>
        public const int StartPlots = StartSide * StartSide;

        /// <summary>
        /// Сколько клеток от середины стола до края.
        ///
        /// Стол — 12 клеток в поперечнике, значит клетки идут от −6 до 5.
        /// Столько же в игровых единицах у сукна в Unity.
        /// </summary>
        public const int Edge = 6;

        /// <summary>
        /// Нижние левые углы наделов, по местам за столом.
        ///
        /// Порядок нарочно вразнобой: при двух-трёх игроках наделы окажутся
        /// по разным углам, а не бок о бок.
        /// </summary>
        static readonly int[,] Corners =
        {
            { -Edge,           -Edge },            // левый ближний угол
            {  Edge - StartSide, Edge - StartSide }, // правый дальний
            { -Edge,            Edge - StartSide }, // левый дальний
            {  Edge - StartSide, -Edge },           // правый ближний
            { -StartSide,      -Edge },             // ближний край, левее середины
            {  0,               Edge - StartSide }, // дальний край, правее середины
            {  0,              -Edge },             // ближний край, правее середины
            { -StartSide,       Edge - StartSide }, // дальний край, левее середины
            { -Edge,            0 },                // левый край, середина
            {  Edge - StartSide, 0 },               // правый край, середина
        };

        /// <summary>Сколько мест разложится по краю, не наступая друг на друга.</summary>
        public static int Places => Corners.GetLength(0);

        /// <summary>Левый нижний угол надела этого места.</summary>
        public static void CornerFor(int seat, out int x, out int z)
        {
            int place = ((seat % Places) + Places) % Places;
            x = Corners[place, 0];
            z = Corners[place, 1];
        }

        /// <summary>Входит ли клетка в стартовый надел этого места.</summary>
        public static bool IsStartPlot(int seat, int x, int z)
        {
            CornerFor(seat, out int left, out int bottom);
            return x >= left && x < left + StartSide &&
                   z >= bottom && z < bottom + StartSide;
        }
    }
}
