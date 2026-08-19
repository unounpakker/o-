using System.Collections.Generic;

namespace Cards.Core
{
    /// <summary>
    /// Что можно купить и выложить на стол.
    ///
    /// Предмет — это вещь, а не запись в бумажке: у него есть размер, он
    /// ложится на стол рядом с бруском и падает по тем же законам. Брусок —
    /// такой же предмет, просто самый первый и самый нужный.
    /// </summary>
    public enum Kind
    {
        Brick = 0,   // брусок дженги — то, из чего строят
        Slab,        // плита: широкая и плоская, хорошее основание
        Post,        // столб: узкий и высокий
        Roof,        // крыша: широкая, но тонкая
        Beam,        // балка: длинная, кладётся поперёк
        Tree,        // дерево: просто стоит и украшает
        Fence,       // забор: длинный и низкий
        Lamp,        // фонарь: тонкий столбик
        Stone,       // камень: тяжёлый, никуда не катится
        Sign,        // вывеска дела
    }

    /// <summary>Описание предмета: как зовут, почём и какой он.</summary>
    public readonly struct Thing
    {
        public readonly Kind Kind;
        public readonly string Name;
        public readonly int Price;            // почём у банка за штуку
        public readonly TradeKind ForKind;    // под какое дело его продают
        public readonly double Width, Height, Length;
        public readonly string Text;

        public Thing(Kind kind, string name, int price, TradeKind forKind,
                     double width, double height, double length, string text)
        {
            Kind = kind; Name = name; Price = price; ForKind = forKind;
            Width = width; Height = height; Length = length; Text = text;
        }

        /// <summary>Насколько близко другой предмет считается тем же местом.</summary>
        public double Reach => Width < Length ? Width : Length;

        public override string ToString() =>
            string.Format("{0} — {1} ({2})", Name, Money.Format(Price), Text);
    }

    /// <summary>
    /// Лавка банка: предметы и цены.
    ///
    /// Продают не всем подряд: у покупателя должен быть работник на том деле,
    /// под которое предмет идёт. Брусок — исключение: его берут и у продавца
    /// из кучки, и у банка, потому что без него не построишь ничего.
    /// </summary>
    public static class Stuffs
    {
        public static readonly Thing[] All =
        {
            new Thing(Kind.Brick, "Брусок",  6, TradeKind.Dominoes,
                      0.25, 0.15, 0.75, "то, из чего строят"),
            new Thing(Kind.Slab,  "Плита",  14, TradeKind.Dominoes,
                      0.75, 0.08, 0.75, "широкое основание под башню"),
            new Thing(Kind.Beam,  "Балка",  12, TradeKind.Dominoes,
                      0.15, 0.15, 1.50, "длинная, кладётся поперёк"),
            new Thing(Kind.Post,  "Столб",  10, TradeKind.Plots,
                      0.15, 0.90, 0.15, "узкий и высокий"),
            new Thing(Kind.Fence, "Забор",   8, TradeKind.Plots,
                      0.06, 0.30, 1.00, "отмечает край участка"),
            new Thing(Kind.Roof,  "Крыша",  18, TradeKind.Custom,
                      0.90, 0.10, 0.90, "накрывает построенное"),
            new Thing(Kind.Tree,  "Дерево", 12, TradeKind.Custom,
                      0.30, 0.70, 0.30, "стоит и радует глаз"),
            new Thing(Kind.Lamp,  "Фонарь", 16, TradeKind.CashBanker,
                      0.10, 0.80, 0.10, "светит над столом"),
            new Thing(Kind.Stone, "Камень", 20, TradeKind.Court,
                      0.35, 0.30, 0.35, "тяжёлый, никуда не денется"),
            new Thing(Kind.Sign,  "Вывеска", 15, TradeKind.Banker,
                      0.50, 0.45, 0.06, "своё дело видно издалека"),
        };

        public static int Count => All.Length;

        public static bool Known(int kind) => kind >= 0 && kind < All.Length;

        /// <summary>
        /// Те же предметы, но разложенные по своему виду.
        ///
        /// В списке выше они идут по делам — так их удобнее читать глазами, —
        /// а на руках и на столе вид предмета и есть его место в ряду. Без
        /// этой раскладки столб выдавался бы за балку.
        /// </summary>
        static readonly Thing[] ByKind = Sorted();

        static Thing[] Sorted()
        {
            var row = new Thing[All.Length];
            foreach (Thing thing in All) row[(int)thing.Kind] = thing;
            return row;
        }

        public static Thing Get(Kind kind) => ByKind[(int)kind];

        public static Thing Get(int kind) => ByKind[kind];

        public static Kind Wrap(int kind) =>
            (Kind)((kind % All.Length + All.Length) % All.Length);

        /// <summary>Что продаётся под это дело.</summary>
        public static List<Kind> ForTrade(TradeKind trade)
        {
            var found = new List<Kind>();
            foreach (Thing thing in All)
                if (thing.ForKind == trade) found.Add(thing.Kind);
            return found;
        }

        /// <summary>Высота предмета в этом положении.</summary>
        public static double HeightOf(Kind kind, Pose pose)
        {
            Thing thing = Get(kind);
            return pose == Pose.Upright ? thing.Length
                 : pose == Pose.Edge ? thing.Width
                 : thing.Height;
        }

        /// <summary>След предмета на столе в этом положении.</summary>
        public static double ReachOf(Kind kind, Pose pose)
        {
            Thing thing = Get(kind);
            return pose == Pose.Flat ? thing.Reach
                 : System.Math.Min(thing.Height, thing.Reach);
        }
    }
}
