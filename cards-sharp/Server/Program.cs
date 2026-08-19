using System;
using System.Collections.Generic;
using System.Text;
using Cards.Core;

namespace Cards.Server
{
    /// <summary>
    /// Стол без игрока: программа держит партию и ждёт гостей.
    ///
    /// Правила те же самые, что в окне и в трёхмерной игре, — это тот же
    /// Cards.Core. Разница только в том, что за этим столом никто не сидит:
    /// карточки достаются тем, кто пришёл, а время двигает либо тот, кто
    /// сидит у сервера, либо сами гости, если так велено при запуске.
    ///
    /// Запуск:
    ///   CardsServer.exe --имя "Стол у окна" --порт 7788 --карточек 4 --вольница
    /// </summary>
    public static class Program
    {
        static Game _game;
        static Host _host;

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try { Console.InputEncoding = Encoding.UTF8; } catch { /* не всякий терминал даёт */ }

            var order = new Order(args);
            if (order.Help) { Explain(); return 0; }

            Settings rules = order.Rules();
            List<string> names = order.Names();

            _game = Game.Create(rules, names, out string problem);
            if (_game == null)
            {
                Console.WriteLine("Не выходит: " + problem);
                return 1;
            }
            _game.Logged += line => Console.WriteLine("  " + line);

            try { _host = new Host(_game, order.Port); }
            catch (Exception error)
            {
                Console.WriteLine("Не занять порт " + order.Port + ": " + error.Message);
                return 1;
            }

            using (_host)
            {
                _host.Note += line => Console.WriteLine("  " + line);
                _host.GuestsRuleTime = order.Free;

                // Своей карточки у сервера нет: за столом сидят только гости,
                // и первая карточка достанется первому пришедшему.
                _host.HostSeat = -1;

                if (!_host.Announce(order.Name))
                    Console.WriteLine("Вывеску повесить не вышло — подключаться по адресу.");

                Console.WriteLine();
                Console.WriteLine("Стол «{0}» открыт на порту {1}.", order.Name, order.Port);
                Console.WriteLine("Карточек за столом: {0}. Время двигает {1}.",
                    _game.Cards.Count, order.Free ? "любой гость" : "этот терминал");
                Console.WriteLine("Адреса этой машины: " + Addresses());
                Console.WriteLine("Команды: день, скип, акция, случайная, отмена, повтор, " +
                                  "стол, кто, выход");
                Console.WriteLine();

                Serve();
            }
            return 0;
        }

        /// <summary>
        /// Главный круг: слушаем гостей и свой терминал.
        ///
        /// Ходы гостей разбираются здесь же, в одной нити с командами — так
        /// они встают в общую очередь и не сталкиваются на полпути.
        /// </summary>
        static void Serve()
        {
            var waiting = new System.Threading.Thread(ReadCommands)
            {
                IsBackground = true,
                Name = "терминал",
            };
            waiting.Start();

            while (!_stop)
            {
                _host.Pump();

                string typed = Take();
                if (typed != null) Handle(typed);

                System.Threading.Thread.Sleep(20);
            }
            Console.WriteLine("Стол закрыт.");
        }

        // --------------------------------------------------------------- ввод

        static readonly Queue<string> _typed = new Queue<string>();
        static volatile bool _stop;

        static void ReadCommands()
        {
            while (!_stop)
            {
                string line = Console.ReadLine();
                if (line == null) { _stop = true; return; }
                lock (_typed) _typed.Enqueue(line.Trim());
            }
        }

        static string Take()
        {
            lock (_typed) return _typed.Count > 0 ? _typed.Dequeue() : null;
        }

        static void Handle(string command)
        {
            switch (command.ToLowerInvariant())
            {
                case "": return;

                case "день": Show(_game.NextDay()); break;
                case "скип": Show(_game.SkipToPayday()); break;
                case "случайная": Show(_game.RollPromo()); break;
                case "отмена": Show(_game.Undo()); break;
                case "повтор": Show(_game.Redo()); break;

                case "акция":
                    for (int i = 0; i < Promos.All.Length; i++)
                        Console.WriteLine("   " + i + " — " + Promos.All[i].Name);
                    Console.Write("какую? ");
                    string pick = Console.ReadLine();
                    if (int.TryParse(pick, out int index)) Show(_game.SetPromo(index));
                    return;                       // состояние разошлём ниже сами

                case "стол": DrawTable(); return;
                case "кто": DrawWho(); return;

                case "выход":
                case "стоп":
                    _stop = true;
                    return;

                default:
                    Console.WriteLine("Не понял. Команды: день, скип, акция, случайная, " +
                                      "отмена, повтор, стол, кто, выход");
                    return;
            }

            // Ход хозяина тоже должен доехать до гостей.
            _host.Spread();
        }

