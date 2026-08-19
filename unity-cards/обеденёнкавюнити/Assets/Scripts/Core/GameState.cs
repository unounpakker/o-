using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Cards.Core
{
    /// <summary>
    /// Состояние партии строкой: снять и наложить обратно.
    ///
    /// По сети ходит именно оно: хозяин партии считает ход у себя и рассылает
    /// новое состояние целиком. Состояние небольшое — десяток карточек,
    /// участки да бруски, — зато стороны не могут разойтись в подсчётах.
    ///
    /// Формат нарочно простой, как и файл аккаунтов: строка на запись, поля
    /// через табуляцию, числа всегда с точкой. Видно глазами, читается в
    /// блокноте, никакой библиотеки не нужно.
    /// </summary>
    public sealed partial class Game
    {
        static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        /// <summary>Снять состояние целиком.</summary>
        public string Export()
        {
            var text = new StringBuilder();

            Settings rules = Settings;
            Line(text, "rules", rules.StartBalance, rules.BusinessPrice, rules.BusinessIncome,
                 rules.BusinessPeriod, rules.DominoStart, rules.DominoPrice, rules.DaySeconds,
                 rules.Seller, rules.PlotSeller, rules.PlotPrice, rules.WorkerPrice,
                 rules.TradePrice);

            Line(text, "day", Day, Stock, PromoIndex, _nextTrade, _nextWorker, _nextPiece,
                 Started ? 1 : 0, _nextSuit);

            foreach (Card card in _cards)
            {
                // Имя ставим последним полем без табуляций, а руку — числами
                // после него: предметов со временем может стать больше, и
                // старая запись всё равно прочтётся.
                text.Append("card\t").Append(card.Seat).Append('\t')
                    .Append(card.Balance).Append('\t').Append(card.Cash).Append('\t')
                    .Append(card.Businesses).Append('\t')
                    .Append(card.Colour).Append('\t').Append(card.Serial).Append('\t')
                    .Append(card.Kicked ? 1 : 0).Append('\t')
                    .Append(Clean(card.Name));

                foreach (int count in card.Hand) text.Append('\t').Append(count);
                text.Append('\n');
            }

            foreach (Plot plot in _plots)
            {
                text.Append("plot\t").Append(plot.X).Append('\t').Append(plot.Z).Append('\t')
                    .Append(plot.Owner).Append('\t').Append(plot.Gifted ? 1 : 0);
                foreach (int guest in plot.Guests) text.Append('\t').Append(guest);
                text.Append('\n');
            }

            foreach (Placed piece in _table)
                text.Append("piece\t").Append(piece.Id).Append('\t').Append(piece.Seat)
                    .Append('\t').Append(Number(piece.Spot.X)).Append('\t')
                    .Append(Number(piece.Spot.Z)).Append('\t').Append(piece.Yaw).Append('\t')
                    .Append((int)piece.Pose).Append('\t').Append(piece.Level).Append('\t')
                    .Append((int)piece.Kind).Append('\n');

            foreach (Trade trade in _trades)
                text.Append("trade\t").Append(trade.Id).Append('\t').Append(trade.Owner)
                    .Append('\t').Append((int)trade.Kind).Append('\t').Append(trade.Price)
                    .Append('\t').Append(trade.Discount).Append('\t').Append(trade.Sold)
                    .Append('\t').Append(Clean(trade.Name)).Append('\t')
                    .Append(Clean(trade.Text)).Append('\n');

            foreach (Worker worker in _workers)
            {
                text.Append("worker\t").Append(worker.Id).Append('\t').Append(worker.Seat)
                    .Append('\t').Append(worker.Trade).Append('\t')
                    .Append(worker.OnTable ? 1 : 0).Append('\t')
                    .Append(Number(worker.Where.X)).Append('\t')
                    .Append(Number(worker.Where.Z)).Append('\t')
                    .Append(worker.IsBot ? 1 : 0).Append('\t')
                    .Append(Clean(worker.Name)).Append('\n');
            }

            foreach (Suit suit in _suits)
            {
                // Рассказ истца — последним полем: в нём бывает всякое, кроме
                // табуляций. Советы помощника идут отдельными строками.
                text.Append("suit\t").Append(suit.Id).Append('\t')
                    .Append(suit.Plaintiff).Append('\t').Append(suit.Against).Append('\t')
                    .Append(suit.Amount).Append('\t').Append(suit.Payer).Append('\t')
                    .Append(suit.Awarded).Append('\t')
                    .Append(suit.Closed ? 1 : 0).Append('\t')
                    .Append(suit.NeedsConsent ? 1 : 0).Append('\t')
                    .Append(suit.Getter).Append('\t')
                    .Append(Clean(suit.Verdict)).Append('\t')
                    .Append(Clean(suit.Story)).Append('\n');

                foreach (string advice in suit.Advice)
                    text.Append("advice\t").Append(suit.Id).Append('\t')
                        .Append(Clean(advice)).Append('\n');
            }

            return text.ToString();
        }

        /// <summary>
        /// Наложить присланное состояние на себя.
        ///
        /// Отмену не трогаем: она у каждого своя и по сети не ходит — иначе
        /// один игрок отменял бы чужие ходы у себя в окне.
        /// </summary>
        public bool Import(string state)
        {
            if (string.IsNullOrEmpty(state)) return false;

            var cards = new List<Card>();
            var plots = new List<Plot>();
            var table = new List<Placed>();
            var trades = new List<Trade>();
            var workers = new List<Worker>();
            var suits = new List<Suit>();

            Settings rules = Settings;
            int day = Day, stock = Stock, promo = PromoIndex;
            bool started = Started;
            int nextTrade = _nextTrade, nextWorker = _nextWorker, nextPiece = _nextPiece;
            int nextSuit = _nextSuit;

            foreach (string line in state.Split('\n'))
            {
                if (line.Trim().Length == 0) continue;
                string[] p = line.Split('\t');

                switch (p[0])
                {
                    case "rules":
                        if (p.Length < 13) return false;
                        rules.StartBalance = Int(p[1]);
                        rules.BusinessPrice = Int(p[2]);
                        rules.BusinessIncome = Int(p[3]);
                        rules.BusinessPeriod = Int(p[4]);
                        rules.DominoStart = Int(p[5]);
                        rules.DominoPrice = Int(p[6]);
                        rules.DaySeconds = Int(p[7]);
                        rules.Seller = Int(p[8]);
                        rules.PlotSeller = Int(p[9]);
                        rules.PlotPrice = Int(p[10]);
                        rules.WorkerPrice = Int(p[11]);
                        rules.TradePrice = Int(p[12]);
                        break;

                    case "day":
                        if (p.Length < 7) return false;
                        day = Int(p[1]); stock = Int(p[2]); promo = Int(p[3]);
                        nextTrade = Int(p[4]); nextWorker = Int(p[5]); nextPiece = Int(p[6]);
                        started = p.Length > 7 ? Int(p[7]) != 0 : true;
                        nextSuit = p.Length > 8 ? Int(p[8]) : 0;
                        break;

                    case "card":
                    {
                        if (p.Length < 9) return false;
                        var card = new Card(Int(p[1]), p[8], 0, 0)
                        {
                            Balance = Int(p[2]),
                            Cash = Int(p[3]),
                            Businesses = Int(p[4]),
                            Colour = Int(p[5]),
                            Serial = p[6],
                            Kicked = Int(p[7]) != 0,
                        };

                        // Рука: сколько чего на руках. Чего в записи нет —
                        // того и нет, ноль.
                        for (int i = 9; i < p.Length && i - 9 < card.Hand.Length; i++)
                            card.Hand[i - 9] = Int(p[i]);

                        cards.Add(card);
                        break;
                    }

                    case "plot":
                    {
                        if (p.Length < 5) return false;
                        var plot = new Plot(Int(p[1]), Int(p[2]), Int(p[3]), Int(p[4]) != 0);
                        for (int i = 5; i < p.Length; i++) plot.Guests.Add(Int(p[i]));
                        plots.Add(plot);
                        break;
                    }

                    case "piece":
                        if (p.Length < 8) return false;
                        table.Add(new Placed(Int(p[1]), Int(p[2]),
                                             new Spot(Real(p[3]), Real(p[4])),
                                             Int(p[5]), Poses.Wrap(Int(p[6])), Int(p[7]),
                                             p.Length > 8 ? Stuffs.Wrap(Int(p[8]))
                                                          : Kind.Brick));
                        break;

                    case "trade":
                        if (p.Length < 9) return false;
                        trades.Add(new Trade(Int(p[1]), Int(p[2]), (TradeKind)Int(p[3]),
                                             p[7], p[8], Int(p[4]))
                        {
                            Discount = Int(p[5]),
                            Sold = Int(p[6]),
                        });
                        break;

                    case "worker":
                    {
                        if (p.Length < 9) return false;
                        workers.Add(new Worker(Int(p[1]), Int(p[2]), p[8])
                        {
                            Trade = Int(p[3]),
                            OnTable = Int(p[4]) != 0,
                            Where = new Spot(Real(p[5]), Real(p[6])),
                            IsBot = Int(p[7]) != 0,
                        });
                        break;
                    }

                    case "suit":
                    {
                        if (p.Length < 12) return false;
                        suits.Add(new Suit(Int(p[1]), Int(p[2]), Int(p[3]), Int(p[4]), p[11])
                        {
                            Payer = Int(p[5]),
                            Awarded = Int(p[6]),
                            Closed = Int(p[7]) != 0,
                            NeedsConsent = Int(p[8]) != 0,
                            Getter = Int(p[9]),
                            Verdict = p[10],
                        });
                        break;
                    }

                    case "advice":
                    {
                        if (p.Length < 3) break;
                        int owner = Int(p[1]);
                        foreach (Suit suit in suits)
                            if (suit.Id == owner) { suit.Advice.Add(p[2]); break; }
                        break;
                    }
                }
            }

            if (cards.Count == 0) return false;

            // Фото по сети не ходят — они тяжёлые и у каждого свои. Но и
            // терять их при каждом присланном состоянии нельзя, поэтому
            // переносим на новые карточки по месту за столом.
            foreach (Card card in cards)
            {
                Card had = At(card.Seat);
                if (had != null) card.Photo = had.Photo;
            }

            Settings = rules;
            Day = day; Stock = stock; PromoIndex = promo;
            Started = started;
            _nextTrade = nextTrade; _nextWorker = nextWorker; _nextPiece = nextPiece;
            _nextSuit = nextSuit;

            _cards.Clear(); _cards.AddRange(cards);
            _plots.Clear(); _plots.AddRange(plots);
            _table.Clear(); _table.AddRange(table);
            _trades.Clear(); _trades.AddRange(trades);
            _workers.Clear(); _workers.AddRange(workers);
            _suits.Clear(); _suits.AddRange(suits);
            return true;
        }

        /// <summary>Пустая партия под присланное состояние: числа в ней
        /// неважны, их тут же перекроет Import.</summary>
        public static Game Empty(int players)
        {
            var names = new List<string>();
            for (int seat = 0; seat < Math.Max(1, players); seat++)
                names.Add("Место " + (seat + 1));

            Settings rules = Settings.Default;
            rules.DaySeconds = 0;
            return Create(rules, names, out _, new Random(1));
        }

        // ------------------------------------------------------------ мелочи

        static void Line(StringBuilder text, string tag, params int[] numbers)
        {
            text.Append(tag);
            foreach (int number in numbers) text.Append('\t').Append(number);
            text.Append('\n');
        }

        static string Number(double value) => value.ToString("0.####", Culture);

        static int Int(string text) =>
            int.TryParse(text, NumberStyles.Integer, Culture, out int value) ? value : 0;

        static double Real(string text) =>
            double.TryParse(text, NumberStyles.Float, Culture, out double value) ? value : 0;

        static string Clean(string text) => text == null ? ""
            : text.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
    }
}
