using System;
using System.Collections.Generic;
using System.Text;
using Cards.Core;

namespace Cards.Shell
{
    /// <summary>
    /// Консольная версия игры. Все правила живут в Cards.Core и про консоль
    /// ничего не знают — этот файл только спрашивает и печатает.
    /// </summary>
    public static class Program
    {
        static Game _game;
        static int _seat;                       // чьей карточкой играем сейчас
        static readonly List<string> _log = new List<string>();

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try { Console.InputEncoding = Encoding.UTF8; } catch { /* не всякий терминал даёт */ }

            foreach (string arg in args)
                if (arg == "--selftest") return SelfTest.Run();

            _game = Setup();
            if (_game == null) return 1;
            _game.Logged += line => { _log.Add(line); if (_log.Count > 200) _log.RemoveAt(0); };

            while (true)
            {
                DrawState();
                Console.Write("\nчто делаем? ");
                string input = Console.ReadLine();
                if (input == null) return 0;
                input = input.Trim();
                if (input.Length == 0) continue;
                if (input == "0") { Console.WriteLine("\nПока."); return 0; }
                Handle(input);
            }
        }

        // --------------------------------------------------------------- начало

        static Game Setup()
        {
            Console.WriteLine("=== КАРТОЧКИ ===");
            Console.WriteLine("Пустой ответ — оставить как предложено.\n");

            Settings settings = Settings.Default;
            int players = AskNumber("Игроков", 3);
            settings.StartBalance = AskNumber("Стартовый баланс", settings.StartBalance);
            settings.BusinessPrice = AskNumber("Цена бизнеса", settings.BusinessPrice);
            settings.BusinessIncome = AskNumber("Доход бизнеса за выплату", settings.BusinessIncome);
            settings.BusinessPeriod = AskNumber("Бизнес платит раз в (дней)", settings.BusinessPeriod);
            settings.DominoStart = AskNumber("Брусков на руки", settings.DominoStart);
            settings.DominoPrice = AskNumber("Цена бруска", settings.DominoPrice);
            settings.DaySeconds = 0;            // в консоли дни только вручную

            var names = new List<string>();
            for (int seat = 0; seat < players; seat++)
                names.Add(AskText("Имя карточки " + (seat + 1) + " (чип " + seat + ")",
                                  "Игрок " + (seat + 1)));

            Console.WriteLine();
            for (int seat = 0; seat < names.Count; seat++)
                Console.WriteLine("  " + seat + " — " + names[seat]);
            settings.Seller = AskNumber("Кто продавец брусков (номер)", 0);

            Game game = Game.Create(settings, names, out string problem);
            if (game == null)
            {
                Console.WriteLine("\nНе выходит: " + problem);
                return null;
            }
            return game;
        }

        // ----------------------------------------------------------------- показ