        static void Show(Result result) =>
            Console.WriteLine(result.Ok ? "  " + result.Message : "  не вышло: " + result.Message);

        // --------------------------------------------------------------- показ

        static void DrawTable()
        {
            Console.WriteLine();
            Console.WriteLine("ДЕНЬ {0}. Кучка «{1}»: {2} шт. по {3}",
                _game.Day, _game.Seller.Name, _game.Stock,
                Money.Format(_game.DominoPrice()));

            Console.WriteLine("{0,-3} {1,-16} {2,13} {3,11} {4,7} {5,8}",
                "№", "карточка", "счёт", "наличка", "бизн.", "бруск.");

            foreach (Card card in _game.Cards)
                Console.WriteLine("{0,-3} {1,-16} {2,13} {3,11} {4,7} {5,8}",
                    card.Seat, card.Name, Money.Format(card.Balance),
                    Money.Format(card.Cash), card.Businesses, card.Dominoes);

            Console.WriteLine("Брусков на столе: {0}, участков: {1}, дел: {2}, работников: {3}",
                _game.Table.Count, _game.Plots.Count, _game.Trades.Count, _game.Workers.Count);
            Console.WriteLine();
        }

        static void DrawWho()
        {
            Console.WriteLine("За столом гостей: " + _host.Guests);
            foreach (Card card in _game.Cards)
                Console.WriteLine("  {0,-3} {1}", card.Seat, card.Name);
        }

        static string Addresses()
        {
            var found = new List<string>();
            foreach (var host in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()))
                if (host.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    found.Add(host.ToString());
            return found.Count > 0 ? string.Join(", ", found) : "127.0.0.1";
        }

        static void Explain()
        {
            Console.WriteLine("Стол без игрока: держит партию и ждёт гостей.");
            Console.WriteLine();
            Console.WriteLine("  --имя <текст>        как стол зовут в сети");
            Console.WriteLine("  --порт <число>       порт игры (по умолчанию 7788)");
            Console.WriteLine("  --карточек <число>   сколько карточек завести сразу");
            Console.WriteLine("  --вольница           время и акции двигают сами гости");
            Console.WriteLine("  --баланс <число>     стартовые деньги");
            Console.WriteLine("  --бизнес <число>     цена бизнеса");
            Console.WriteLine("  --доход <число>      доход бизнеса за выплату");
            Console.WriteLine("  --бруски <число>     брусков на руки");
            Console.WriteLine();
            Console.WriteLine("Карточки достаются тем, кто пришёл: свободных нет — заведётся новая.");
        }

        /// <summary>Что попросили при запуске.</summary>
        sealed class Order
        {
            readonly Dictionary<string, string> _said =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public Order(string[] args)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (!args[i].StartsWith("--")) continue;

                    string key = args[i].Substring(2);
                    string value = i + 1 < args.Length && !args[i + 1].StartsWith("--")
                        ? args[++i] : "да";
                    _said[key] = value;
                }
            }

            public bool Help => _said.ContainsKey("помощь") || _said.ContainsKey("help") ||
                                _said.ContainsKey("?");

            public bool Free => _said.ContainsKey("вольница") || _said.ContainsKey("free");

            public int Port => Number("порт", Wire.Port);

            public string Name => Word("имя", Environment.MachineName);

            public Settings Rules()
            {
                Settings rules = Settings.Default;
                rules.StartBalance = Number("баланс", rules.StartBalance);
                rules.BusinessPrice = Number("бизнес", rules.BusinessPrice);
                rules.BusinessIncome = Number("доход", rules.BusinessIncome);
                rules.BusinessPeriod = Number("период", rules.BusinessPeriod);
                rules.DominoStart = Number("бруски", rules.DominoStart);
                rules.DominoPrice = Number("цена", rules.DominoPrice);
                rules.DaySeconds = 0;               // время двигают вручную
                return rules;
            }

            public List<string> Names()
            {
                int count = Math.Max(1, Number("карточек", 1));
                var names = new List<string>();
                for (int seat = 0; seat < count; seat++) names.Add("Место " + (seat + 1));
                return names;
            }

            int Number(string key, int fallback) =>
                _said.TryGetValue(key, out string value) &&
                int.TryParse(value, out int number) ? number : fallback;

            string Word(string key, string fallback) =>
                _said.TryGetValue(key, out string value) && value.Length > 0 ? value : fallback;
        }
    }
}
