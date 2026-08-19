using System;
using System.Globalization;

namespace Cards.Core
{
    /// <summary>Что за ход. Один список на всю игру: и для окна, и для сети.</summary>
    public enum Deed
    {
        Transfer, PayCash, CashOut, AddMoney, RemoveMoney,
        BuyBusiness, SellBusiness, BuyBusinessForSum,
        BuyDominoes, Place, PickUp, PickUpPiece,
        BuyPlot, SellPlot, AllowOnPlot, ForbidOnPlot, AllowEverywhere,
        OpenTrade, CloseTrade, HandTrade, TradePrice, TradeDiscount, UseService,
        Hire, Fire, Assign, MoveWorker, BuyItem, SellItem,
        SetPromo, RollPromo, NextDay, SkipToPayday, SetColour, Undo, Redo,
        ClaimTrade, DropTrade, Begin, SellDominoes, BuyToStock,
        Sue, Consent, Advise, Decide, Dismiss,
        MakeBot, BreakBot,
        Kick, Pardon,
    }

    /// <summary>
    /// Один ход целиком: кто, что и с какими числами.
    ///
    /// Через него ходят и настольное окно, и сеть — поэтому правила
    /// применяются в одном месте, а не переписываются на каждой стороне.
    /// Ни одной ссылки на движок и на сокеты: это просто описание хода.
    /// </summary>
    public readonly struct Move
    {
        public readonly Deed Deed;
        public readonly int Seat;          // кто ходит
        public readonly int A, B, C;       // числа хода: кому, сколько, какой
        public readonly double X, Z;       // точка на столе, если она нужна
        public readonly string Text;       // название, описание, имя

        public Move(Deed deed, int seat, int a = 0, int b = 0, int c = 0,
                    double x = 0, double z = 0, string text = null)
        {
            Deed = deed; Seat = seat; A = a; B = b; C = c;
            X = x; Z = z; Text = text ?? "";
        }

        public Spot Spot => new Spot(X, Z);

        // ------------------------------------------------------------ ходы

        public static Move Transfer(int seat, int to, int amount) =>
            new Move(Deed.Transfer, seat, to, amount);

        public static Move PayCash(int seat, int to, int amount) =>
            new Move(Deed.PayCash, seat, to, amount);

        public static Move CashOut(int seat, int amount) =>
            new Move(Deed.CashOut, seat, amount);

        public static Move AddMoney(int seat, int amount) =>
            new Move(Deed.AddMoney, seat, amount);

        public static Move RemoveMoney(int seat, int amount) =>
            new Move(Deed.RemoveMoney, seat, amount);

        public static Move BuyBusiness(int seat, int count) =>
            new Move(Deed.BuyBusiness, seat, count);

        public static Move SellBusiness(int seat, int count) =>
            new Move(Deed.SellBusiness, seat, count);

        public static Move BuyBusinessForSum(int seat, int budget) =>
            new Move(Deed.BuyBusinessForSum, seat, budget);

        public static Move BuyDominoes(int seat, int count) =>
            new Move(Deed.BuyDominoes, seat, count);

        /// <summary>Сдать бруски обратно в кучку продавца.</summary>
        public static Move SellDominoes(int seat, int count) =>
            new Move(Deed.SellDominoes, seat, count);

        /// <summary>Продавцу: закупить бруски в кучку вдвое дешевле своей цены.</summary>
        public static Move BuyToStock(int seat, int count) =>
            new Move(Deed.BuyToStock, seat, count);

        public static Move Place(int seat, Spot spot, int yaw, Pose pose,
                                 Kind kind = Kind.Brick) =>
            new Move(Deed.Place, seat, yaw, (int)pose, (int)kind, spot.X, spot.Z);

        public static Move PickUp(int seat, Spot spot) =>
            new Move(Deed.PickUp, seat, 0, 0, 0, spot.X, spot.Z);

        public static Move PickUpPiece(int seat, int id) =>
            new Move(Deed.PickUpPiece, seat, id);

        public static Move BuyPlot(int seat, int x, int z) =>
            new Move(Deed.BuyPlot, seat, x, z);

        public static Move SellPlot(int seat, int x, int z) =>
            new Move(Deed.SellPlot, seat, x, z);

        public static Move AllowOnPlot(int seat, int x, int z, int guest) =>
            new Move(Deed.AllowOnPlot, seat, x, z, guest);

        public static Move ForbidOnPlot(int seat, int x, int z, int guest) =>
            new Move(Deed.ForbidOnPlot, seat, x, z, guest);

        public static Move AllowEverywhere(int seat, int guest, bool allowed) =>
            new Move(Deed.AllowEverywhere, seat, guest, allowed ? 1 : 0);

        public static Move OpenTrade(int seat, TradeKind kind, string name,
                                     string about, int price) =>
            new Move(Deed.OpenTrade, seat, (int)kind, price, 0, 0, 0,
                     Pack(name, about));

        public static Move CloseTrade(int seat, int trade) =>
            new Move(Deed.CloseTrade, seat, trade);

        public static Move HandTrade(int seat, int trade, int to) =>
            new Move(Deed.HandTrade, seat, trade, to);

        public static Move TradePrice(int seat, int trade, int price) =>
            new Move(Deed.TradePrice, seat, trade, price);

        public static Move TradeDiscount(int seat, int trade, int discount) =>
            new Move(Deed.TradeDiscount, seat, trade, discount);

        public static Move UseService(int seat, int trade) =>
            new Move(Deed.UseService, seat, trade);

        public static Move Hire(int seat, string name) =>
            new Move(Deed.Hire, seat, 0, 0, 0, 0, 0, name);

        public static Move Fire(int seat, int worker) =>
            new Move(Deed.Fire, seat, worker);

        public static Move Assign(int seat, int worker, int trade) =>
            new Move(Deed.Assign, seat, worker, trade);

        public static Move MoveWorker(int seat, int worker, Spot spot, bool onTable) =>
            new Move(Deed.MoveWorker, seat, worker, onTable ? 1 : 0, 0, spot.X, spot.Z);

        public static Move BuyItem(int seat, Kind kind, int count = 1) =>
            new Move(Deed.BuyItem, seat, (int)kind, count);

        public static Move SellItem(int seat, Kind kind, int count = 1) =>
            new Move(Deed.SellItem, seat, (int)kind, count);

        public static Move SetPromo(int seat, int promo) =>
            new Move(Deed.SetPromo, seat, promo);

        public static Move RollPromo(int seat) => new Move(Deed.RollPromo, seat);
        public static Move NextDay(int seat) => new Move(Deed.NextDay, seat);
        public static Move SkipToPayday(int seat) => new Move(Deed.SkipToPayday, seat);
        public static Move Undo(int seat) => new Move(Deed.Undo, seat);
        public static Move Redo(int seat) => new Move(Deed.Redo, seat);

        public static Move SetColour(int seat, int colour) =>
            new Move(Deed.SetColour, seat, colour);

        /// <summary>Занять свободное дело в лобби — кто успел, того и дело.</summary>
        public static Move ClaimTrade(int seat, int trade) =>
            new Move(Deed.ClaimTrade, seat, trade);

        public static Move DropTrade(int seat, int trade) =>
            new Move(Deed.DropTrade, seat, trade);

        /// <summary>Начать партию. Это делает хозяин.</summary>
        public static Move Begin(int seat) => new Move(Deed.Begin, seat);

        // ----------------------------------------------------------------- боты

        /// <summary>Собрать бота из своего человечка.</summary>
        public static Move MakeBot(int seat, int worker) =>
            new Move(Deed.MakeBot, seat, worker);

        /// <summary>Разобрать бота обратно в человечка.</summary>
        public static Move BreakBot(int seat, int worker) =>
            new Move(Deed.BreakBot, seat, worker);

        // ----------------------------------------------------------- выгон

        /// <summary>Выгнать карточку из-за стола. Это дело хозяина.</summary>
        public static Move Kick(int seat, int who) => new Move(Deed.Kick, seat, who);

        /// <summary>Вернуть выгнанного за стол. Тоже дело хозяина.</summary>
        public static Move Pardon(int seat, int who) => new Move(Deed.Pardon, seat, who);

        // ------------------------------------------------------------------ суд

        /// <summary>Подать в суд: на кого, сколько просим и что случилось.</summary>
        public static Move Sue(int seat, int against, int amount, string story) =>
            new Move(Deed.Sue, seat, against, amount, 0, 0, 0, story);

        /// <summary>Второй судья согласен разбирать иск судьи.</summary>
        public static Move Consent(int seat, int suit) =>
            new Move(Deed.Consent, seat, suit);

        /// <summary>Подсказка помощника судьи. Решения не имеет.</summary>
        public static Move Advise(int seat, int suit, string words) =>
            new Move(Deed.Advise, seat, suit, 0, 0, 0, 0, words);

        /// <summary>Решение суда: кто платит, кому и сколько, и почему так.</summary>
        public static Move Decide(int seat, int suit, int payer, int getter, int amount,
                                  string why = null) =>
            new Move(Deed.Decide, seat, suit, payer, getter, amount, 0, why);

        /// <summary>Отказать в иске.</summary>
        public static Move Dismiss(int seat, int suit) =>
            new Move(Deed.Dismiss, seat, suit);

        // --------------------------------------------------------- в правила

        /// <summary>Сделать этот ход в правилах.</summary>
        public Result Apply(Game game)
        {
            // Выгнанный за столом только смотрит. Проверяем разом здесь:
            // через этот же разбор ходят и окна, и сеть.
            if (game.IsKicked(Seat) && Deed != Deed.Undo && Deed != Deed.Redo)
                return Result.Fail("Эта карточка выгнана из-за стола.");

            switch (Deed)
            {
                case Deed.Transfer: return game.Transfer(Seat, A, B);
                case Deed.PayCash: return game.PayCash(Seat, A, B);
                case Deed.CashOut: return game.CashOut(Seat, A);
                case Deed.AddMoney: return game.AddMoney(Seat, A);
                case Deed.RemoveMoney: return game.RemoveMoney(Seat, A);

                case Deed.BuyBusiness: return game.BuyBusiness(Seat, A);
                case Deed.SellBusiness: return game.SellBusiness(Seat, A);
                case Deed.BuyBusinessForSum: return game.BuyBusinessForSum(Seat, A);

                case Deed.BuyDominoes: return game.BuyDominoes(Seat, A);
                case Deed.SellDominoes: return game.SellDominoes(Seat, A);
                case Deed.BuyToStock: return game.BuyToStock(Seat, A);
                case Deed.Place:
                    return game.PlaceThing(Seat, Stuffs.Wrap(C), Spot, A, Poses.Wrap(B));
                case Deed.PickUp: return game.PickUpDomino(Seat, Spot);
                case Deed.PickUpPiece: return game.PickUpPiece(Seat, A);

                case Deed.BuyPlot: return game.BuyPlot(Seat, A, B);
                case Deed.SellPlot: return game.SellPlot(Seat, A, B);
                case Deed.AllowOnPlot: return game.AllowOnPlot(Seat, A, B, C);
                case Deed.ForbidOnPlot: return game.ForbidOnPlot(Seat, A, B, C);
                case Deed.AllowEverywhere: return game.AllowEverywhere(Seat, A, B != 0);

                case Deed.OpenTrade:
                    return game.OpenTrade(Seat, (TradeKind)A, First(Text), Second(Text), B);
                case Deed.CloseTrade: return game.CloseTrade(Seat, A);
                case Deed.HandTrade: return game.HandTrade(Seat, A, B);
                case Deed.TradePrice: return game.SetTradePrice(Seat, A, B);
                case Deed.TradeDiscount: return game.SetTradeDiscount(Seat, A, B);
                case Deed.UseService: return game.UseService(Seat, A);

                case Deed.Hire: return game.HireWorker(Seat, Text);
                case Deed.Fire: return game.FireWorker(Seat, A);
                case Deed.Assign: return game.AssignWorker(Seat, A, B);
                case Deed.MoveWorker: return game.MoveWorker(Seat, A, Spot, B != 0);
                case Deed.BuyItem: return game.BuyThing(Seat, Stuffs.Wrap(A), Math.Max(1, B));
                case Deed.SellItem: return game.SellThing(Seat, Stuffs.Wrap(A), Math.Max(1, B));

                case Deed.SetPromo: return game.SetPromo(A);
                case Deed.RollPromo: return game.RollPromo();
                case Deed.NextDay: return game.NextDay();
                case Deed.SkipToPayday: return game.SkipToPayday();
                case Deed.SetColour: return game.SetColour(Seat, A);
                case Deed.Undo: return game.Undo();
                case Deed.Redo: return game.Redo();

                case Deed.ClaimTrade: return game.ClaimTrade(Seat, A);
                case Deed.DropTrade: return game.DropTrade(Seat, A);
                case Deed.Begin: return game.Begin();

                case Deed.MakeBot: return game.MakeBot(Seat, A);
                case Deed.BreakBot: return game.BreakBot(Seat, A);

                case Deed.Kick: return game.Kick(Seat, A);
                case Deed.Pardon: return game.Pardon(Seat, A);

                case Deed.Sue: return game.Sue(Seat, A, B, Text);
                case Deed.Consent: return game.Consent(Seat, A);
                case Deed.Advise: return game.Advise(Seat, A, Text);
                case Deed.Decide:
                    // C — кому платят, а сумма приехала точкой на столе:
                    // трёх чисел на это решение не хватает.
                    return game.Decide(Seat, A, B, C, (int)X, Text);
                case Deed.Dismiss: return game.Dismiss(Seat, A);
            }
            return Result.Fail("Неизвестный ход.");
        }

        // ------------------------------------------------------------ строкой

        /// <summary>
        /// Ход строкой — в таком виде он уходит по сети.
        ///
        /// Поля через табуляцию, как в файле аккаунтов: видно глазами, можно
        /// прочесть в блокноте, никакой библиотеки не нужно.
        /// </summary>
        public string Write() => string.Join("\t", new[]
        {
            ((int)Deed).ToString(Culture),
            Seat.ToString(Culture),
            A.ToString(Culture),
            B.ToString(Culture),
            C.ToString(Culture),
            X.ToString("0.####", Culture),
            Z.ToString("0.####", Culture),
            Clean(Text),
        });

        /// <summary>Прочесть ход обратно. false — строка не про ход.</summary>
        public static bool Read(string line, out Move move)
        {
            move = default;
            if (string.IsNullOrEmpty(line)) return false;

            string[] parts = line.Split('\t');
            if (parts.Length < 7) return false;

            if (!int.TryParse(parts[0], NumberStyles.Integer, Culture, out int deed)) return false;
            if (!Enum.IsDefined(typeof(Deed), deed)) return false;
            if (!int.TryParse(parts[1], NumberStyles.Integer, Culture, out int seat)) return false;
            if (!int.TryParse(parts[2], NumberStyles.Integer, Culture, out int a)) return false;
            if (!int.TryParse(parts[3], NumberStyles.Integer, Culture, out int b)) return false;
            if (!int.TryParse(parts[4], NumberStyles.Integer, Culture, out int c)) return false;
            if (!double.TryParse(parts[5], NumberStyles.Float, Culture, out double x)) return false;
            if (!double.TryParse(parts[6], NumberStyles.Float, Culture, out double z)) return false;

            move = new Move((Deed)deed, seat, a, b, c, x, z,
                            parts.Length > 7 ? parts[7] : "");
            return true;
        }

        /// <summary>Числа пишем одинаково на любой машине — иначе запятая
        /// вместо точки разведёт стороны по разным ответам.</summary>
        static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        /// <summary>Две строки в одном поле: название дела и его описание.</summary>
        const char Split = '\u001f';   // служебный знак, в тексте не встречается

        static string Pack(string first, string second) =>
            Clean(first) + Split + Clean(second);

        public static string First(string packed)
        {
            int at = packed.IndexOf(Split);
            return at < 0 ? packed : packed.Substring(0, at);
        }

        public static string Second(string packed)
        {
            int at = packed.IndexOf(Split);
            return at < 0 ? "" : packed.Substring(at + 1);
        }

        /// <summary>Табуляции и переводы строк сломали бы разбор.</summary>
        static string Clean(string text) => text == null ? ""
            : text.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        public override string ToString() => Deed + " от " + Seat;
    }
}