        static void DrawState()
        {
            Console.WriteLine();
            Console.WriteLine(new string('─', 74));

            Settings settings = _game.Settings;
            int left = settings.DaysLeft(_game.Day);
            Promo promo = Promos.Get(_game.PromoIndex);
            Console.WriteLine("ДЕНЬ {0}   {1}   Кучка «{2}»: {3} шт. по {4}",
                _game.Day,
                left > 1 ? "(выплата через " + left + " дн.)" : "(выплата завтра)",
                _game.Seller.Name, _game.Stock, Money.Format(_game.DominoPrice()));
            Console.WriteLine("АКЦИЯ: {0}",
                _game.PromoIndex == Promos.None ? "нет" : promo.Name + " — " + promo.Text);
            Console.WriteLine();

            Console.WriteLine("{0,-3} {1,-16} {2,13} {3,11} {4,7} {5,8} {6,13}",
                "№", "карточка", "счёт", "наличка", "бизн.", "домин.", "след.бизнес");
            foreach (Card card in _game.Cards)
            {
                bool mine = card.Seat == _seat;
                bool seller = card.Seat == settings.Seller;
                Console.WriteLine("{0,-3} {1,-16} {2,13} {3,11} {4,7} {5,8} {6,13}",
                    (mine ? ">" : " ") + card.Seat,
                    card.Name + (seller ? " ★" : ""),
                    Money.Format(card.Balance), Money.Format(card.Cash),
                    card.Businesses, card.Dominoes,
                    Money.Format(_game.PriceFor(card)));
            }

            if (_game.Table.Count > 0)
                Console.WriteLine("\nНа столе брусков: {0}, высота башни {1}",
                    _game.Table.Count, _game.Height);

            Console.WriteLine("\nпоследнее:");
            for (int i = Math.Max(0, _log.Count - 4); i < _log.Count; i++)
                Console.WriteLine("  " + _log[i]);

            Console.WriteLine();
            Console.WriteLine("1 перевести   2 в наличку   3 добавить    4 убрать деньги");
            Console.WriteLine("5 наличкой    6 куп.бизнес  7 прод.бизнес 8 бизнесы на сумму");
            Console.WriteLine("9 бруски   10 выложить   11 забрать    12 стол");
            Console.WriteLine("13 день       14 скип       15 акция      16 случайная акция");
            Console.WriteLine("17 чип        18 сменить карточку (сейчас {0})   19 марки", _seat);
            Console.WriteLine("20 дела       21 услуга     22 своё дело  23 цена/акция дела");
            Console.WriteLine("24 работники  25 нанять     26 на дело    27 лавка банка");
            Console.WriteLine("28 купить участок  29 пустить на землю  30 выгнать с земли");
            Console.WriteLine("31 закупить в кучку  32 сдать в кучку  33 собрать бота  34 разобрать бота");
            Console.WriteLine("35 иски       36 подать иск 37 решить      38 отказать");
            Console.WriteLine("39 подсказать 40 согласен разбирать");
            Console.WriteLine("41 выгнать из игры   42 вернуть за стол");
            Console.WriteLine("u отмена ({0})   r повтор ({1})   0 выход",
                _game.UndoDepth, _game.RedoDepth);
        }

        // -------------------------------------------------------------- действия

