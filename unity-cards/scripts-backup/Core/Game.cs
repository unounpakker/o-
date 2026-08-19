using System;
using System.Collections.Generic;

namespace Cards.Core
{
    /// <summary>Чем кончилась операция. Текст один и тот же и в консоли,
    /// и потом в Unity — сообщения писать дважды не придётся.</summary>
    public readonly struct Result
    {
        public readonly bool Ok;
        public readonly string Message;

        Result(bool ok, string message) { Ok = ok; Message = message; }

        public static Result Done(string message) => new Result(true, message);
        public static Result Fail(string message) => new Result(false, message);
    }

    /// <summary>
    /// Вся игра целиком: деньги, бизнесы, бруски, стол, дни, акции и отмена.
    ///
    /// Ни одной ссылки на движок и на консоль — только System. Поэтому один и
    /// тот же файл работает и в консольной версии, и в Unity: там поверх него
    /// садится сетевой слой, который просто дёргает эти же методы.
    /// </summary>
    public sealed partial class Game
    {
        readonly List<Card> _cards = new List<Card>();
        readonly List<Trade> _trades = new List<Trade>();
        readonly List<Worker> _workers = new List<Worker>();
        readonly List<Placed> _table = new List<Placed>();
        readonly List<Snapshot> _undo = new List<Snapshot>();
        readonly List<Snapshot> _redo = new List<Snapshot>();
        readonly Random _random;

        public Settings Settings { get; private set; }
        public int Day { get; private set; } = 1;
        public int Stock { get; private set; }          // кучка продавца
        public int PromoIndex { get; private set; } = Promos.None;

        public IReadOnlyList<Card> Cards => _cards;
        public IReadOnlyList<Trade> Trades => _trades;
        public IReadOnlyList<Worker> Workers => _workers;
        public IReadOnlyList<Placed> Table => _table;
        public Card Seller => _cards[Settings.Seller];

        /// <summary>Кто торгует участками. Может быть тот же, что и брусками.</summary>
        public Card PlotSeller => _cards[Settings.PlotSeller];

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;
        public int UndoDepth => _undo.Count;
        public int RedoDepth => _redo.Count;

        /// <summary>Каждая запись истории. Консоль печатает, Unity шлёт в ленту.</summary>
        public event Action<string> Logged;

        Game(Settings settings, IReadOnlyList<string> names, Random random,
             IReadOnlyList<string> serials, IReadOnlyList<int> tradeOwners)
        {
            Settings = settings;
            _random = random ?? new Random();

            var taken = new HashSet<string>();
            for (int seat = 0; seat < names.Count; seat++)
            {
                var card = new Card(seat, names[seat], settings.StartBalance,
                                    settings.DominoStart);

                // Номер с экрана создания берём как есть, даже если контрольная
                // цифра не сходится: человек вправе выбрать своё число. Требуем
                // только, чтобы это были цифры и чтобы номера не повторялись —
                // иначе по номеру не понять, чья карточка.
                string ready = serials != null && seat < serials.Count
                    ? Core.Serial.Normalize(serials[seat])
                    : null;

                if (ready != null && taken.Add(ready))
                    card.Serial = ready;
                else
                    do { card.Serial = Core.Serial.New(_random); } while (!taken.Add(card.Serial));

                _cards.Add(card);
            }
            Stock = settings.StockFor(names.Count);
            OpenMandatoryTrades(tradeOwners);
        }

        /// <summary>
        /// Началась ли партия.
        ///
        /// До начала это лобби: люди подключаются и разбирают дела наперегонки
        /// — кто первый занял, того и дело. Земля раздаётся с началом, ходить
        /// до него нельзя.
        /// </summary>
        public bool Started { get; private set; }

        /// <summary>Занять свободное дело. Кто успел, тот и хозяин.</summary>
        public Result ClaimTrade(int seat, int tradeId)
        {
            Card card = At(seat);
            Trade trade = TradeById(tradeId);
            if (card == null || trade == null) return Result.Fail("Нет такого дела.");
            if (Started) return Result.Fail("Партия уже идёт — дела теперь передают.");

            if (trade.Owner == seat) return Result.Fail("Оно и так твоё.");
            if (trade.Owner >= 0)
                return Result.Fail(string.Format("«{0}» уже занял {1}.",
                    trade.Name, At(trade.Owner).Name));

            // Лобби в отмену не пишем: откатывать чужой выбор нельзя, а
            // отпустить своё дело можно и так.
            trade.Owner = seat;
            return Commit(string.Format("{0} занимает дело «{1}».", card.Name, trade.Name));
        }

        /// <summary>Отпустить своё дело обратно — пока партия не началась.</summary>
        public Result DropTrade(int seat, int tradeId)
        {
            Trade trade = TradeById(tradeId);
            if (trade == null) return Result.Fail("Нет такого дела.");
            if (Started) return Result.Fail("Партия уже идёт.");
            if (trade.Owner != seat) return Result.Fail("Это не твоё дело.");

            trade.Owner = -1;
            return Commit(string.Format("{0} отпускает дело «{1}».",
                At(seat).Name, trade.Name));
        }

        /// <summary>
        /// Начать партию.
        ///
        /// Что не разобрали — раскладывается само, поровну: без суда и
        /// банкиров играть нельзя. Тогда же раздаётся и земля.
        /// </summary>
        public Result Begin()
        {
            if (Started) return Result.Fail("Партия уже идёт.");

            int[] spread = TradeDeal.Spread(Settings, _cards.Count);

            foreach (Trade trade in _trades)
            {
                if (trade.Owner >= 0 || !trade.IsMandatory) continue;
                trade.Owner = spread[(int)trade.Kind];
            }

            GiveStartLand();
            Started = true;

            // Начало — не ход: отменять его значило бы вернуть всех в лобби,
            // забрав розданную землю. История начинается отсюда.
            _undo.Clear();
            _redo.Clear();

            return Commit(string.Format("Партия начата. За столом карточек: {0}.",
                _cards.Count));
        }

        /// <summary>Ходить можно только в начатой партии.</summary>
        Result NotYet() => Result.Fail("Партия ещё не начата — все ждут хозяина.");

        /// <summary>
        /// Раздать стартовые наделы: каждому 3×3 у своего края стола.
        ///
        /// Без земли никто не может выложить и первого бруска — строить-то
        /// можно только на своей клетке.
        /// </summary>
        void GiveStartLand()
        {
            foreach (Card card in _cards)
            {
                Land.CornerFor(card.Seat, out int left, out int bottom);
                for (int x = 0; x < Land.StartSide; x++)
                    for (int z = 0; z < Land.StartSide; z++)
                        _plots.Add(new Plot(left + x, bottom + z, card.Seat, gifted: true));
            }
        }