        static void Handle(string input)
        {
            switch (input.ToLowerInvariant())
            {
                case "1": Show(_game.Transfer(_seat, AskSeat("Кому"), AskNumber("Сколько", 100))); break;
                case "2": Show(_game.CashOut(_seat, AskNumber("Сколько", 100))); break;
                case "3": Show(_game.AddMoney(_seat, AskNumber("Сколько", 100))); break;
                case "4": Show(_game.RemoveMoney(_seat, AskNumber("Сколько", 100))); break;
                case "5": Show(_game.PayCash(_seat, AskSeat("Кому"), AskNumber("Сколько", 100))); break;
                case "6": Show(_game.BuyBusiness(_seat, AskNumber("Сколько штук", 1))); break;
                case "7": Show(_game.SellBusiness(_seat, AskNumber("Сколько штук", 1))); break;
                case "8": Show(_game.BuyBusinessForSum(_seat, AskNumber("На какую сумму", 100))); break;
                case "9": Show(_game.BuyDominoes(_seat, AskNumber("Сколько штук", 1))); break;
                case "10":
                    DrawHand();
                    Show(_game.PlaceThing(_seat,
                        Stuffs.Wrap(AskNumber("Что кладём (номер)", 0)),
                        new Spot(AskNumber("X", 0), AskNumber("Z", 0)),
                        AskNumber("Поворот (0/90/180/270)", 0),
                        Poses.Wrap(AskNumber("Как (0 лёжа, 1 на боку, 2 торчком)", 0))));
                    break;
                case "11":
                    Show(_game.PickUpDomino(_seat,
                        new Spot(AskNumber("X", 0), AskNumber("Z", 0))));
                    break;
                case "12": DrawTable(); break;
                case "13": Show(_game.NextDay()); break;
                case "14": Show(_game.SkipToPayday()); break;
                case "15": Show(_game.SetPromo(AskPromo())); break;
                case "16": Show(_game.RollPromo()); break;
                case "17": DrawChip(AskNumber("Номер чипа", _seat)); break;
                case "18": _seat = AskSeat("Играем карточкой"); break;
                case "19": DrawMarks(); break;
                case "20": DrawTrades(); break;
                case "21": Show(_game.UseService(_seat, AskTrade("Чьей услугой"))); break;
                case "22": OpenTrade(); break;
                case "23": TuneTrade(); break;
                case "24": DrawWorkers(); break;
                case "25": Show(_game.HireWorker(_seat, AskText("Имя работника", ""))); break;
                case "26": AssignWorker(); break;
                case "27": BuyItem(); break;
                case "28":
                    Show(_game.BuyPlot(_seat, AskNumber("Клетка X", 0), AskNumber("Клетка Z", 0)));
                    break;
                case "29":
                    Show(_game.AllowEverywhere(_seat, AskSeat("Кого пускаем"), true));
                    break;
                case "30":
                    Show(_game.AllowEverywhere(_seat, AskSeat("Кого выгоняем"), false));
                    break;
                case "31":
                    Show(_game.BuyToStock(_seat, AskNumber("Сколько штук", 1)));
                    break;
                case "32":
                    Show(_game.SellDominoes(_seat, AskNumber("Сколько штук", 1)));
                    break;
                case "33":
                    Show(_game.MakeBot(_seat, AskNumber("Номер человечка", 0)));
                    break;
                case "34":
                    Show(_game.BreakBot(_seat, AskNumber("Номер бота", 0)));
                    break;
                case "35": DrawSuits(); break;
                case "36":
                    Show(_game.Sue(_seat, AskSeat("На кого"),
                                   AskNumber("Сколько просим", 100),
                                   AskText("Что случилось", "")));
                    break;
                case "37":
                    Show(_game.Decide(_seat, AskNumber("Номер иска", 0),
                                      AskSeat("Кто платит"),
                                      AskSeat("Кому платит (-1 — банку)"),
                                      AskNumber("Сколько присуждаем", 100),
                                      AskText("Объяснение суда", "")));
                    break;
                case "38":
                    Show(_game.Dismiss(_seat, AskNumber("Номер иска", 0)));
                    break;
                case "39":
                    Show(_game.Advise(_seat, AskNumber("Номер иска", 0),
                                      AskText("Что подсказываем", "")));
                    break;
                case "40":
                    Show(_game.Consent(_seat, AskNumber("Номер иска", 0)));
                    break;
                case "41":
                    Show(_game.Kick(_seat, AskSeat("Кого выгоняем")));
                    break;
                case "42":
                    Show(_game.Pardon(_seat, AskSeat("Кого возвращаем")));
                    break;
                case "u": Show(_game.Undo()); break;
                case "r": Show(_game.Redo()); break;
                default: Console.WriteLine("Не понял. Введи номер из списка."); break;
            }
        }

        /// <summary>Иски: кто на кого подал и чем кончилось.</summary>
        static void DrawSuits()
        {
            Card judge = _game.Judge, junior = _game.Junior;
            Console.WriteLine("\nСудит: {0}. Помощник: {1}.",
                judge == null ? "никто" : judge.Name,
                junior == null ? "не нужен, вас двое" : junior.Name);

            if (_game.Suits.Count == 0) { Console.WriteLine("Исков нет."); return; }

            foreach (Suit suit in _game.Suits)
            {
                Card who = _game.At(suit.Plaintiff);
                Card against = _game.At(suit.Against);
                Card payer = _game.At(suit.Payer);

                Console.WriteLine("  №{0} {1} → {2} · просят {3} · {4}",
                    suit.Id,
                    who == null ? "?" : who.Name,
                    against == null ? "на усмотрение суда" : against.Name,
                    Money.Format(suit.Amount),
                    suit.Closed
                        ? (payer == null
                            ? "отказано"
                            : "платит " + payer.Name + " " + Money.Format(suit.Awarded))
                        : suit.NeedsConsent ? "ждёт согласия второго судьи" : "ждёт решения");
                Console.WriteLine("        «" + suit.Story + "»");
                foreach (string advice in suit.Advice)
                    Console.WriteLine("        помощник: " + advice);
            }
        }

        static void DrawTable()
        {
            if (_game.Table.Count == 0) { Console.WriteLine("Стол пуст."); return; }
            Console.WriteLine("\nНа столе:");
            foreach (Placed piece in _game.Table)
                Console.WriteLine("  {0,-14} {1}, поворот {2}°",
                    _game.At(piece.Seat).Name, piece, piece.Yaw);
        }

        // ------------------------------------------------- дела и работники

        static void DrawTrades()
        {
            Console.WriteLine("\nДела за столом:");
            foreach (Trade trade in _game.Trades)
                Console.WriteLine("  {0,-3} {1,-14} {2}  ({3}){4}",
                    trade.Id, _game.At(trade.Owner).Name, trade, trade.Text,
                    trade.Owner == _seat ? "  ← моё" : "");
        }

        static void DrawWorkers()
        {
            List<Worker> mine = _game.WorkersOf(_seat);
            if (mine.Count == 0) { Console.WriteLine("Работников пока нет."); return; }

            Console.WriteLine("\nМои человечки:");
            foreach (Worker worker in mine)
            {
                Trade at = worker.Trade == Worker.NoTrade ? null : _game.TradeById(worker.Trade);
                Console.WriteLine("  {0,-3} {1,-14} {2}{3}", worker.Id, worker.Name,
                    at == null ? "без дела" : "дело «" + at.Name + "»",
                    worker.IsBot ? "  (бот)" : "");
            }
        }

        static void OpenTrade()
        {
            for (int kind = 0; kind < TradeKinds.Count; kind++)
                Console.WriteLine("   " + kind + " — " + TradeKinds.Name(kind));
            int pick = AskNumber("Какое дело", (int)TradeKind.Custom);

            string name = AskText("Название услуги", TradeKinds.Name(pick));
            string text = AskText("Что за неё делают", TradeKinds.Text(pick));
            int price = AskNumber("Твоя цена", TradeKinds.Price(pick));

            Show(_game.OpenTrade(_seat, (TradeKind)pick, name, text, price));
        }

        static void TuneTrade()
        {
            int id = AskTrade("Какое дело");
            Trade trade = _game.TradeById(id);
            if (trade == null) { Console.WriteLine("  нет такого дела"); return; }

            Show(_game.SetTradePrice(_seat, id, AskNumber("Цена", trade.Price)));
            Show(_game.SetTradeDiscount(_seat, id, AskNumber("Скидка, %", trade.Discount)));
        }

        static void AssignWorker()
        {
            DrawWorkers();
            int worker = AskNumber("Какой работник (номер)", 0);
            DrawTrades();
            int trade = AskNumber("На какое дело (-1 — снять)", Worker.NoTrade);
            Show(_game.AssignWorker(_seat, worker, trade));
        }

        static void BuyItem()
        {
            List<Kind> shelf = _game.GoodsFor(_seat);
            if (shelf.Count == 0)
            {
                Console.WriteLine("Банк ничего не предлагает: поставь работника на своё дело.");
                return;
            }

            Console.WriteLine("\nЛавка банка:");
            foreach (Kind good in shelf)
                Console.WriteLine("   {0} — {1}", (int)good, Stuffs.Get(good));

            Kind kind = Stuffs.Wrap(AskNumber("Какой предмет", (int)shelf[0]));
            Show(_game.BuyThing(_seat, kind, AskNumber("Сколько штук", 1)));
        }