        /// <summary>
        /// Раздать обязательные дела: без суда и банкиров играть нельзя.
        ///
        /// chosen — кто какое дело берёт, выбранное на экране создания. Не
        /// задано или задано криво — раскладываем сами, поровну.
        /// </summary>
        void OpenMandatoryTrades(IReadOnlyList<int> chosen)
        {
            // Поначалу дела ничьи: их разбирают в лобби наперегонки. Что
            // осталось ничьим к началу партии — разложится само.
            var owner = new int[TradeKinds.Mandatory];
            for (int kind = 0; kind < owner.Length; kind++) owner[kind] = -1;

            if (chosen != null && chosen.Count == owner.Length)
                for (int kind = 0; kind < owner.Length; kind++)
                    if (chosen[kind] >= 0 && chosen[kind] < _cards.Count)
                        owner[kind] = chosen[kind];

            for (int kind = 0; kind < owner.Length; kind++)
                _trades.Add(new Trade(_nextTrade++, owner[kind], (TradeKind)kind,
                                      TradeKinds.Name(kind), TradeKinds.Text(kind),
                                      TradeKinds.Price(kind)));
        }

        /// <summary>Создать партию. Правила проверяются здесь же.
        ///
        /// serials — готовые серийные номера с экрана создания. Что не
        /// подошло или не задано, ядро выдаст само.</summary>
        public static Game Create(Settings settings, IReadOnlyList<string> names,
                                  out string problem, Random random = null,
                                  IReadOnlyList<string> serials = null,
                                  IReadOnlyList<int> tradeOwners = null)
        {
            problem = settings.Validate(names.Count);
            if (problem == null)
            {
                var seen = new HashSet<string>();
                foreach (string name in names)
                    if (!seen.Add(name)) { problem = "Названия карточек не должны повторяться."; break; }
            }
            if (problem != null) return null;

            var game = new Game(settings, names, random, serials, tradeOwners);
            game.Log(string.Format(
                "Игра начата. Карточек: {0}. В кучке {1} брусков по {2}.",
                names.Count, game.Stock, Money.Format(settings.DominoPrice)));
            foreach (Card card in game._cards)
                game.Log(string.Format("{0}: чип {1}, серийный {2}",
                    card.Name, card.Chip, card.SerialText));
            return game;
        }

        /// <summary>
        /// Завести карточку прямо посреди партии — для гостя, пришедшего по
        /// сети.
        ///
        /// Она получает всё то же, что и остальные при раздаче: стартовый
        /// баланс, руку брусков из кучки продавца и надел 3×3 у своего края.
        /// В отмену не пишется: приход человека — не ход, откатывать его
        /// значило бы выкинуть живого игрока из-за стола.
        /// </summary>
        public Card AddCard(string name)
        {
            if (_cards.Count >= Land.Places) return null;

            int seat = _cards.Count;
            string title = string.IsNullOrWhiteSpace(name) ? "Гость " + (seat + 1) : name.Trim();

            var card = new Card(seat, title, Settings.StartBalance, 0);
            var taken = new HashSet<string>();
            foreach (Card had in _cards) taken.Add(had.Serial);
            do { card.Serial = Core.Serial.New(_random); } while (!taken.Add(card.Serial));

            // Рука — из кучки продавца, сколько в ней есть.
            int hand = Math.Min(Settings.DominoStart, Math.Max(0, Stock));
            card.Dominoes = hand;
            Stock -= hand;

            _cards.Add(card);

            Land.CornerFor(seat, out int left, out int bottom);
            for (int x = 0; x < Land.StartSide; x++)
                for (int z = 0; z < Land.StartSide; z++)
                    if (PlotAt(left + x, bottom + z) == null)
                        _plots.Add(new Plot(left + x, bottom + z, seat, gifted: true));

            Log(string.Format("{0} садится за стол: карточка {1}, брусков {2}.",
                title, seat, hand));
            return card;
        }

        public Card At(int seat) => seat >= 0 && seat < _cards.Count ? _cards[seat] : null;

        public Card ByChip(int chip) => At(chip);   // номер чипа = место за столом

        /// <summary>Карточка по серийному номеру. Принимает и с нулями в
        /// начале, и без них, и с пробелами — как человек набрал.</summary>
        public Card BySerial(string text)
        {
            string normalized = Core.Serial.Normalize(text);
            if (normalized == null) return null;
            foreach (Card card in _cards)
                if (card.Serial == normalized) return card;
            return null;
        }

        // ---------------------------------------------------------------- деньги

        public Result Transfer(int from, int to, int amount)
        {
            if (!Started) return NotYet();
            Card sender = At(from), receiver = At(to);
            if (sender == null || receiver == null) return Result.Fail("Нет такой карточки.");
            if (sender == receiver) return Result.Fail("Себе переводить незачем.");
            if (amount <= 0) return Result.Fail("Сумма должна быть больше нуля.");
            if (sender.Balance < amount) return NotEnough(sender, amount);

            Remember("перевод");
            sender.Balance -= amount;
            receiver.Balance += amount;
            return Commit(string.Format("{0} → {1}: {2}",
                sender.Name, receiver.Name, Money.Format(amount)));
        }

        public Result PayCash(int from, int to, int amount)
        {
            Card payer = At(from), receiver = At(to);
            if (payer == null || receiver == null) return Result.Fail("Нет такой карточки.");
            if (payer == receiver) return Result.Fail("Себе платить незачем.");
            if (amount <= 0) return Result.Fail("Сумма должна быть больше нуля.");
            if (payer.Cash < amount)
                return Result.Fail(string.Format("У «{0}» на руках только {1}.",
                    payer.Name, Money.Format(payer.Cash)));

            Remember("оплата наличкой");
            payer.Cash -= amount;
            receiver.Cash += amount;
            return Commit(string.Format("{0} → {1}: {2} наличкой",
                payer.Name, receiver.Name, Money.Format(amount)));
        }

        public Result CashOut(int seat, int amount)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (amount <= 0) return Result.Fail("Сумма должна быть больше нуля.");
            if (card.Balance < amount) return NotEnough(card, amount);

            Remember("вывод");
            card.Balance -= amount;
            card.Cash += amount;
            return Commit(string.Format("{0}: вывод в наличку {1}",
                card.Name, Money.Format(amount)));
        }

        /// <summary>Пополнение: сперва тратится своя наличка, остаток приходит извне.</summary>
        public Result AddMoney(int seat, int amount)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (amount <= 0) return Result.Fail("Сумма должна быть больше нуля.");