        /// <summary>Что на руках: предметы, которых нет, не показываем.</summary>
        static void DrawHand()
        {
            Card card = _game.At(_seat);
            if (card == null) return;

            Console.WriteLine("\nНа руках у «{0}»:", card.Name);
            bool empty = true;
            foreach (Thing thing in Stuffs.All)
            {
                int count = card.Has(thing.Kind);
                if (count == 0) continue;
                empty = false;
                Console.WriteLine("   {0,-3} {1,-10} {2} шт.", (int)thing.Kind, thing.Name, count);
            }
            if (empty) Console.WriteLine("   пусто");
        }

        static int AskTrade(string question)
        {
            DrawTrades();
            return AskNumber(question, _game.Trades.Count > 0 ? _game.Trades[0].Id : 0);
        }

        /// <summary>Чип в консоли: буквы вместо цветов, углы — парой букв.</summary>
        static void DrawChip(int number)
        {
            if (number < 0 || number >= Chip.Capacity)
            {
                Console.WriteLine("Чипы бывают от 0 до " + (Chip.Capacity - 1));
                return;
            }
            string[] letters = { "К", "Ж", "З", "С", "Ф" };
            ChipCell[] cells = Chip.Encode(number);

            Console.WriteLine("\nЧип " + number + "   (К красный, Ж жёлтый, З зелёный, С синий, Ф фиолетовый)");
            for (int row = 0; row < Chip.Grid; row++)
            {
                var line = new StringBuilder("  ");
                for (int col = 0; col < Chip.Grid; col++)
                {
                    ChipCell cell = cells[Chip.Index(row, col)];
                    line.Append(cell.IsPair
                        ? letters[cell.First] + letters[cell.Second]
                        : " " + letters[cell.First]).Append("  ");
                }
                Console.WriteLine(line.ToString());
            }

            bool ok = Chip.TryDecode(cells, out int back);
            Console.WriteLine("  проверка чтения: " + (ok && back == number ? "сходится" : "ОШИБКА"));

            Card owner = _game.At(number);
            if (owner != null)
                Console.WriteLine("  карточка «{0}», серийный номер {1}", owner.Name, owner.SerialText);
        }

        /// <summary>Обе марки всех карточек — то, что печатается на картах.</summary>
        static void DrawMarks()
        {
            Console.WriteLine("\nМарки карточек:");
            Console.WriteLine("{0,-3} {1,-16} {2,-6} {3}", "№", "карточка", "чип", "серийный номер");
            foreach (Card card in _game.Cards)
                Console.WriteLine("{0,-3} {1,-16} {2,-6} {3}",
                    card.Seat, card.Name, card.Chip, card.SerialText);
        }

        static void Show(Result result)
        {
            Console.WriteLine(result.Ok ? "  " + result.Message : "  не вышло: " + result.Message);
        }

        // --------------------------------------------------------------- вопросы

        static int AskNumber(string question, int fallback)
        {
            Console.Write(question + " [" + fallback + "]: ");
            string answer = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(answer)) return fallback;
            return Money.TryParse(answer, out int value) ? value : fallback;
        }

        static string AskText(string question, string fallback)
        {
            Console.Write(question + " [" + fallback + "]: ");
            string answer = Console.ReadLine();
            return string.IsNullOrWhiteSpace(answer) ? fallback : answer.Trim();
        }

        static int AskSeat(string question)
        {
            foreach (Card card in _game.Cards)
                if (card.Seat != _seat) Console.WriteLine("   " + card.Seat + " — " + card.Name);
            return AskNumber(question, _seat == 0 ? 1 : 0);
        }

        static int AskPromo()
        {
            for (int i = 0; i < Promos.All.Length; i++)
                Console.WriteLine("   " + i + " — " + Promos.All[i].Name);
            return AskNumber("Какую", 0);
        }
    }
}