            Remember("пополнение");
            int fromCash = Math.Min(card.Cash, amount);
            card.Cash -= fromCash;
            card.Balance += amount;
            return Commit(string.Format("{0}: пополнение {1}{2}",
                card.Name, Money.Format(amount),
                fromCash > 0 ? " (из налички " + Money.Format(fromCash) + ")" : ""));
        }

        /// <summary>Уборка денег: списание с карты в никуда.</summary>
        public Result RemoveMoney(int seat, int amount)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (amount <= 0) return Result.Fail("Сумма должна быть больше нуля.");
            if (card.Balance < amount) return NotEnough(card, amount);

            Remember("уборка денег");
            card.Balance -= amount;
            return Commit(string.Format("{0}: убрано с карты {1}",
                card.Name, Money.Format(amount)));
        }

        // --------------------------------------------------------------- бизнесы

        public long IncomeOf(Card card) => (long)card.Businesses * Settings.BusinessIncome;

        /// <summary>Базовая цена бизнеса с учётом акции.</summary>
        public int BasePrice() =>
            (int)Promos.Adjust(PromoIndex, PromoTarget.BusinessPrice, Settings.BusinessPrice);

        /// <summary>Цена следующего бизнеса для этой карточки.</summary>
        public long PriceFor(Card card) => Pricing.PriceAt(BasePrice(), IncomeOf(card));

        public Result BuyBusiness(int seat, int count)
        {
            if (!Started) return NotYet();
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (count < 1) return Result.Fail("Купить нужно хотя бы один бизнес.");

            long income = IncomeOf(card);
            long total = Pricing.BatchCost(BasePrice(), Settings.BusinessIncome, income, count);
            if (card.Balance < total)
                return Result.Fail(string.Format("{0} шт. стоят {1}, а на «{2}» только {3}.",
                    count, Money.Format(total), card.Name, Money.Format(card.Balance)));

            int was = Pricing.Multiplier(income);
            Remember("покупка бизнеса");
            card.Balance -= (int)total;
            card.Businesses += count;
            int became = Pricing.Multiplier(IncomeOf(card));

            return Commit(string.Format("{0}: куплено бизнесов {1} шт. за {2} (+{3} за выплату){4}",
                card.Name, count, Money.Format(total),
                Money.Format((long)Settings.BusinessIncome * count),
                became == was ? "" : ", цена бизнеса теперь ×" + became));
        }

        /// <summary>Купить бизнесов на заданную сумму — сколько влезет.</summary>
        public Result BuyBusinessForSum(int seat, int budget)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (budget <= 0) return Result.Fail("Сумма должна быть больше нуля.");
            if (BasePrice() == 0) return Result.Fail("Бизнесы бесплатные — бери по количеству.");

            int money = Math.Min(budget, card.Balance);
            var (count, total) = Pricing.Affordable(BasePrice(), Settings.BusinessIncome,
                                                    IncomeOf(card), money);
            if (count < 1)
                return Result.Fail(string.Format("На {0} не купить ни одного бизнеса: один стоит {1}.",
                    Money.Format(money), Money.Format(PriceFor(card))));

            int was = Pricing.Multiplier(IncomeOf(card));
            Remember("покупка бизнеса на сумму");
            card.Balance -= (int)total;
            card.Businesses += count;
            int became = Pricing.Multiplier(IncomeOf(card));

            return Commit(string.Format("{0}: на {1} куплено {2} бизнесов, сдача {3}{4}",
                card.Name, Money.Format(money), count, Money.Format(money - total),
                became == was ? "" : ", цена бизнеса теперь ×" + became));
        }

        public Result SellBusiness(int seat, int count)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (count < 1) return Result.Fail("Продать нужно хотя бы один бизнес.");
            if (card.Businesses < count)
                return Result.Fail(string.Format("У «{0}» всего {1} бизнесов.",
                    card.Name, card.Businesses));

            long refund = (long)Settings.SellPrice * count;   // всегда по базовой цене
            Remember("продажа бизнеса");
            card.Businesses -= count;
            card.Balance += (int)refund;
            return Commit(string.Format("{0}: продано бизнесов {1} шт. за {2} (−{3} за выплату)",
                card.Name, count, Money.Format(refund),
                Money.Format((long)Settings.BusinessIncome * count)));
        }

        // ------------------------------------------------------------- бруски

        public int DominoPrice() =>
            (int)Promos.Adjust(PromoIndex, PromoTarget.DominoPrice, Settings.DominoPrice);

        public Result BuyDominoes(int seat, int count)
        {
            Card buyer = At(seat);
            if (buyer == null) return Result.Fail("Нет такой карточки.");
            if (count < 1) return Result.Fail("Купить нужно хотя бы одну брусок.");
            if (Stock < count)
                return Result.Fail(string.Format("У «{0}» в кучке осталось {1}.",
                    Seller.Name, Stock));

            long total = (long)count * DominoPrice();
            if (buyer.Balance < total) return NotEnough(buyer, total);

            Remember("покупка брусков");
            buyer.Balance -= (int)total;
            Stock -= count;
            buyer.Dominoes += count;

            if (buyer == Seller)
            {
                // Продавец берёт из своей же кучки: платит, но себе деньги не
                // зачисляет — иначе покупка выходила бы бесплатной.
                return Commit(string.Format("{0} взял из кучки {1} шт. за {2} (деньги ушли из игры)",
                    buyer.Name, count, Money.Format(total)));
            }
            Seller.Balance += (int)total;
            return Commit(string.Format("{0} купил у {1} брусков {2} шт. за {3}",
                buyer.Name, Seller.Name, count, Money.Format(total)));
        }

        // -------------------------------------------------------------- участки

        readonly List<Plot> _plots = new List<Plot>();

        public IReadOnlyList<Plot> Plots => _plots;

        /// <summary>Чей это участок, или null — значит ничей.</summary>
        public Plot PlotAt(int x, int z)
        {
            foreach (Plot plot in _plots)
                if (plot.X == x && plot.Z == z) return plot;
            return null;
        }

        /// <summary>Участок, на который попала точка, или null — там ничьё.
        ///
        /// Клетки идут по целым числам, поэтому нижний угол находится
        /// округлением вниз — так же, как курсор считает клетку под собой.
        /// </summary>
        public Plot PlotUnder(Spot spot)
        {
            int x = (int)Math.Floor(spot.X / Plot.Side);
            int z = (int)Math.Floor(spot.Z / Plot.Side);
            return PlotAt(x, z);
        }

        /// <summary>
        /// Можно ли этой карточке что-то ставить в этой точке.
        ///
        /// Внутри участка — куда угодно. На ничьей земле нельзя вовсе, на
        /// чужой — только если хозяин разрешил. null — можно.
        /// </summary>
        public string WhyNotHere(int seat, Spot spot)
        {
            Plot plot = PlotUnder(spot);
            if (plot == null)
                return string.Format("Тут ничья земля {0} — сперва купи участок.",
                                     Cell(spot));
            if (!plot.Lets(seat))
                return string.Format("Участок {0} принадлежит «{1}» — попроси разрешения.",
                                     plot, At(plot.Owner).Name);
            return null;
        }

        /// <summary>Разрешить соседу строить на своём участке.</summary>
        public Result AllowOnPlot(int seat, int x, int z, int guest)
        {
            Plot plot = PlotAt(x, z);
            Card visitor = At(guest);
            if (plot == null) return Result.Fail("Такого участка нет.");
            if (visitor == null) return Result.Fail("Нет такой карточки.");
            if (plot.Owner != seat) return Result.Fail("Разрешает только хозяин участка.");
            if (guest == seat) return Result.Fail("Себе разрешать незачем.");
            if (plot.Guests.Contains(guest))
                return Result.Fail(string.Format("«{0}» и так пускают.", visitor.Name));

            Remember("разрешение на участок");
            plot.Guests.Add(guest);
            return Commit(string.Format("{0}: «{1}» разрешено строить на участке {2}.",
                At(seat).Name, visitor.Name, plot));
        }

        /// <summary>Забрать разрешение обратно. Что уже построено, остаётся —
        /// снимает это хозяин построенного.</summary>
        public Result ForbidOnPlot(int seat, int x, int z, int guest)
        {
            Plot plot = PlotAt(x, z);
            Card visitor = At(guest);
            if (plot == null) return Result.Fail("Такого участка нет.");
            if (visitor == null) return Result.Fail("Нет такой карточки.");
            if (plot.Owner != seat) return Result.Fail("Запрещает только хозяин участка.");
            if (!plot.Guests.Contains(guest))
                return Result.Fail(string.Format("«{0}» тут и так не пускают.", visitor.Name));

            Remember("запрет на участок");
            plot.Guests.Remove(guest);
            return Commit(string.Format("{0}: «{1}» больше не строит на участке {2}.",
                At(seat).Name, visitor.Name, plot));
        }

        /// <summary>Разрешить соседу строить на всей своей земле разом.</summary>
        public Result AllowEverywhere(int seat, int guest, bool allowed = true)
        {
            Card owner = At(seat), visitor = At(guest);
            if (owner == null || visitor == null) return Result.Fail("Нет такой карточки.");
            if (guest == seat) return Result.Fail("Себе разрешать незачем.");

            var touched = new List<Plot>();
            foreach (Plot plot in _plots)
            {
                if (plot.Owner != seat) continue;
                if (plot.Guests.Contains(guest) == allowed) continue;
                touched.Add(plot);
            }
            if (touched.Count == 0)
                return Result.Fail(allowed
                    ? "Все твои участки для него уже открыты."
                    : "Он и так нигде у тебя не строит.");

            Remember(allowed ? "разрешение на всю землю" : "запрет на всю землю");
            foreach (Plot plot in touched)
            {
                if (allowed) plot.Guests.Add(guest);
                else plot.Guests.Remove(guest);
            }

            return Commit(string.Format(allowed
                ? "{0}: «{1}» разрешено строить на всей его земле — участков {2}."
                : "{0}: «{1}» больше не строит на его земле — участков {2}.",
                owner.Name, visitor.Name, touched.Count));
        }

        /// <summary>Клетка, в которую попала точка, — для понятных сообщений.</summary>
        static string Cell(Spot spot) =>
            "(" + (int)Math.Floor(spot.X / Plot.Side) + "; " +
                  (int)Math.Floor(spot.Z / Plot.Side) + ")";

        /// <summary>Сколько участков у карточки.</summary>
        public int PlotsOf(int seat)
        {
            int count = 0;
            foreach (Plot plot in _plots)
                if (plot.Owner == seat) count++;
            return count;
        }

        /// <summary>Купить участок 1×1 у продавца.</summary>
        public Result BuyPlot(int seat, int x, int z)
        {
            if (!Started) return NotYet();
            Card buyer = At(seat);
            if (buyer == null) return Result.Fail("Нет такой карточки.");

            Plot taken = PlotAt(x, z);
            if (taken != null)
                return Result.Fail(string.Format("Участок {0} уже у «{1}».",
                    taken, At(taken.Owner).Name));

            int price = Settings.PlotPrice;
            if (buyer.Balance < price) return NotEnough(buyer, price);

            Remember("покупка участка");
            buyer.Balance -= price;
            _plots.Add(new Plot(x, z, seat));

            if (buyer == PlotSeller)
            {
                // Продавец берёт себе: платит, но деньги себе не возвращает —
                // иначе участок достался бы даром.
                return Commit(string.Format("{0} взял себе участок {1} за {2} (деньги ушли из игры)",
                    buyer.Name, new Plot(x, z, seat), Money.Format(price)));
            }
            PlotSeller.Balance += price;
            return Commit(string.Format("{0} купил у {1} участок {2} за {3}",
                buyer.Name, PlotSeller.Name, new Plot(x, z, seat), Money.Format(price)));
        }

        /// <summary>Продать свой участок обратно за половину цены.</summary>
        public Result SellPlot(int seat, int x, int z)
        {
            Card owner = At(seat);
            if (owner == null) return Result.Fail("Нет такой карточки.");

            Plot plot = PlotAt(x, z);
            if (plot == null) return Result.Fail("Тут ничей участок, продавать нечего.");
            if (plot.Owner != seat)
                return Result.Fail(string.Format("Участок {0} принадлежит «{1}».",
                    plot, At(plot.Owner).Name));

            // Стартовый надел достался даром — продавать его значило бы
            // делать деньги из воздуха.
            if (plot.Gifted)
                return Result.Fail(string.Format(
                    "Участок {0} — стартовая земля, её не продают.", plot));

            int refund = (int)(Settings.PlotPrice * Settings.SellRate);
            Remember("продажа участка");
            _plots.Remove(plot);
            owner.Balance += refund;
            return Commit(string.Format("{0} продал участок {1} за {2}",
                owner.Name, plot, Money.Format(refund)));
        }

        // ------------------------------------------------------------------ стол

        /// <summary>Положить брусок из руки на стол — плашмя, на бок или торчком.</summary>
        public Result PlaceDomino(int seat, Spot spot, int yaw, Pose pose = Pose.Flat) =>
            PlaceThing(seat, Kind.Brick, spot, yaw, pose);

        /// <summary>
        /// Выложить на стол любой предмет из руки.
        ///
        /// Брусок, плита, столб — всё кладётся одинаково: на свою землю, с
        /// поворотом и положением, а в занятое место — сверху.
        /// </summary>
        public Result PlaceThing(int seat, Kind kind, Spot spot, int yaw,
                                 Pose pose = Pose.Flat)
        {
            if (!Started) return NotYet();
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");

            Thing thing = Stuffs.Get(kind);
            if (card.Has(kind) < 1)
                return Result.Fail(string.Format("У «{0}» не осталось: {1}.",
                    card.Name, thing.Name.ToLowerInvariant()));

            // Строить можно где угодно на своей земле — но только на своей.
            string forbidden = WhyNotHere(seat, spot);
            if (forbidden != null) return Result.Fail(forbidden);

            // Место занято, только если внизу. Сверху предмет ложится на
            // другой — так и строится башня.
            Placed under = PieceAt(spot);
            int level = under == null ? 0 : under.Level + 1;

            Remember("выкладка предмета");
            card.Hand[(int)kind] -= 1;
            var piece = new Placed(_nextPiece++, seat, spot,
                                   ((yaw % 360) + 360) % 360, pose, level, kind);
            _table.Add(piece);

            return Commit(string.Format("{0} поставил {1}. На руках {2}.",
                card.Name, piece, card.Has(kind)));
        }

        /// <summary>
        /// Забрать свой брусок по его номеру.
        ///
        /// Именно так снимает мышь: она наводится на конкретный брусок, а по
        /// одному месту их может быть несколько друг на друге — и снимался бы
        /// верхний вместо того, на который навели.
        /// </summary>
        public Result PickUpPiece(int seat, int id)
        {
            foreach (Placed piece in _table)
                if (piece.Id == id) return TakeBack(seat, piece);
            return Result.Fail("Такого бруска на столе нет.");
        }

        /// <summary>Брусок по его номеру, или null.</summary>
        public Placed TableById(int id)
        {
            foreach (Placed piece in _table)
                if (piece.Id == id) return piece;
            return null;
        }

        /// <summary>Забрать свой брусок обратно в руку — верхний в этом месте.</summary>
        public Result PickUpDomino(int seat, Spot spot)
        {
            Placed piece = PieceAt(spot);
            if (piece == null) return Result.Fail("Тут ничего не лежит.");
            return TakeBack(seat, piece);
        }

        Result TakeBack(int seat, Placed piece)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (piece.Seat != seat)
                return Result.Fail(string.Format("Этот брусок поставил {0} — не трогай чужое.",
                    At(piece.Seat).Name));

            Remember("возврат предмета");
            _table.Remove(piece);
            card.Hand[(int)piece.Kind] += 1;
            return Commit(string.Format("{0} забрал {1} обратно. На руках {2}.",
                card.Name, Stuffs.Get(piece.Kind).Name.ToLowerInvariant(),
                card.Has(piece.Kind)));
        }

        /// <summary>
        /// Самый верхний брусок в этой точке, или null.
        ///
        /// Берём верхний, потому что бруски кладутся друг на друга: снимают
        /// всегда верхний, а новый ложится поверх него.
        /// </summary>
        public Placed PieceAt(Spot spot)
        {
            Placed top = null;
            foreach (Placed piece in _table)
            {
                if (piece.Spot.DistanceTo(spot) >= piece.Reach * 0.9) continue;
                if (top == null || piece.Level > top.Level) top = piece;
            }
            return top;
        }

        /// <summary>Сколько брусков лежит в этой точке — высота башни.</summary>
        public int TowerAt(Spot spot)
        {
            Placed top = PieceAt(spot);
            return top == null ? 0 : top.Level + 1;
        }

        /// <summary>
        /// Брусок съехал сам — записать, где он теперь лежит.
        ///
        /// Это не ход: башня рассыпалась по своим законам, отменять тут
        /// нечего, поэтому ни снимка, ни записи в ленту.
        /// </summary>
        public void Settle(int index, Spot where, int level)
        {
            if (index < 0 || index >= _table.Count) return;
            Placed was = _table[index];
            _table[index] = new Placed(was.Id, was.Seat, where, was.Yaw, was.Pose,
                                       Math.Max(0, level), was.Kind);
        }

        /// <summary>Самая высокая башня на столе, в ярусах.</summary>
        public int Height
        {
            get
            {
                int best = 0;
                foreach (Placed piece in _table)
                    if (piece.Level + 1 > best) best = piece.Level + 1;
                return best;
            }
        }

        // ------------------------------------------------------------------ фото

        public Result SetPhoto(int seat, byte[] jpeg)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");

            Remember("фото");
            card.Photo = jpeg != null && jpeg.Length > 0 ? jpeg : null;
            return Commit(string.Format("{0}: фото {1}", card.Name,
                card.Photo == null ? "убрано" : "обновлено"));
        }

        /// <summary>Сменить цвет игрока — тот, что стоит в середине марки.</summary>
        public Result SetColour(int seat, int colour)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");

            colour = Palette.Wrap(colour);
            if (colour == card.Colour) return Result.Fail("Этот цвет уже стоит.");

            Remember("цвет");
            card.Colour = colour;
            return Commit(string.Format("{0}: цвет марки — {1}",
                card.Name, Palette.Name(colour)));
        }

        // ------------------------------------------------------------------ дела

        int _nextTrade;
        int _nextWorker;
        int _nextPiece;

        public Trade TradeById(int id)
        {
            foreach (Trade trade in _trades)
                if (trade.Id == id) return trade;
            return null;
        }

        /// <summary>Дела одной карточки.</summary>
        public List<Trade> TradesOf(int seat)
        {
            var found = new List<Trade>();
            foreach (Trade trade in _trades)
                if (trade.Owner == seat) found.Add(trade);
            return found;
        }

        /// <summary>
        /// Сколько дел карточка ещё откроет даром.
        ///
        /// Обязательные дела достались по выбору на экране создания и
        /// бесплатных мест не занимают — иначе тот, кому досталось два,
        /// платил бы за собственное дело, а сосед открывал бы даром.
        /// </summary>
        public int FreeTradesLeft(int seat)
        {
            int own = 0;
            foreach (Trade trade in _trades)
                if (trade.Owner == seat && !trade.IsMandatory) own++;
            return Math.Max(0, Settings.StartTrades - own);
        }

        /// <summary>Кто ведёт такое дело. null — никто.</summary>
        public Trade TradeOfKind(TradeKind kind)
        {
            foreach (Trade trade in _trades)
                if (trade.Kind == kind) return trade;
            return null;
        }

        /// <summary>
        /// Открыть своё дело. Первые Settings.StartTrades — даром, дальше за
        /// деньги: дело — такая же покупка, как бизнес.
        ///
        /// Название и описание пишет сам хозяин: это его услуга, банк в неё
        /// не лезет и цену ей не назначает.
        /// </summary>
        public Result OpenTrade(int seat, TradeKind kind, string name, string text, int price)
        {
            if (!Started) return NotYet();
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (price < 0) return Result.Fail("Цена услуги не может быть отрицательной.");

            if (kind != TradeKind.Custom && TradeOfKind(kind) != null)
                return Result.Fail(string.Format("«{0}» уже кто-то ведёт.",
                    TradeKinds.Name((int)kind)));

            int cost = FreeTradesLeft(seat) > 0 ? 0 : Settings.TradePrice;
            if (card.Balance < cost) return NotEnough(card, cost);

            string title = string.IsNullOrWhiteSpace(name)
                ? TradeKinds.Name((int)kind) : name.Trim();
            string about = string.IsNullOrWhiteSpace(text)
                ? TradeKinds.Text((int)kind) : text.Trim();

            Remember("открытие дела");
            card.Balance -= cost;
            var trade = new Trade(_nextTrade++, seat, kind, title, about, price);
            _trades.Add(trade);

            return Commit(cost > 0
                ? string.Format("{0} открыл дело «{1}» за {2}. {3}",
                    card.Name, title, Money.Format(cost), trade)
                : string.Format("{0} открыл дело «{1}». {2}", card.Name, title, trade));
        }

        /// <summary>Закрыть своё дело. Обязательное закрыть нельзя — без него
        /// за столом станет некому работать.</summary>
        public Result CloseTrade(int seat, int tradeId)
        {
            Card card = At(seat);
            Trade trade = TradeById(tradeId);
            if (card == null || trade == null) return Result.Fail("Нет такого дела.");
            if (trade.Owner != seat)
                return Result.Fail(string.Format("Дело ведёт {0} — закрывать ему.",
                    At(trade.Owner).Name));
            if (trade.IsMandatory)
                return Result.Fail("Обязательное дело не закрывают — его передают.");

            Remember("закрытие дела");
            _trades.Remove(trade);
            foreach (Worker worker in _workers)          // работники остаются без дела
                if (worker.Trade == tradeId) worker.Trade = Worker.NoTrade;

            return Commit(string.Format("{0} закрыл дело «{1}».", card.Name, trade.Name));
        }

        /// <summary>Передать дело другой карточке. Так обязательное дело
        /// переходит, когда хозяин больше не тянет.</summary>
        public Result HandTrade(int seat, int tradeId, int to)
        {
            Trade trade = TradeById(tradeId);
            Card taker = At(to);
            if (trade == null || taker == null) return Result.Fail("Нет такого дела.");
            if (trade.Owner != seat) return Result.Fail("Передавать может только хозяин.");
            if (trade.Owner == to) return Result.Fail("Оно и так его.");

            Remember("передача дела");
            string was = At(trade.Owner).Name;
            trade.Owner = to;
            return Commit(string.Format("Дело «{0}»: {1} → {2}", trade.Name, was, taker.Name));
        }

        /// <summary>Хозяин ставит свою цену.</summary>
        public Result SetTradePrice(int seat, int tradeId, int price)
        {
            Trade trade = TradeById(tradeId);
            if (trade == null) return Result.Fail("Нет такого дела.");
            if (trade.Owner != seat) return Result.Fail("Цену ставит хозяин дела.");
            if (price < 0) return Result.Fail("Цена не может быть отрицательной.");

            Remember("цена услуги");
            trade.Price = price;
            return Commit(string.Format("«{0}»: цена теперь {1}",
                trade.Name, Money.Format(trade.PriceNow)));
        }

        /// <summary>Своя акция хозяина — скидка в процентах на его услугу.
        /// Общая акция банка сюда не мешается.</summary>
        public Result SetTradeDiscount(int seat, int tradeId, int discount)
        {
            Trade trade = TradeById(tradeId);
            if (trade == null) return Result.Fail("Нет такого дела.");
            if (trade.Owner != seat) return Result.Fail("Акцию объявляет хозяин дела.");
            if (discount < 0 || discount > Trade.MaxDiscount)
                return Result.Fail("Скидка бывает от 0 до 100 процентов.");

            Remember("акция хозяина");
            trade.Discount = discount;
            return Commit(discount == 0
                ? string.Format("«{0}»: скидка снята, цена {1}",
                    trade.Name, Money.Format(trade.Price))
                : string.Format("«{0}»: скидка {1}% — {2} вместо {3}",
                    trade.Name, discount, Money.Format(trade.PriceNow), Money.Format(trade.Price)));
        }

        /// <summary>
        /// Воспользоваться чужой услугой: деньги со счёта покупателя уходят
        /// хозяину дела.
        ///
        /// Что именно сделано — дело живых людей за столом; игра считает
        /// деньги и ведёт запись. Только продажа брусков разбирается сама:
        /// брусок и правда переходит с руки на руку.
        /// </summary>
        public Result UseService(int buyerSeat, int tradeId)
        {
            if (!Started) return NotYet();
            Card buyer = At(buyerSeat);
            Trade trade = TradeById(tradeId);
            if (buyer == null || trade == null) return Result.Fail("Нет такой услуги.");
            if (trade.Owner == buyerSeat) return Result.Fail("Себе услугу не продают.");

            Card owner = At(trade.Owner);
            int price = trade.PriceNow;
            if (buyer.Balance < price) return NotEnough(buyer, price);

            if (trade.Kind == TradeKind.Dominoes && owner.Dominoes < 1)
                return Result.Fail(string.Format("У «{0}» нет брусков на руках.", owner.Name));

            Remember("услуга");
            buyer.Balance -= price;
            owner.Balance += price;
            trade.Sold += 1;

            string extra = "";
            if (trade.Kind == TradeKind.Dominoes)
            {
                owner.Dominoes -= 1;
                buyer.Dominoes += 1;
                extra = " Брусок передан.";
            }

            return Commit(string.Format("{0} → {1}: «{2}» за {3}.{4}",
                buyer.Name, owner.Name, trade.Name, Money.Format(price), extra));
        }

        // -------------------------------------------------------------- работники

        public Worker WorkerById(int id)
        {
            foreach (Worker worker in _workers)
                if (worker.Id == id) return worker;
            return null;
        }

        public List<Worker> WorkersOf(int seat)
        {
            var found = new List<Worker>();
            foreach (Worker worker in _workers)
                if (worker.Seat == seat) found.Add(worker);
            return found;
        }

        /// <summary>Нанять человечка. Пока он без дела и без снаряжения.</summary>
        public Result HireWorker(int seat, string name = null)
        {
            if (!Started) return NotYet();
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");

            int cost = Settings.WorkerPrice;
            if (card.Balance < cost) return NotEnough(card, cost);

            Remember("наём работника");
            card.Balance -= cost;
            string title = string.IsNullOrWhiteSpace(name)
                ? "Работник " + (WorkersOf(seat).Count + 1) : name.Trim();
            _workers.Add(new Worker(_nextWorker++, seat, title));

            return Commit(string.Format("{0} нанял «{1}» за {2}.",
                card.Name, title, Money.Format(cost)));
        }

        /// <summary>Рассчитать работника. Половина найма возвращается,
        /// снаряжение уходит вместе с ним.</summary>
        public Result FireWorker(int seat, int workerId)
        {
            Card card = At(seat);
            Worker worker = WorkerById(workerId);
            if (card == null || worker == null) return Result.Fail("Нет такого работника.");
            if (worker.Seat != seat) return Result.Fail("Это чужой работник.");

            int refund = (int)(Settings.WorkerPrice * Settings.SellRate);

            Remember("расчёт работника");
            _workers.Remove(worker);
            card.Balance += refund;
            return Commit(string.Format("{0} рассчитал «{1}», вернулось {2}.",
                card.Name, worker.Name, Money.Format(refund)));
        }

        /// <summary>Поставить работника на дело. tradeId = Worker.NoTrade — снять.</summary>
        public Result AssignWorker(int seat, int workerId, int tradeId)
        {
            Card card = At(seat);
            Worker worker = WorkerById(workerId);
            if (card == null || worker == null) return Result.Fail("Нет такого работника.");
            if (worker.Seat != seat) return Result.Fail("Это чужой работник.");

            if (tradeId == Worker.NoTrade)
            {
                Remember("снятие с дела");
                worker.Trade = Worker.NoTrade;
                return Commit(string.Format("«{0}» снят с дела.", worker.Name));
            }

            Trade trade = TradeById(tradeId);
            if (trade == null) return Result.Fail("Нет такого дела.");
            if (trade.Owner != seat)
                return Result.Fail(string.Format("Дело ведёт {0} — туда своего не поставишь.",
                    At(trade.Owner).Name));

            Remember("работник на дело");
            worker.Trade = tradeId;
            return Commit(string.Format("«{0}» встал на дело «{1}».", worker.Name, trade.Name));
        }

        /// <summary>Поставить работника на стол или убрать со стола.</summary>
        public Result MoveWorker(int seat, int workerId, Spot spot, bool onTable = true)
        {
            Worker worker = WorkerById(workerId);
            if (worker == null) return Result.Fail("Нет такого работника.");
            if (worker.Seat != seat) return Result.Fail("Это чужой работник.");

            // На чужую землю человечка не поставишь — как и брусок.
            if (onTable)
            {
                string forbidden = WhyNotHere(seat, spot);
                if (forbidden != null) return Result.Fail(forbidden);
            }

            Remember("работник на столе");
            worker.Where = spot;
            worker.OnTable = onTable;
            return Commit(onTable
                ? string.Format("«{0}» стоит в {1}.", worker.Name, spot)
                : string.Format("«{0}» убран со стола.", worker.Name));
        }

        // ------------------------------------------------------------ лавка банка

        /// <summary>
        /// Есть ли у карточки работник на деле, под которое идёт предмет.
        ///
        /// Работник тут не хозяин вещи, а причина, по которой её продают: без
        /// человека на деле банку некому её отпускать.
        /// </summary>
        public Worker WhoNeeds(int seat, Kind kind)
        {
            TradeKind under = Stuffs.Get(kind).ForKind;

            foreach (Worker worker in _workers)
            {
                if (worker.Seat != seat || worker.Trade == Worker.NoTrade) continue;
                Trade trade = TradeById(worker.Trade);
                if (trade != null && trade.Kind == under) return worker;
            }
            return null;
        }

        /// <summary>Что карточке сейчас продадут: предметы под её дела.</summary>
        public List<Kind> GoodsFor(int seat)
        {
            var found = new List<Kind>();
            foreach (Thing thing in Stuffs.All)
                if (WhoNeeds(seat, thing.Kind) != null) found.Add(thing.Kind);
            return found;
        }

        /// <summary>
        /// Купить предметы у банка — сколько угодно за раз.
        ///
        /// Продают только под работника на подходящем деле: без такого
        /// работника вещь некому принять и некуда пустить.
        /// </summary>
        public Result BuyThing(int seat, Kind kind, int count = 1)
        {
            if (!Started) return NotYet();
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (count <= 0) return Result.Fail("Сколько штук берём?");

            Thing thing = Stuffs.Get(kind);
            Worker worker = WhoNeeds(seat, kind);
            if (worker == null)
                return Result.Fail(string.Format(
                    "«{0}» продают под работника на деле «{1}» — поставь человека.",
                    thing.Name, TradeKinds.Name((int)thing.ForKind)));

            int price = thing.Price * count;
            if (card.Balance < price) return NotEnough(card, price);

            Remember("покупка у банка");
            card.Balance -= price;
            card.Hand[(int)kind] += count;

            return Commit(string.Format("{0} купил у банка {1} × {2} за {3}. На руках {4}.",
                card.Name, thing.Name.ToLowerInvariant(), count,
                Money.Format(price), card.Has(kind)));
        }

        /// <summary>Сдать предметы обратно банку за половину.</summary>
        public Result SellThing(int seat, Kind kind, int count = 1)
        {
            Card card = At(seat);
            if (card == null) return Result.Fail("Нет такой карточки.");
            if (count <= 0) return Result.Fail("Сколько штук сдаём?");

            Thing thing = Stuffs.Get(kind);
            if (card.Has(kind) < count)
                return Result.Fail(string.Format("У «{0}» столько нет: {1} шт.",
                    card.Name, card.Has(kind)));

            int refund = (int)(thing.Price * Settings.SellRate) * count;

            Remember("возврат банку");
            card.Hand[(int)kind] -= count;
            card.Balance += refund;

            return Commit(string.Format("{0} сдал {1} × {2} за {3}.",
                card.Name, thing.Name.ToLowerInvariant(), count, Money.Format(refund)));
        }

        // ------------------------------------------------------------ акции и дни

        public Result SetPromo(int index)
        {
            if (index < 0 || index >= Promos.All.Length) return Result.Fail("Нет такой акции.");
            if (index == PromoIndex) return Result.Fail("Эта акция уже идёт.");

            Remember("акция");
            PromoIndex = index;
            Promo promo = Promos.Get(index);
            return Commit(index == Promos.None
                ? "АКЦИЯ отменена"
                : string.Format("АКЦИЯ объявлена: «{0}» — {1}", promo.Name, promo.Text));
        }

        public Result RollPromo()
        {
            Remember("акция");
            PromoIndex = Promos.Roll(PromoIndex, _random);
            Promo promo = Promos.Get(PromoIndex);
            return Commit(string.Format("АКЦИЯ выпала: «{0}» — {1}", promo.Name, promo.Text));
        }

        /// <summary>Следующий день. Акция действует на выплату этого дня и снимается.</summary>
        public Result NextDay()
        {
            if (!Started) return NotYet();
            Remember("смена дня");
            Promo promo = Promos.Get(PromoIndex);
            bool hadPromo = PromoIndex != Promos.None;
            Day += 1;
            PromoIndex = Promos.None;
            string ended = hadPromo ? string.Format(" Акция «{0}» закончилась.", promo.Name) : "";

            if (!Settings.IsPayday(Day))
                return Commit(string.Format("День {0}: не день выплаты, до неё {1} дн.{2}",
                    Day, Settings.DaysLeft(Day), ended));

            bool boosted = promo.Target == PromoTarget.Payout;
            var paid = new List<string>();
            foreach (Card card in _cards)
            {
                long income = IncomeOf(card);
                if (boosted) income = promo.Apply(income);
                if (income <= 0) continue;
                card.Balance += (int)income;
                paid.Add(card.Name + " +" + Money.Format(income));
            }

            string mark = boosted ? " (" + promo.Text + ")" : "";
            return Commit(paid.Count > 0
                ? string.Format("День {0} — выплата{1}: {2}.{3}", Day, mark, string.Join(", ", paid), ended)
                : string.Format("День {0} — выплата{1}, но получать некому.{2}", Day, mark, ended));
        }

        /// <summary>Промотать дни до ближайшей выплаты.</summary>
        public Result SkipToPayday()
        {
            int days = Settings.DaysLeft(Day);
            for (int i = 0; i < days; i++) NextDay();
            return Result.Done(string.Format("Время промотано на {0} дн. до выплаты.", days));
        }

        // ---------------------------------------------------------------- отмена

        sealed class Snapshot
        {
            public string What;
            public int Day, Stock, Promo;
            public int[] Balance, Cash, Businesses, Colour;
            public int[][] Hand;          // что у кого на руках, по предметам
            public byte[][] Photo;
            public Placed[] Table;
            public Plot[] Plots;
            public Trade[] Trades;
            public Worker[] Workers;
            public int NextTrade, NextWorker, NextPiece;
        }

        Snapshot Take(string what)
        {
            int count = _cards.Count;
            var shot = new Snapshot
            {
                What = what,
                Day = Day,
                Stock = Stock,
                Promo = PromoIndex,
                Balance = new int[count],
                Cash = new int[count],
                Businesses = new int[count],
                Hand = new int[count][],
                Colour = new int[count],
                Photo = new byte[count][],
                Table = _table.ToArray(),
                Plots = Copies(_plots),
                // Дела и работники меняются на месте, поэтому в снимок кладём
                // копии — иначе отмена вернула бы те же самые изменённые.
                Trades = Copies(_trades),
                Workers = Copies(_workers),
                NextTrade = _nextTrade,
                NextWorker = _nextWorker,
                NextPiece = _nextPiece,
            };
            for (int i = 0; i < count; i++)
            {
                shot.Balance[i] = _cards[i].Balance;
                shot.Cash[i] = _cards[i].Cash;
                shot.Businesses[i] = _cards[i].Businesses;
                shot.Hand[i] = (int[])_cards[i].Hand.Clone();
                shot.Colour[i] = _cards[i].Colour;
                shot.Photo[i] = _cards[i].Photo;
            }
            return shot;
        }

        void Restore(Snapshot shot)
        {
            Day = shot.Day;
            Stock = shot.Stock;
            PromoIndex = shot.Promo;
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].Balance = shot.Balance[i];
                _cards[i].Cash = shot.Cash[i];
                _cards[i].Businesses = shot.Businesses[i];
                Array.Copy(shot.Hand[i], _cards[i].Hand, _cards[i].Hand.Length);
                _cards[i].Colour = shot.Colour[i];
                _cards[i].Photo = shot.Photo[i];
            }
            _table.Clear();
            _table.AddRange(shot.Table);
            _plots.Clear();
            foreach (Plot plot in shot.Plots) _plots.Add(plot.Copy());

            _trades.Clear();
            foreach (Trade trade in shot.Trades) _trades.Add(trade.Copy());
            _workers.Clear();
            foreach (Worker worker in shot.Workers) _workers.Add(worker.Copy());
            _nextTrade = shot.NextTrade;
            _nextWorker = shot.NextWorker;
            _nextPiece = shot.NextPiece;
        }

        static Plot[] Copies(List<Plot> plots)
        {
            var copy = new Plot[plots.Count];
            for (int i = 0; i < plots.Count; i++) copy[i] = plots[i].Copy();
            return copy;
        }

        static Trade[] Copies(List<Trade> trades)
        {
            var copy = new Trade[trades.Count];
            for (int i = 0; i < trades.Count; i++) copy[i] = trades[i].Copy();
            return copy;
        }

        static Worker[] Copies(List<Worker> workers)
        {
            var copy = new Worker[workers.Count];
            for (int i = 0; i < workers.Count; i++) copy[i] = workers[i].Copy();
            return copy;
        }

        void Remember(string what) => _undo.Add(Take(what));

        Result Commit(string message)
        {
            _redo.Clear();          // новая операция обрывает ветку повтора
            Log(message);
            return Result.Done(message);
        }

        public Result Undo()
        {
            if (_undo.Count == 0) return Result.Fail("Отменять нечего.");
            Snapshot shot = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(Take(shot.What));
            Restore(shot);
            string message = "ОТМЕНА: " + shot.What;
            Log(message);
            return Result.Done(message);
        }

        public Result Redo()
        {
            if (_redo.Count == 0) return Result.Fail("Возвращать нечего.");
            Snapshot shot = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(Take(shot.What));
            Restore(shot);
            string message = "ОТМЕНА ОТМЕНЫ: " + shot.What;
            Log(message);
            return Result.Done(message);
        }

        // ---------------------------------------------------------------- служба

        Result NotEnough(Card card, long need) =>
            Result.Fail(string.Format("Нужно {0}, а на «{1}» только {2}.",
                Money.Format(need), card.Name, Money.Format(card.Balance)));

        void Log(string message) => Logged?.Invoke("д." + Day + " • " + message);
    }
}
