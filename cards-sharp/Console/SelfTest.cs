using System;
using System.Collections.Generic;
using System.IO;
using Cards.Core;

namespace Cards.Shell
{
    /// <summary>
    /// Самопроверка правил: гоняет ядро без консольного ввода.
    /// Запуск: Cards.dll --selftest
    ///
    /// Числа сверены с настольной версией на Python, чтобы обе считали
    /// одинаково.
    /// </summary>
    public static class SelfTest
    {
        static int _checks;
        static readonly List<string> _failures = new List<string>();

        public static int Run()
        {
            Money();
            Serials();
            AccountFiles();
            Marks();
            Chips();
            Prices();
            MoneyOperations();
            Businesses();
            Dominoes();
            Days();
            Table();
            Plots();
            Trades();
            Workers();
            Latecomer();
            Threesome();
            Doorway();
            Waiting();
            Stuff();
            Bots();
            Court();
            Kicking();
            Moves();
            StateText();
            Network();
            Binding();
            Names();
            Lobby();
            UndoRedo();

            Console.WriteLine();
            if (_failures.Count == 0)
            {
                Console.WriteLine("OK — все {0} проверок прошли", _checks);
                return 0;
            }
            Console.WriteLine("ПРОВАЛОВ: {0} из {1}", _failures.Count, _checks);
            foreach (string failure in _failures) Console.WriteLine("  " + failure);
            return 1;
        }

        // ----------------------------------------------------------- проверялки

        static void Check(bool condition, string what)
        {
            _checks++;
            if (!condition) _failures.Add(what);
        }

        static void Equal(long actual, long expected, string what)
        {
            _checks++;
            if (actual != expected)
                _failures.Add(string.Format("{0}: ждали {1}, вышло {2}", what, expected, actual));
        }

        static void Equal(string actual, string expected, string what)
        {
            _checks++;
            if (actual != expected)
                _failures.Add(string.Format("{0}: ждали «{1}», вышло «{2}»", what, expected, actual));
        }

        static Game Fresh(out Settings settings, int players = 3, int period = 1)
        {
            settings = Settings.Default;
            settings.BusinessPeriod = period;
            settings.DaySeconds = 0;
            var names = new List<string>();
            for (int i = 0; i < players; i++) names.Add("Игрок " + (i + 1));
            Game game = Game.Create(settings, names, out string problem, new Random(1));
            Check(problem == null, "партия создаётся: " + problem);

            // Все проверки, кроме лобби, идут по начатой партии: там раздана
            // земля и разобраны обязательные дела.
            game?.Begin();
            return game;
        }

        // -------------------------------------------------------------- разделы

        static void Money()
        {
            Equal(Core.Money.Format(0), "0 ₽", "ноль");
            Equal(Core.Money.Format(1500), "1 500 ₽", "тысяча пятьсот");
            Equal(Core.Money.Format(1234567), "1 234 567 ₽", "миллион");
            Equal(Core.Money.Format(-40), "-40 ₽", "минус");

            Check(Core.Money.TryParse("1 500", out int parsed) && parsed == 1500, "разбор с пробелом");
            Check(Core.Money.TryParse("42", out parsed) && parsed == 42, "разбор простого");
            Check(!Core.Money.TryParse("абв", out _), "мусор не разбирается");
        }

        static void Serials()
        {
            var random = new Random(7);

            // 20 цифр, контрольная сходится
            for (int i = 0; i < 500; i++)
            {
                string serial = Serial.New(random);
                if (serial.Length != Serial.Digits || !Serial.IsValid(serial))
                {
                    _checks++;
                    _failures.Add("плохой серийник: " + serial);
                    return;
                }
            }
            _checks++;
            Equal(Serial.Digits, 20, "в серийнике 20 цифр");

            // нули в начале не пишутся
            Equal(Serial.Format("00000000000000000042"), "42", "нули спереди срезаются");
            Equal(Serial.Format("00000000000000000000"), "0", "весь ноль остаётся нулём");
            Equal(Serial.Format("12345678901234567890"), "12345678901234567890", "полный номер как есть");

            // одна испорченная цифра ловится контрольной
            string good = Serial.New(random);
            int caught = 0, tries = 0;
            for (int i = 0; i < Serial.Digits; i++)
            {
                for (int digit = 0; digit <= 9; digit++)
                {
                    if (good[i] - '0' == digit) continue;
                    char[] broken = good.ToCharArray();
                    broken[i] = (char)('0' + digit);
                    tries++;
                    if (!Serial.IsValid(new string(broken))) caught++;
                }
            }
            Equal(caught, tries, "любая одиночная опечатка ловится");

            // ввод человеком: с пробелами, без нулей, с нулями
            Equal(Serial.Normalize("42"), "00000000000000000042", "короткий ввод дополняется нулями");
            Equal(Serial.Normalize(" 1 2 3 "), "00000000000000000123", "пробелы не мешают");
            Equal(Serial.Normalize(good), good, "полный номер проходит как есть");
            Check(Serial.Normalize("абв") == null, "буквы не номер");
            Check(Serial.Normalize("123456789012345678901") == null, "21 цифра — не номер");

            // номер, набранный руками: берём как есть, даже если контрольная
            // цифра не сходится — человек вправе выбрать своё число
            var chosen = new List<string> { "42", "00000000000000000007", "123456789012345678" };
            var settings = Settings.Default;
            settings.DaySeconds = 0;
            var names = new List<string> { "Раз", "Два", "Три" };
            Game typed = Game.Create(settings, names, out string trouble, new Random(2), chosen);
            Check(trouble == null, "партия с ручными номерами создаётся");
            if (typed != null)
            {
                Equal(typed.At(0).SerialText, "42", "номер 42 остался как выбрали");
                Equal(typed.At(1).SerialText, "7", "нули спереди не пишутся");
                Equal(typed.At(2).Serial, "00123456789012345678", "короткий дополнился нулями");
                Check(typed.BySerial("42") == typed.At(0), "карточка ищется по своему номеру");
            }

            // «поправить» ставит верную контрольную цифру
            string mended = Serial.Fix("42");
            Check(mended != null && Serial.IsValid(mended), "поправленный номер сходится");
            Equal(mended.Substring(0, Serial.Digits - 1), "0000000000000000004",
                  "поправка меняет только последнюю цифру");
            Check(Serial.Fix("абв") == null, "поправить не-число нельзя");

            // повторный номер ядро не берёт: карточки должны различаться
            Game clashed = Game.Create(settings, names, out _, new Random(2),
                                       new List<string> { "42", "42", "42" });
            Check(clashed != null, "партия с одинаковыми номерами всё равно создаётся");
            if (clashed != null)
            {
                Equal(clashed.At(0).SerialText, "42", "первый получил свой номер");
                Check(clashed.At(1).Serial != clashed.At(2).Serial, "остальным выдали разные");
                Check(clashed.At(1).Serial != "00000000000000000042", "повтор не прошёл");
            }

            // поиск карточки по номеру
            Game game = Fresh(out _);
            Card card = game.At(1);
            Check(game.BySerial(card.Serial) == card, "карточка находится по номеру");
            Check(game.BySerial(card.SerialText) == card, "и по номеру без нулей спереди");
            Check(game.BySerial("777") == null, "чужой номер не находится");

            // номера уникальны и чип совпадает с местом
            var seen = new HashSet<string>();
            foreach (Card each in game.Cards)
            {
                Check(seen.Add(each.Serial), "номера не повторяются");
                Equal(each.Chip, each.Seat, "чип совпадает с местом за столом");
                Check(Serial.IsValid(each.Serial), "номер карточки правильный");
            }
        }

        static void AccountFiles()
        {
            string was = Accounts.Path;
            string folder = Path.Combine(Path.GetTempPath(), "cards-accounts-test");
            Accounts.Path = Path.Combine(folder, "accounts.txt");
            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);

                Check(Accounts.Load().Count == 0, "пустой список, пока файла нет");

                var vasya = new Account
                {
                    Name = "Вася",
                    Colour = 4,
                    Serial = Serial.New(new Random(3)),
                    Photo = new byte[] { 1, 2, 3, 250, 255, 0 },
                };
                Accounts.Remember(vasya);
                Accounts.Remember(new Account { Name = "Петя", Colour = 1, Serial = Serial.New(new Random(4)) });

                List<Account> back = Accounts.Load();
                Equal(back.Count, 2, "оба аккаунта сохранились");

                Account read = Accounts.Find(back, "вася");     // регистр не важен
                Check(read != null, "аккаунт находится по имени");
                if (read != null)
                {
                    Equal(read.Name, "Вася", "имя вернулось");
                    Equal(read.Colour, 4, "цвет вернулся");
                    Equal(read.Serial, vasya.Serial, "серийник вернулся");
                    Check(read.Photo != null && read.Photo.Length == 6, "фото вернулось целиком");
                    if (read.Photo != null && read.Photo.Length == 6)
                        Check(read.Photo[3] == 250 && read.Photo[5] == 0, "байты фото не побились");
                }

                // повторное запоминание обновляет, а не плодит
                vasya.Colour = 7;
                Accounts.Remember(vasya);
                back = Accounts.Load();
                Equal(back.Count, 2, "аккаунт обновился, а не добавился");
                Equal(Accounts.Find(back, "Вася").Colour, 7, "цвет обновился");

                // имя с табуляцией не ломает файл
                Accounts.Remember(new Account { Name = "Ма\tша", Colour = 2, Serial = Serial.New(new Random(5)) });
                back = Accounts.Load();
                Equal(back.Count, 3, "третий аккаунт добавился");
                Check(Accounts.Find(back, "Ма ша") != null, "табуляция в имени заменилась пробелом");

                Accounts.Forget("Петя");
                Equal(Accounts.Load().Count, 2, "аккаунт удаляется");

                // аккаунт из карточки
                Game game = Fresh(out _);
                Account made = Accounts.From(game.At(0));
                Equal(made.Name, game.At(0).Name, "аккаунт берёт имя карточки");
                Equal(made.Serial, game.At(0).Serial, "и её серийник");
            }
            finally
            {
                Accounts.Path = was;
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch { }
            }
        }

        static void Marks()
        {
            // крестовина зелёная и её четыре клетки — не углы
            Equal(ChipMark.Cross, Chip.Green, "крестовина зелёная");
            Check(!ChipMark.IsCorner(0, 1) && !ChipMark.IsCorner(1, 0) &&
                  !ChipMark.IsCorner(1, 2) && !ChipMark.IsCorner(2, 1),
                  "крестовина — не углы");
            Check(ChipMark.IsCentre(1, 1), "середина на месте");
            Check(!ChipMark.IsCorner(1, 1), "середина — не угол");

            // четыре угла, все пары разные
            Equal(ChipMark.Corners.Length, 4, "углов четыре");
            var pairs = new HashSet<string>();
            foreach (ChipMark.Corner corner in ChipMark.Corners)
            {
                Check(ChipMark.IsCorner(corner.Row, corner.Col), "угол стоит в углу");
                Check(pairs.Add(corner.Outer + "-" + corner.Inner), "пары углов не повторяются");
            }

            // верхние углы отзеркалены: слева «╱», справа «╲» в обоих рядах
            ChipMark.Corner topLeft = ChipMark.CornerAt(0, 0, 0);
            ChipMark.Corner topRight = ChipMark.CornerAt(0, 2, 0);
            ChipMark.Corner bottomLeft = ChipMark.CornerAt(2, 0, 0);
            ChipMark.Corner bottomRight = ChipMark.CornerAt(2, 2, 0);
            Check(!topLeft.Slash, "левый верхний режется ╲");
            Check(topRight.Slash, "правый верхний режется ╱");
            Check(bottomLeft.Slash, "левый нижний режется ╱");
            Check(!bottomRight.Slash, "правый нижний режется ╲");
            Check(topLeft.Slash != bottomLeft.Slash, "верхние отражены относительно нижних");
            Check(topRight.Slash != bottomRight.Slash, "и справа тоже");

            // вложенная марка повёрнута на 180°: каждый угол приходит из
            // противоположного, и половинка внутри клетки тоже переезжает
            ChipMark.Corner innerTopLeft = ChipMark.CornerAt(0, 0, 1);
            ChipMark.Corner innerTopRight = ChipMark.CornerAt(0, 2, 1);
            ChipMark.Corner innerBottomLeft = ChipMark.CornerAt(2, 0, 1);
            ChipMark.Corner innerBottomRight = ChipMark.CornerAt(2, 2, 1);
            Equal(innerTopLeft.Outer, bottomRight.Outer, "левый верхний пришёл снизу справа");
            Equal(innerBottomRight.Outer, topLeft.Outer, "правый нижний пришёл сверху слева");
            Equal(innerTopRight.Outer, bottomLeft.Outer, "правый верхний пришёл снизу слева");
            Equal(innerBottomLeft.Outer, topRight.Outer, "левый нижний пришёл сверху справа");
            Check(innerTopLeft.OuterHalf != bottomRight.OuterHalf,
                  "поворот переставил половинки внутри клетки");

            // глубина и цвета игроков
            Check(ChipMark.Depth >= 2, "марка вложена хотя бы дважды");
            Equal(Palette.Colours.Length, Palette.Names.Length, "у каждого цвета есть имя");
            Equal(Palette.Wrap(-1), Palette.Colours.Length - 1, "цвета идут по кругу назад");
            Equal(Palette.Wrap(Palette.Colours.Length), 0, "и по кругу вперёд");

            // цвет меняется и откатывается
            Game game = Fresh(out _);
            Card card = game.At(0);
            int was = card.Colour;
            Check(game.SetColour(0, was + 1).Ok, "цвет меняется");
            Equal(card.Colour, Palette.Wrap(was + 1), "цвет сменился");
            Check(!game.SetColour(0, card.Colour).Ok, "тот же цвет второй раз не ставится");
            game.Undo();
            Equal(card.Colour, was, "отмена вернула цвет");

            // по умолчанию у каждой карточки свой цвет
            var seen = new HashSet<int>();
            foreach (Card each in game.Cards) Check(seen.Add(each.Colour), "цвета не совпадают");
        }

        static void Chips()
        {
            for (int value = 0; value < Chip.Capacity; value++)
            {
                ChipCell[] cells = Chip.Encode(value);
                ChipCell[] view = cells;
                for (int turn = 0; turn < 4; turn++)
                {
                    if (!Chip.TryDecode(view, out int back) || back != value)
                    {
                        _checks++;
                        _failures.Add("чип " + value + " не читается после " + turn + " поворотов");
                        break;
                    }
                    view = Chip.Turn(view);
                }
            }
            _checks++;   // весь цикл считаем за одну проверку, если прошёл
            Check(Chip.Capacity == 625, "чипов ровно 625");

            // испорченная клетка отсекается контрольной суммой
            ChipCell[] broken = Chip.Encode(100);
            broken[Chip.DataCells[0]] = ChipCell.Solid(
                (broken[Chip.DataCells[0]].First + 1) % Chip.Base);
            Check(!Chip.TryDecode(broken, out _), "порча клетки ловится");

            Check(Chip.NearestColor(new Rgb(220, 30, 40)) == Chip.Red, "красный узнаётся");
            Check(Chip.NearestColor(new Rgb(5, 5, 5)) == -1, "чёрный шов — не цвет");
        }

        static void Prices()
        {
            Equal(Pricing.Multiplier(999), 1, "до порога — обычная цена");
            Equal(Pricing.Multiplier(1000), 10, "порог 1 000");
            Equal(Pricing.Multiplier(10000), 100, "порог 10 000");
            Equal(Pricing.Multiplier(1000000), 1000, "порог 1 000 000");
            Equal(Pricing.Multiplier(1000000000), 10000, "порог миллиард");

            // пачка через порог считается по шагам, а не по старой цене
            Equal(Pricing.BatchCost(20, 5, 990, 4), 440, "пачка через порог");
            Equal(Pricing.BatchCost(20, 5, 0, 1), 20, "одна штука");

            var (count, total) = Pricing.Affordable(20, 5, 990, 500);
            Equal(count, 4, "на 500 влезает четыре");
            Equal(total, 440, "и стоит 440");

            // быстрый расчёт совпадает с медленным поштучным
            long slow = 0, income = 0;
            for (int i = 0; i < 3000; i++) { slow += 20L * Pricing.Multiplier(income); income += 5; }
            Equal(Pricing.BatchCost(20, 5, 0, 3000), slow, "отрезками = поштучно");
        }

        static void MoneyOperations()
        {
            Game game = Fresh(out _);
            Check(game.Transfer(0, 1, 300).Ok, "перевод проходит");
            Equal(game.At(0).Balance, 1200, "у отправителя списалось");
            Equal(game.At(1).Balance, 1800, "получателю пришло");

            Check(!game.Transfer(0, 1, 999999).Ok, "перевод сверх баланса не идёт");
            Check(!game.Transfer(0, 0, 10).Ok, "себе переводить нельзя");
            Check(!game.Transfer(0, 1, 0).Ok, "ноль не переводится");

            Check(game.CashOut(0, 200).Ok, "вывод в наличку");
            Equal(game.At(0).Balance, 1000, "счёт после вывода");
            Equal(game.At(0).Cash, 200, "наличка после вывода");

            Check(game.PayCash(0, 2, 150).Ok, "оплата наличкой");
            Equal(game.At(0).Cash, 50, "наличка ушла");
            Equal(game.At(2).Cash, 150, "наличка пришла");
            Equal(game.At(2).Balance, 1500, "счета при оплате наличкой не трогаются");

            Check(!game.PayCash(0, 2, 999).Ok, "налички больше, чем есть — нельзя");

            Check(game.AddMoney(0, 100).Ok, "пополнение");
            Equal(game.At(0).Cash, 0, "наличка съедена пополнением");
            Equal(game.At(0).Balance, 1100, "счёт вырос на всю сумму");

            Check(game.RemoveMoney(0, 100).Ok, "уборка денег");
            Equal(game.At(0).Balance, 1000, "деньги убраны");
            Check(!game.RemoveMoney(0, 999999).Ok, "убрать больше, чем есть, нельзя");
        }

        static void Businesses()
        {
            Game game = Fresh(out Settings settings);
            Card card = game.At(0);

            Equal(game.PriceFor(card), 20, "стартовая цена бизнеса");
            Check(game.BuyBusiness(0, 5).Ok, "покупка пачкой");
            Equal(card.Businesses, 5, "бизнесы добавились");
            Equal(card.Balance, 1400, "деньги списались");
            Equal(game.IncomeOf(card), 25, "доход посчитан");

            Check(game.SellBusiness(0, 2).Ok, "продажа");
            Equal(card.Businesses, 3, "бизнесов стало меньше");
            Equal(card.Balance, 1400 + 20, "вернулась половина цены за каждый");
            Check(!game.SellBusiness(0, 99).Ok, "продать больше, чем есть, нельзя");

            // покупка на сумму со сдачей
            card.Balance = 1000;
            Check(game.BuyBusinessForSum(0, 95).Ok, "покупка на сумму");
            Equal(card.Businesses, 3 + 4, "на 95 куплено четыре");
            Equal(card.Balance, 1000 - 80, "сдача осталась");

            // дорожание: доход дорастает до 1000
            card.Businesses = 199;
            card.Balance = 1000000;
            Equal(game.IncomeOf(card), 995, "доход перед порогом");
            Equal(game.PriceFor(card), 20, "цена перед порогом");
            Check(game.BuyBusiness(0, 1).Ok, "покупка на пороге");
            Equal(game.IncomeOf(card), 1000, "доход дорос");
            Equal(game.PriceFor(card), 200, "цена подскочила вдесятеро");

            // продажа не даёт нажиться на подорожании
            long before = card.Balance;
            Check(game.SellBusiness(0, 1).Ok, "продажа после подорожания");
            Equal(card.Balance - before, settings.SellPrice, "возврат по базовой цене");
        }

        static void Dominoes()
        {
            Game game = Fresh(out Settings settings, players: 4);
            Equal(game.Stock, Settings.DominoTotal - settings.DominoStart * 4, "кучка посчитана");
            Equal(game.Stock, 37, "на четверых остаётся 37");

            int total = game.Stock;
            foreach (Card card in game.Cards) total += card.Dominoes;
            Equal(total, Settings.DominoTotal, "в сумме ровно 77");

            Check(game.BuyDominoes(1, 3).Ok, "покупка брусков");
            Equal(game.At(1).Dominoes, 13, "покупателю пришли");
            Equal(game.Stock, 34, "из кучки ушли");
            Equal(game.At(0).Balance, 1500 + 15, "продавцу пришли деньги");
            Equal(game.At(0).Dominoes, 10, "рука продавца не тронута");

            // продавец берёт себе: деньги списываются и не возвращаются
            int sellerMoney = game.At(0).Balance;
            Check(game.BuyDominoes(0, 2).Ok, "продавец берёт из кучки");
            Equal(game.At(0).Balance, sellerMoney - 10, "деньги ушли из игры");
            Equal(game.At(0).Dominoes, 12, "бруски легли ему в руку");
            Equal(game.Stock, 32, "кучка уменьшилась");

            total = game.Stock;
            foreach (Card card in game.Cards) total += card.Dominoes;
            Equal(total, Settings.DominoTotal, "77 не расплодились");

            Check(!game.BuyDominoes(1, 999).Ok, "больше, чем в кучке, нельзя");

            // Закупка в кучку: вдвое дешевле продажной, с округлением вверх.
            Equal(game.StockPrice(), (game.DominoPrice() + 1) / 2, "цена закупки — половина");
            Check(game.StockPrice() * 2 >= game.DominoPrice(), "округление вверх, не вниз");

            Check(!game.BuyToStock(1, 5).Ok, "кучку пополняет только продавец");

            int stock = game.Stock;
            sellerMoney = game.At(0).Balance;
            Check(game.BuyToStock(0, 6).Ok, "продавец закупил в кучку");
            Equal(game.Stock, stock + 6, "кучка пополнилась");
            Equal(game.At(0).Balance, sellerMoney - 6 * game.StockPrice(), "закупка оплачена");
            Equal(game.At(0).Dominoes, 12, "на руки продавцу ничего не легло");

            // Сдать бруски обратно можно по той же половинной цене.
            int had = game.At(1).Dominoes, purse = game.At(1).Balance;
            sellerMoney = game.At(0).Balance;
            stock = game.Stock;
            Check(game.SellDominoes(1, 2).Ok, "бруски сданы в кучку");
            Equal(game.At(1).Dominoes, had - 2, "с руки ушли");
            Equal(game.Stock, stock + 2, "и легли в кучку");
            Equal(game.At(1).Balance, purse + 2 * game.StockPrice(), "сдавшему заплатили");
            Equal(game.At(0).Balance, sellerMoney - 2 * game.StockPrice(), "платит продавец");

            Check(!game.SellDominoes(1, 999).Ok, "чего нет на руках, того не сдать");
        }

        static void Days()
        {
            Game game = Fresh(out _, players: 3, period: 3);
            game.BuyBusiness(0, 2);                       // доход 10
            int money = game.At(0).Balance;

            game.NextDay();
            Equal(game.At(0).Balance, money, "день 2 — не выплата");
            game.NextDay();
            Equal(game.At(0).Balance, money + 10, "день 3 — выплата");
            game.NextDay(); game.NextDay();
            Equal(game.At(0).Balance, money + 10, "дни 4 и 5 — тишина");
            game.NextDay();
            Equal(game.At(0).Balance, money + 20, "день 6 — выплата");
            Equal(game.Day, 6, "счётчик дней");

            // акции
            Game boosted = Fresh(out _);
            boosted.BuyBusiness(0, 2);                    // доход 10
            money = boosted.At(0).Balance;
            Check(boosted.SetPromo(3).Ok, "поставили двойную выплату");
            boosted.NextDay();
            Equal(boosted.At(0).Balance, money + 20, "выплата удвоилась");
            Equal(boosted.PromoIndex, Promos.None, "акция снялась со сменой дня");

            Check(boosted.SetPromo(1).Ok, "распродажа бизнесов");
            Equal(boosted.BasePrice(), 10, "цена вдвое ниже");
            Check(boosted.SetPromo(6).Ok, "бруски даром");
            Equal(boosted.DominoPrice(), 0, "бруски бесплатны");
        }

        static void Table()
        {
            Game game = Fresh(out _);
            var spot = new Spot(1, 0);

            // Строить можно только на своей земле.
            Check(!game.PlaceDomino(0, spot, 0).Ok, "на ничьей земле не построить");
            Check(game.BuyPlot(1, 1, 0).Ok, "сосед купил клетку (1;0)");
            Check(!game.PlaceDomino(0, spot, 0).Ok, "на чужом участке не построить");
            Check(game.SellPlot(1, 1, 0).Ok, "сосед участок продал");
            Check(game.BuyPlot(0, 1, 0).Ok, "мы купили ту же клетку");

            // Внутри своего участка — куда угодно, хоть между узлами сетки.
            Check(game.PlaceDomino(0, new Spot(1.37, 0.42), 0).Ok, "внутри участка куда угодно");
            Check(game.PickUpDomino(0, new Spot(1.37, 0.42)).Ok, "и забирается оттуда же");
            Check(!game.PlaceDomino(0, new Spot(1.0, 1.4), 0).Ok, "за краем участка уже нельзя");

            Check(game.PlaceDomino(0, spot, 90).Ok, "брусок выложен");
            Equal(game.Table.Count, 1, "на столе один");
            Equal(game.At(0).Dominoes, 9, "с руки ушёл");
            Equal(game.TowerAt(spot), 1, "башня в один ярус");
            Equal((long)game.PieceAt(spot).Pose, (long)Pose.Flat, "по умолчанию лежит плашмя");

            // дженга: второй брусок в то же место не отказывают, он ложится сверху
            Check(game.PlaceDomino(0, spot, 0).Ok, "сверху можно класть");
            Equal(game.TowerAt(spot), 2, "башня подросла");
            Equal(game.Height, 2, "самая высокая башня в два яруса");
            Equal(game.At(0).Dominoes, 8, "с руки ушёл второй");

            // На чужой земле — только с разрешения хозяина.
            Check(!game.PlaceDomino(1, spot, 0).Ok, "без разрешения сосед не построит");
            Check(!game.AllowOnPlot(1, 1, 0, 1).Ok, "разрешает только хозяин");
            Check(game.AllowOnPlot(0, 1, 0, 1).Ok, "хозяин пустил соседа");
            Check(game.PlaceDomino(1, spot, 0).Ok, "с разрешения сосед строит");
            Equal(game.TowerAt(spot), 3, "и его брусок лёг сверху");
            Check(game.PickUpDomino(1, spot).Ok, "свой он и забирает");

            Check(game.ForbidOnPlot(0, 1, 0, 1).Ok, "разрешение забрали");
            Check(!game.PlaceDomino(1, spot, 0).Ok, "и сосед снова не строит");

            // Разрешение отменяется вместе со всем остальным.
            Check(game.Undo().Ok, "отмена запрета");
            Check(game.PlotAt(1, 0).Lets(1), "сосед снова пущен");
            Check(game.Redo().Ok, "и запрет возвращается");
            Check(!game.PlotAt(1, 0).Lets(1), "сосед снова не пущен");

            // Разом на всю землю.
            Check(game.AllowEverywhere(0, 1).Ok, "пустили соседа на всю землю");
            Check(game.PlotAt(1, 0).Lets(1), "участок открыт");
            Check(!game.AllowEverywhere(0, 1).Ok, "второй раз незачем");
            Check(game.AllowEverywhere(0, 1, false).Ok, "и закрыли обратно");
            Check(!game.PlotAt(1, 0).Lets(1), "участок закрыт");

            Check(game.PickUpDomino(0, spot).Ok, "верхний снимается");
            Equal(game.TowerAt(spot), 1, "башня осела");
            Check(game.PickUpDomino(0, spot).Ok, "и нижний тоже");
            Equal(game.Table.Count, 0, "стол опустел");
            Equal(game.At(0).Dominoes, 10, "бруски вернулись в руку");
            Equal(game.Height, 0, "пустой стол — нулевая высота");

            // чужое на чужой земле трогать нельзя
            Check(game.BuyPlot(1, 5, 0).Ok, "сосед купил свою клетку");
            var his = new Spot(5.5, 0.5);
            Check(game.PlaceDomino(1, his, 0).Ok, "и построил на ней");
            Check(!game.PickUpDomino(0, his).Ok, "чужой брусок не забрать");
            Check(game.PickUpDomino(1, his).Ok, "хозяин забирает свой");

            // брусок торчком: занимает меньше места, поэтому рядом влезает второй
            Check(game.BuyPlot(0, 3, 0).Ok, "купили клетку под башню");
            var upright = new Spot(3.5, 0.5);
            Check(game.PlaceDomino(0, upright, 0, Pose.Upright).Ok, "брусок торчком");
            Equal((long)game.PieceAt(upright).Pose, (long)Pose.Upright, "он и правда стоит");
            Check(game.PlaceDomino(0, new Spot(3.7, 0.5), 0, Pose.Upright).Ok,
                  "рядом с торчащим влезает второй");
            Equal(game.TowerAt(new Spot(3.7, 0.5)), 1, "это соседний брусок, не ярус");

            // У каждого бруска свой номер, и он переживает и переезд, и отмену:
            // по нему картинка на столе узнаёт свой брусок и не пересобирает
            // всю башню заново.
            int first = game.Table[0].Id, second = game.Table[1].Id;
            Check(first != second, "номера брусков разные");

            // Снятие по номеру берёт именно тот брусок, на который навели.
            // По месту снимался бы верхний — а навести можно и на нижний.
            var stack = new Spot(3.5, 0.5);
            Check(game.PlaceDomino(0, stack, 0).Ok, "нижний в стопке");
            Check(game.PlaceDomino(0, stack, 0).Ok, "верхний в стопке");
            int below = game.Table[game.Table.Count - 2].Id;
            int above = game.Table[game.Table.Count - 1].Id;

            Check(game.PickUpPiece(0, below).Ok, "сняли нижний по номеру");
            Check(game.TableById(above) != null, "верхний остался на месте");
            Check(game.TableById(below) == null, "а нижнего больше нет");
            Check(!game.PickUpPiece(0, below).Ok, "второй раз тот же не снять");
            Check(!game.PickUpPiece(1, above).Ok, "чужой по номеру тоже не снять");
            Check(game.PickUpPiece(0, above).Ok, "свой снимается");

            game.Settle(0, new Spot(3.6, 0.6), 0);
            Equal(game.Table[0].Id, first, "номер пережил переезд");

            Check(game.PickUpDomino(0, new Spot(3.7, 0.5)).Ok, "верхний снят");
            Check(game.Undo().Ok, "снятие отменено");
            Check(game.Table[1].Id == second, "номер вернулся вместе с бруском");

            // пока брусков на руках нет — класть нечего
            Card card = game.At(0);
            card.Dominoes = 0;
            Check(!game.PlaceDomino(0, new Spot(3.2, 0.2), 0).Ok, "с пустой рукой не выложить");
        }

        static void Trades()
        {
            Game game = Fresh(out Settings settings);

            // Обязательные дела раздаются сразу и все до одного.
            Equal(game.Trades.Count, TradeKinds.Mandatory, "обязательные дела открыты");
            for (int kind = 0; kind < TradeKinds.Mandatory; kind++)
                Check(game.TradeOfKind((TradeKind)kind) != null,
                      "дело «" + TradeKinds.Name(kind) + "» есть у кого-то");

            Equal(game.TradeOfKind(TradeKind.Dominoes).Owner, settings.Seller,
                  "бруски продаёт продавец брусков");
            Equal(game.TradeOfKind(TradeKind.Plots).Owner, settings.PlotSeller,
                  "участки продаёт продавец участков");

            // Дела расходятся ровно: на троих пять дел — не больше двух в руки.
            var load = new int[3];
            foreach (Trade trade in game.Trades) load[trade.Owner]++;
            foreach (int count in load) Check(count <= Settings.StartTrades, "не больше двух дел");

            // Обязательные дела бесплатных мест не занимают — иначе тот, кому
            // досталось два, платил бы за собственное первое дело.
            for (int seat = 0; seat < 3; seat++)
                Equal(game.FreeTradesLeft(seat), Settings.StartTrades,
                      "бесплатные места целы у места " + seat);

            // Кто какое обязательное дело берёт, можно выбрать при создании.
            Settings rules = Settings.Default;
            var names = new List<string> { "Раз", "Два", "Три" };
            var picks = new List<int> { 2, 2, 1, 1, 0, 0 };
            Game chosen = Game.Create(rules, names, out string trouble, new Random(2), null, picks);
            chosen?.Begin();
            Check(trouble == null, "партия с выбранными делами создаётся");
            for (int kind = 0; kind < TradeKinds.Mandatory; kind++)
                Equal(chosen.TradeOfKind((TradeKind)kind).Owner, picks[kind],
                      "дело «" + TradeKinds.Name(kind) + "» ушло выбранному");

            // Второй раз обязательное дело открыть нельзя — оно одно за столом.
            Check(!game.OpenTrade(2, TradeKind.Court, "Свой суд", "", 10).Ok,
                  "второй суд не открыть");

            // Своё дело: услугу описывает сам хозяин.
            int before = game.At(2).Balance;
            Check(game.OpenTrade(2, TradeKind.Custom, "Извоз",
                                 "довожу карточку до любого края стола", 40).Ok,
                  "своё дело открыто");
            Trade mine = game.TradesOf(2)[game.TradesOf(2).Count - 1];
            Equal(mine.Name, "Извоз", "название своё");
            Equal(mine.Text, "довожу карточку до любого края стола", "описание своё");
            Equal(mine.Price, 40, "цену ставит хозяин");

            int paid = before - game.At(2).Balance;
            Check(paid == 0 || paid == settings.TradePrice, "стартовое даром, лишнее за деньги");

            // Своя акция хозяина.
            Check(!game.SetTradeDiscount(0, mine.Id, 50).Ok, "чужую цену не тронешь");
            Check(game.SetTradeDiscount(2, mine.Id, 25).Ok, "своя акция объявлена");
            Equal(mine.PriceNow, 30, "четверть скинута");
            Check(game.SetTradeDiscount(2, mine.Id, 100).Ok, "можно и даром");
            Equal(mine.PriceNow, 0, "даром значит даром");
            Check(!game.SetTradeDiscount(2, mine.Id, 120).Ok, "больше ста процентов нет");
            Check(game.SetTradeDiscount(2, mine.Id, 0).Ok, "скидка снята");

            Check(game.SetTradePrice(2, mine.Id, 60).Ok, "цена переставлена");
            Equal(mine.PriceNow, 60, "новая цена в силе");

            // Покупка услуги: деньги идут хозяину.
            int buyerWas = game.At(0).Balance, ownerWas = game.At(2).Balance;
            Check(!game.UseService(2, mine.Id).Ok, "себе услугу не продают");
            Check(game.UseService(0, mine.Id).Ok, "услуга куплена");
            Equal(game.At(0).Balance, buyerWas - 60, "покупатель заплатил");
            Equal(game.At(2).Balance, ownerWas + 60, "хозяин получил");
            Equal(mine.Sold, 1, "продажа посчитана");

            // Продажа брусков — единственное дело, которое считает сама игра.
            Trade dominoes = game.TradeOfKind(TradeKind.Dominoes);
            int seller = dominoes.Owner, buyer = seller == 0 ? 1 : 0;
            int hadSeller = game.At(seller).Dominoes, hadBuyer = game.At(buyer).Dominoes;
            Check(game.SetTradePrice(seller, dominoes.Id, 7).Ok, "продавец ставит свою цену");
            Check(game.UseService(buyer, dominoes.Id).Ok, "брусок куплен как услуга");
            Equal(game.At(seller).Dominoes, hadSeller - 1, "у продавца стало меньше");
            Equal(game.At(buyer).Dominoes, hadBuyer + 1, "у покупателя больше");

            // Обязательное дело не закрывают, а передают.
            Check(!game.CloseTrade(dominoes.Owner, dominoes.Id).Ok, "обязательное не закрыть");
            int next = dominoes.Owner == 0 ? 1 : 0;
            Check(game.HandTrade(dominoes.Owner, dominoes.Id, next).Ok, "дело передано");
            Equal(dominoes.Owner, next, "у дела новый хозяин");

            Check(game.CloseTrade(2, mine.Id).Ok, "своё дело закрывается");
            Check(game.TradeById(mine.Id) == null, "закрытого дела нет");
        }

        static void Workers()
        {
            Game game = Fresh(out Settings settings);

            Check(game.Workers.Count == 0, "поначалу работников нет");

            int was = game.At(0).Balance;
            Check(game.HireWorker(0, "Петрович").Ok, "работник нанят");
            Equal(game.At(0).Balance, was - settings.WorkerPrice, "наём оплачен");
            Equal(game.WorkersOf(0).Count, 1, "работник свой");

            Worker worker = game.WorkersOf(0)[0];
            Equal(worker.Name, "Петрович", "имя своё");
            Equal(worker.Trade, Worker.NoTrade, "пока без дела");

            // Предмет продают только под работника на подходящем деле.
            Trade court = game.TradeOfKind(TradeKind.Court);
            Kind stone = Stuffs.ForTrade(TradeKind.Court)[0];
            Check(game.WhoNeeds(0, stone) == null, "без дела предмет не нужен");
            Check(!game.BuyThing(0, stone).Ok, "и не продадут");

            // Ставим работника на дело — но дело должно быть своё.
            if (court.Owner != 0)
            {
                Check(!game.AssignWorker(0, worker.Id, court.Id).Ok, "на чужое дело не поставишь");
                Check(game.HandTrade(court.Owner, court.Id, 0).Ok, "суд передан нам");
            }
            Check(game.AssignWorker(0, worker.Id, court.Id).Ok, "работник встал на дело");
            Equal(worker.Trade, court.Id, "дело записано");

            Check(game.WhoNeeds(0, stone) == worker, "теперь предмет продадут");
            Check(game.GoodsFor(0).Contains(stone), "и он появился в лавке");

            int money = game.At(0).Balance;
            Check(game.BuyThing(0, stone).Ok, "предмет куплен");
            Equal(game.At(0).Balance, money - Stuffs.Get(stone).Price, "цена списана");
            Equal(game.At(0).Has(stone), 1, "и лёг на руки");

            // Берём сразу пачкой — цена складывается.
            money = game.At(0).Balance;
            Check(game.BuyThing(0, stone, 4).Ok, "берём сразу четыре");
            Equal(game.At(0).Balance, money - Stuffs.Get(stone).Price * 4, "заплатили за все");
            Equal(game.At(0).Has(stone), 5, "на руках стало пять");

            // Предмет чужого дела всё равно не продадут.
            Kind sign = Stuffs.ForTrade(TradeKind.Banker)[0];
            Check(!game.BuyThing(0, sign).Ok, "чужой товар не продают");

            // В лавке только то, что под наше дело.
            List<Kind> shelf = game.GoodsFor(0);
            Check(shelf.Count > 0, "в лавке есть что купить");
            foreach (Kind good in shelf)
                Equal((long)Stuffs.Get(good).ForKind, (long)TradeKind.Court,
                      "в лавке только под наше дело");

            // Купленное выкладывается на стол, как брусок, и возвращается в руку.
            Land.CornerFor(0, out int myX, out int myZ);
            var where = new Spot(myX + 0.5, myZ + 0.5);
            Check(game.PlaceThing(0, stone, where, 0).Ok, "предмет лёг на стол");
            Equal(game.At(0).Has(stone), 4, "с руки ушёл");
            Equal((long)game.PieceAt(where).Kind, (long)stone, "на столе именно он");
            Check(game.PickUpDomino(0, where).Ok, "и забирается обратно");
            Equal(game.At(0).Has(stone), 5, "вернулся в руку");

            money = game.At(0).Balance;
            Check(game.SellThing(0, stone, 5).Ok, "сдаём всё обратно");
            Equal(game.At(0).Balance,
                  money + (int)(Stuffs.Get(stone).Price * Settings.SellRate) * 5,
                  "вернулась половина за каждый");
            Equal(game.At(0).Has(stone), 0, "на руках пусто");

            // Человечек ходит по столу — но только по своей земле.
            var spot = new Spot(2.5, 3.5);
            Check(!game.MoveWorker(0, worker.Id, spot).Ok, "на ничьей земле человечку нечего делать");
            Check(game.BuyPlot(0, 2, 3).Ok, "купили клетку под него");
            Check(game.MoveWorker(0, worker.Id, spot).Ok, "работник поставлен на стол");
            Check(worker.OnTable, "он на столе");
            Check(worker.Where.Equals(spot), "и в нужном месте");
            Check(game.MoveWorker(0, worker.Id, spot, false).Ok, "и убран обратно");
            Check(!worker.OnTable, "со стола ушёл");

            Check(!game.FireWorker(1, worker.Id).Ok, "чужого не рассчитать");
            money = game.At(0).Balance;
            Check(game.FireWorker(0, worker.Id).Ok, "работник рассчитан");
            Equal(game.At(0).Balance, money + (int)(settings.WorkerPrice * Settings.SellRate),
                  "вернулась половина найма");
            Check(game.WorkerById(worker.Id) == null, "работника больше нет");

            // Отмена возвращает и работников, и их снаряжение.
            Check(game.Undo().Ok, "расчёт отменён");
            Worker back = game.WorkerById(worker.Id);
            Check(back != null, "работник вернулся");
            Check(game.Undo().Ok, "и укладка со стола");
            Check(game.Undo().Ok, "и выход на стол");
            Check(game.Undo().Ok, "и покупка клетки");
            Check(game.Undo().Ok, "и сдача предметов");
            Equal(game.At(0).Has(stone), 5, "предметы снова на руках");
        }

        static void Plots()
        {
            Game game = Fresh(out Settings settings);
            Equal(settings.PlotPrice, 50, "цена участка по умолчанию");
            Equal(game.Plots.Count, 3 * Land.StartPlots, "каждому роздан надел 3×3");
            for (int seat = 0; seat < 3; seat++)
                Equal(game.PlotsOf(seat), Land.StartPlots, "надел места " + seat);

            // продавец участков — отдельная настройка, по умолчанию тот же
            Equal(settings.PlotSeller, settings.Seller, "по умолчанию продавец один");

            // деньги за участок идут именно продавцу участков
            var apart = Settings.Default;
            apart.DaySeconds = 0;
            apart.Seller = 0;
            apart.PlotSeller = 2;
            var names = new List<string> { "Раз", "Два", "Три" };
            Game split = Game.Create(apart, names, out string trouble, new Random(5));
            split?.Begin();
            Check(trouble == null, "партия с разными продавцами создаётся");
            if (split != null)
            {
                int dominoMan = split.At(0).Balance, plotMan = split.At(2).Balance;
                Check(split.BuyPlot(1, 0, 0).Ok, "участок куплен");
                Equal(split.At(2).Balance, plotMan + 50, "деньги ушли продавцу участков");
                Equal(split.At(0).Balance, dominoMan, "продавец брусков не при делах");
                Equal(split.PlotsOf(1), Land.StartPlots + 1, "к наделу прибавилась клетка");
            }

            // продавец участков указан неверно — партии не будет
            apart.PlotSeller = 9;
            Check(Game.Create(apart, names, out _, new Random(5)) == null,
                  "чужой продавец участков не проходит");

            // покупка у продавца: деньги ему, участок покупателю
            int sellerMoney = game.At(0).Balance;
            Check(game.BuyPlot(1, 1, 2).Ok, "участок покупается");
            Equal(game.At(1).Balance, 1500 - 50, "с покупателя списалось");
            Equal(game.At(0).Balance, sellerMoney + 50, "продавцу пришло");
            Equal(game.PlotsOf(1), Land.StartPlots + 1, "участок записан на покупателя");
            Check(game.PlotAt(1, 2) != null, "участок нашёлся по клетке");
            Equal(game.PlotAt(1, 2).Owner, 1, "и хозяин верный");
            Check(game.PlotAt(9, 9) == null, "чужая клетка свободна");

            // занятый участок второй раз не продаётся
            Check(!game.BuyPlot(2, 1, 2).Ok, "занятый участок не купить");
            Equal(game.PlotsOf(2), Land.StartPlots, "и он не записался");

            // продавец берёт себе: деньги уходят из игры
            sellerMoney = game.At(0).Balance;
            Check(game.BuyPlot(0, 1, 1).Ok, "продавец берёт участок себе");
            Equal(game.At(0).Balance, sellerMoney - 50, "деньги ушли из игры");
            Equal(game.PlotsOf(0), Land.StartPlots + 1, "участок у него");

            // продажа обратно за половину
            int had = game.At(1).Balance;
            Check(game.SellPlot(1, 1, 2).Ok, "участок продаётся обратно");
            Equal(game.At(1).Balance, had + 25, "вернулась половина цены");
            Equal(game.PlotsOf(1), Land.StartPlots, "участок больше не его");
            Check(game.PlotAt(1, 2) == null, "клетка снова свободна");

            // чужой участок не продать
            Check(!game.SellPlot(1, 1, 1).Ok, "чужой участок не продать");
            Check(!game.SellPlot(1, 7, 7).Ok, "пустую клетку не продать");

            // не хватает денег
            game.At(2).Balance = 10;
            Check(!game.BuyPlot(2, 8, 8).Ok, "без денег участок не купить");

            // отмена возвращает участок и деньги
            Game other = Fresh(out _);
            int started = other.Plots.Count;
            other.BuyPlot(1, 2, 2);
            Equal(other.Plots.Count, started + 1, "участок куплен");
            other.Undo();
            Equal(other.Plots.Count, started, "отмена убрала участок");
            Equal(other.At(1).Balance, 1500, "и вернула деньги");
            other.Redo();
            Equal(other.Plots.Count, started + 1, "повтор вернул участок");
            Equal(other.PlotAt(2, 2).Owner, 1, "с прежним хозяином");

            // Наделы стоят по краю и не налезают друг на друга.
            // Брусков на руки берём поменьше: на десятерых по десять их не хватит.
            var crowd = Settings.Default;
            crowd.DaySeconds = 0;
            crowd.DominoStart = 7;
            var ten = new List<string>();
            for (int i = 0; i < 10; i++) ten.Add("Игрок " + (i + 1));

            Game full = Game.Create(crowd, ten, out string crowded, new Random(7));
            full?.Begin();
            Check(crowded == null, "партия на десятерых создаётся: " + crowded);
            if (full != null)
            {
                Equal(full.Plots.Count, 10 * Land.StartPlots, "земля роздана всем десятерым");
                for (int seat = 0; seat < 10; seat++)
                {
                    Land.CornerFor(seat, out int left, out int bottom);
                    Check(left == -Land.Edge || left == Land.Edge - Land.StartSide ||
                          bottom == -Land.Edge || bottom == Land.Edge - Land.StartSide,
                          "надел места " + seat + " стоит у края");

                    Plot near = full.PlotAt(left, bottom);
                    Plot far = full.PlotAt(left + Land.StartSide - 1,
                                           bottom + Land.StartSide - 1);
                    Check(near != null && near.Owner == seat, "угол надела за своим местом");
                    Check(far != null && far.Owner == seat, "и дальний угол тоже");
                }
            }

            // Стартовую землю не продают: иначе девять даровых клеток
            // превращались бы в деньги из воздуха.
            Land.CornerFor(1, out int hisX, out int hisZ);
            int purse = game.At(1).Balance;
            Check(!game.SellPlot(1, hisX, hisZ).Ok, "стартовый участок не продать");
            Equal(game.At(1).Balance, purse, "и денег за него не прибавилось");
            Check(game.PlotAt(hisX, hisZ) != null, "участок остался на месте");

            // Купленный — продаётся как раньше.
            Check(game.BuyPlot(1, 0, 1).Ok, "купили обычную клетку");
            Check(game.SellPlot(1, 0, 1).Ok, "и её продать можно");

            // На своей земле можно строить сразу, без покупки.
            Game ready = Fresh(out _);
            Land.CornerFor(0, out int myX, out int myZ);
            Check(ready.PlaceDomino(0, new Spot(myX + 0.5, myZ + 0.5), 0).Ok,
                  "на стартовой земле строится сразу");
            Check(!ready.PlaceDomino(1, new Spot(myX + 0.5, myZ + 0.5), 0).Ok,
                  "а сосед туда не лезет");

            // участок — клетка 1×1, середина смещена на половину
            var plot = new Plot(3, 4, 0);
            Equal((long)(Plot.Side * 100), 100, "сторона участка — единица");
            Equal((long)(plot.Centre.X * 10), 35, "середина по X");
            Equal((long)(plot.Centre.Z * 10), 45, "середина по Z");
        }

        /// <summary>Ход строкой и обратно: по сети он ходит именно так.</summary>
        /// <summary>
        /// Втроём по сети: хозяин один в лобби, двое приходят гостями, партия
        /// начинается уже при всех.
        /// </summary>
        static void Threesome()
        {
            var rules = Settings.Default;
            rules.DaySeconds = 0;
            Game table = Game.Create(rules, new List<string> { "Хозяин" },
                                     out string trouble, new Random(5));
            Check(trouble == null, "стол на одного создан: " + trouble);
            if (table == null) return;

            int port = 7860 + new Random().Next(60);
            Host host;
            try { host = new Host(table, port); }
            catch (Exception error)
            {
                Check(false, "хозяин поднимается: " + error.Message);
                return;
            }

            using (host)
            using (var second = new Guest())
            using (var third = new Guest())
            {
                host.HostSeat = 0;

                Check(second.Connect("127.0.0.1", "Второй", out _, port), "второй вошёл");
                Check(Await(() => { host.Pump(); second.Pump(); return second.Seat >= 0; }),
                      "второму завели карточку");
                Equal(second.Seat, 1, "она вторая по счёту");

                Check(third.Connect("127.0.0.1", "Третий", out _, port), "третий вошёл");
                Check(Await(() => { host.Pump(); third.Pump(); return third.Seat >= 0; }),
                      "третьему тоже завели");
                Equal(third.Seat, 2, "и она третья");
                Equal(table.Cards.Count, 3, "за столом трое");

                // Партию начинает хозяин — уже при всех троих.
                Check(table.Begin().Ok, "партия начата втроём");
                host.Spread();

                Check(Await(() => { host.Pump(); third.Pump();
                                    return third.Table != null &&
                                           third.Table.Cards.Count == 3 &&
                                           third.Table.Started; }),
                      "третий видит начатую партию на троих");

                for (int seat = 0; seat < 3; seat++)
                    Equal(table.PlotsOf(seat), Land.StartPlots,
                          "надел карточки " + seat + " на месте");
                Equal(table.Plots.Count, Land.StartPlots * 3, "и лишней земли нет");

                // Втроём помощник судьи уже нужен, и дела разобраны все.
                Check(table.Crowded, "втроём уже не тесно");
                Check(table.Junior != null, "помощник судьи назначен");
                for (int kind = 0; kind < TradeKinds.Mandatory; kind++)
                    Check(table.TradeOfKind((TradeKind)kind).Owner >= 0,
                          "дело «" + TradeKinds.Name(kind) + "» кому-то досталось");

                // Ход третьего доходит до хозяина и возвращается второму.
                third.Send(Move.CashOut(2, 100));
                Check(Await(() => { host.Pump(); third.Pump();
                                    return table.At(2).Cash == 100; }),
                      "ход третьего исполнен");
                Check(Await(() => { host.Pump(); second.Pump();
                                    return second.Table != null &&
                                           second.Table.At(2).Cash == 100; }),
                      "и виден второму");

                // Иск втроём: истец второй, судит тот, кому досталось дело суда.
                int judge = table.Judge.Seat;
                int plaintiff = judge == 1 ? 2 : 1;
                Guest suing = plaintiff == 1 ? second : third;

                suing.Send(Move.Sue(plaintiff, judge, 200, "занял мою клетку"));
                Check(Await(() => { host.Pump(); suing.Pump();
                                    return table.Suits.Count == 1; }),
                      "иск гостя записан хозяином");
                Check(Await(() => { host.Pump(); second.Pump(); third.Pump();
                                    return third.Table.Suits.Count == 1 &&
                                           second.Table.Suits.Count == 1; }),
                      "и разошёлся обоим гостям");
            }
        }

        static void Latecomer()
        {
            // Гость приходит в лобби, до начала партии: карточку и надел он
            // получает сразу, а начало партии не должно раздать ему второй.
            Settings rules = Settings.Default;
            rules.DaySeconds = 0;
            var names = new List<string> { "Хозяин", "Сосед" };
            Game game = Game.Create(rules, names, out string trouble, new Random(3));
            Check(trouble == null, "партия под лобби создана: " + trouble);

            Check(game.Plots.Count == 0, "до начала земли нет ни у кого");

            Card guest = game.AddCard("Гость");
            Check(guest != null, "гость сел за стол");
            Equal(game.Plots.Count, Land.StartPlots, "и сразу получил свой надел");

            Check(game.Begin().Ok, "партия начата");
            Equal(game.Plots.Count, Land.StartPlots * game.Cards.Count,
                  "наделов ровно по числу карточек");

            // Клетки не двоятся: на каждой ровно один участок.
            var seen = new HashSet<string>();
            foreach (Plot plot in game.Plots)
                Check(seen.Add(plot.X + ";" + plot.Z),
                      "клетка (" + plot.X + ";" + plot.Z + ") одна");

            // Клетка надела и правда одна: разрешение на ней ставится разом,
            // а не остаётся вторым слоем под первым.
            Land.CornerFor(guest.Seat, out int left, out int bottom);
            Plot corner = game.PlotAt(left, bottom);
            Check(corner != null && corner.Owner == guest.Seat, "угол надела — гостя");
            Check(game.AllowOnPlot(guest.Seat, left, bottom, 0).Ok, "гость пустил хозяина");
            Check(game.PlotAt(left, bottom).Lets(0), "разрешение видно на клетке");
        }

        static void Stuff()
        {
            // Список предметов идёт по делам, а рука и стол — по виду.
            // Раскладка должна их сводить: столб — это столб, а не балка.
            for (int kind = 0; kind < Stuffs.Count; kind++)
                Equal((long)Stuffs.Get(kind).Kind, kind,
                      "предмет №" + kind + " на своём месте");

            foreach (Thing thing in Stuffs.All)
                Check(Stuffs.Get(thing.Kind).Name == thing.Name,
                      "«" + thing.Name + "» находится по своему виду");
        }

        static void Bots()
        {
            Game game = Fresh(out _);

            // Бота собирают из своего человечка, плитки, столба и десяти
            // миллионов. Всё своё: чужого человечка не переделаешь.
            Check(game.HireWorker(0, "Сборщик").Ok, "человечек нанят");
            Worker worker = game.WorkersOf(0)[0];

            Trade bricks = game.TradeOfKind(TradeKind.Dominoes);
            Trade land = game.TradeOfKind(TradeKind.Plots);
            if (bricks.Owner != 0)
                Check(game.HandTrade(bricks.Owner, bricks.Id, 0).Ok, "дело брусков у нас");
            if (land.Owner != 0)
                Check(game.HandTrade(land.Owner, land.Id, 0).Ok, "дело участков у нас");

            Check(game.AddMoney(0, Game.BotPrice + 100000).Ok, "денег на бота хватает");
            Check(game.AssignWorker(0, worker.Id, bricks.Id).Ok, "человечек на деле брусков");
            Check(game.BuyThing(0, Kind.Slab).Ok, "плита куплена");
            Check(game.AssignWorker(0, worker.Id, land.Id).Ok, "он же на деле участков");
            Result got = game.BuyThing(0, Kind.Post); Check(got.Ok, "столб куплен: " + got.Message);

            Check(!game.MakeBot(0, worker.Id).Ok, "с рук детали не идут, их надо выложить");

            Land.CornerFor(0, out int left, out int bottom);
            var slabSpot = new Spot(left + 0.5, bottom + 0.5);
            var postSpot = new Spot(left + 1.5, bottom + 0.5);
            Check(game.PlaceThing(0, Kind.Slab, slabSpot, 0).Ok, "плита легла на участок");
            Check(!game.MakeBot(0, worker.Id).Ok, "одной плиты мало");
            Result put = game.PlaceThing(0, Kind.Post, postSpot, 0); Check(put.Ok, "столб встал: " + put.Message);

            int purse = game.At(0).Balance, pieces = game.Table.Count;
            Result made = game.MakeBot(0, worker.Id); Check(made.Ok, "бот собран: " + made.Message);
            Check(worker.IsBot, "человечек стал ботом");
            Equal(game.At(0).Balance, purse - Game.BotPrice, "десять миллионов списаны");
            Equal(game.Table.Count, pieces - 2, "плита и столб ушли со стола");
            Equal(game.BotsOf(0).Count, 1, "бот у нас один");
            Check(!game.MakeBot(0, worker.Id).Ok, "дважды одного не соберёшь");

            // Бот стоит на деле и обслуживает сам.
            Check(game.BotOn(land.Id) == worker, "бот стоит на деле участков");
            Result served = game.UseService(1, land.Id);
            Check(served.Ok, "услугой воспользовались");
            Check(served.Message.Contains("Обслужил"), "и обслужил её бот");

            // Разобрали: половина денег назад, человечек остался.
            purse = game.At(0).Balance;
            Check(game.BreakBot(0, worker.Id).Ok, "бот разобран");
            Check(!worker.IsBot, "снова человечек");
            Equal(game.At(0).Balance, purse + (int)(Game.BotPrice * Settings.SellRate),
                  "половина вернулась");
            Equal(game.WorkersOf(0).Count, 1, "человечек никуда не делся");
            Check(!game.BreakBot(0, worker.Id).Ok, "не бота не разобрать");

            Check(game.HireWorker(1).Ok, "сосед нанял своего");
            Check(!game.MakeBot(0, game.WorkersOf(1)[0].Id).Ok, "чужого не соберёшь");
        }

        /// <summary>
        /// Выгон из-за стола: всё нажитое уходит банку, а ходить выгнанный
        /// больше не может.
        /// </summary>
        static void Kicking()
        {
            Game game = Fresh(out _);

            // Готовим второму хозяйство: деньги, вещи, бруски на столе, дело.
            Check(game.AddMoney(1, 5000).Ok, "деньги на счёт");
            Check(game.CashOut(1, 300).Ok, "часть в наличку");
            Check(game.BuyBusiness(1, 1).Ok, "бизнес куплен");

            Land.CornerFor(1, out int left, out int bottom);
            Check(game.PlaceDomino(1, new Spot(left + 0.5, bottom + 0.5), 0).Ok,
                  "брусок лёг на свой участок");
            Check(game.HireWorker(1, "Помощник").Ok, "работник нанят");
            Check(game.OpenTrade(1, TradeKind.Custom, "Стройка", "строит", 20).Ok,
                  "своё дело открыто");

            Trade court = game.TradeOfKind(TradeKind.Court);
            if (court.Owner != 1) Check(game.HandTrade(court.Owner, court.Id, 1).Ok,
                                        "суд передан второму");

            Check(game.Sue(2, 1, 100, "мешал строить").Ok, "на него подали иск");
            Equal(game.PlotsOf(1), Land.StartPlots, "земля при нём");

            int pieces = game.Table.Count, trades = game.Trades.Count;

            Check(!game.Kick(0, 0).Ok, "себя не выгоняют");
            Check(!game.Kick(0, 99).Ok, "и несуществующего тоже");

            Check(game.Kick(0, 1).Ok, "второго выгнали");
            Check(game.IsKicked(1), "он больше не за столом");

            Card gone = game.At(1);
            Equal(gone.Balance, 0, "денег не осталось");
            Equal(gone.Cash, 0, "и налички тоже");
            Equal(gone.Businesses, 0, "бизнесы ушли банку");
            Equal(gone.Dominoes, 0, "бруски с рук ушли банку");
            Equal(game.Table.Count, pieces - 1, "и со стола его брусок убрали");
            Equal(game.PlotsOf(1), 0, "земли за ним не числится");
            Equal(game.WorkersOf(1).Count, 0, "работников тоже нет");
            Equal(game.Trades.Count, trades - 1, "своё дело закрылось");
            Equal(game.TradeOfKind(TradeKind.Court).Owner, -1,
                  "а обязательное освободилось");
            Check(game.Suits[0].Closed, "иск против него закрыт без выплат");
            Equal(game.Suits[0].Awarded, 0, "и никто ничего не платит");

            // Земля стала ничьей — её можно купить снова.
            Check(game.PlotAt(left, bottom) == null || game.PlotAt(left, bottom).Owner < 0,
                  "клетка стала ничьей");
            Check(game.BuyPlot(2, left, bottom).Ok, "и её купил другой");

            // Выгнанный не ходит вовсе — проверяем через тот же разбор ходов,
            // которым ходят окна и сеть.
            Check(!Move.CashOut(1, 10).Apply(game).Ok, "выгнанный не ходит");
            Check(!Move.Hire(1, "Ещё один").Apply(game).Ok, "и не нанимает");
            Check(!Move.Sue(1, 0, 50, "обидно").Apply(game).Ok, "и в суд не подаёт");
            Check(Move.Transfer(2, 0, 10).Apply(game).Ok, "а остальные ходят как ходили");

            // Отмена возвращает человека со всем добром. После выгона были
            // чужие ходы — их снимаем первыми.
            Check(game.Undo().Ok, "чужой перевод отменился");
            Check(game.Undo().Ok, "чужая покупка участка отменилась");
            Check(game.Undo().Ok, "выгон отменяется");
            Check(!game.IsKicked(1), "он снова за столом");
            Equal(game.At(1).Businesses, 1, "и бизнес вернулся");
            Equal(game.PlotsOf(1), Land.StartPlots, "и земля тоже");

            Check(game.Redo().Ok, "и возвращается");
            Check(game.IsKicked(1), "снова выгнан");

            // Прощение возвращает за стол, но не имущество.
            Check(game.Pardon(0, 1).Ok, "выгнанного простили");
            Check(!game.IsKicked(1), "он опять играет");
            Equal(game.At(1).Balance, 0, "а нажитое осталось в банке");
            Check(Move.Hire(2, "Свой").Apply(game).Ok, "стол работает дальше");

            // Выгнали продавца — торгует следующий, а отмена возвращает всё.
            Game trade = Fresh(out _);
            int seller = trade.Settings.Seller;
            int other = seller == 0 ? 1 : 0;
            Check(trade.Kick(other, seller).Ok, "продавца выгнали");
            Check(trade.Settings.Seller != seller, "кучка перешла живому");
            Check(!trade.Seller.Kicked, "и продавец за столом");
            Check(trade.Undo().Ok, "выгон продавца отменяется");
            Equal(trade.Settings.Seller, seller, "и торговля вернулась");

            // Выгон переживает пересылку по сети.
            Check(game.Kick(0, 1).Ok, "выгнали снова");
            Game copy = Game.Empty(3);
            Check(copy.Import(game.Export()), "состояние прочиталось");
            Check(copy.IsKicked(1), "и выгнанный остался выгнанным");
            Check(!copy.IsKicked(2), "а остальные — нет");
        }

        static void Court()
        {
            Game game = Fresh(out _);

            Card judge = game.Judge;
            Check(judge != null, "суд за столом есть");
            Check(game.Junior != null, "и помощник судьи втроём есть");

            // Истец не из судейских: обычная тяжба.
            int plaintiff = -1;
            foreach (Card card in game.Cards)
                if (card != judge && card != game.Junior) { plaintiff = card.Seat; break; }
            int accused = judge.Seat;
            Check(plaintiff >= 0, "нашёлся истец не из судейских");

            Check(!game.Sue(plaintiff, accused, 0, "ни за что").Ok, "иск без суммы не подают");
            Check(!game.Sue(plaintiff, plaintiff, 100, "сам на себя").Ok, "на себя не подают");

            Check(game.Sue(plaintiff, accused, 300, "сломал мою башню").Ok, "иск подан");
            Equal(game.Suits.Count, 1, "иск записан");

            Suit suit = game.Suits[0];
            Equal(suit.Amount, 300, "сумма записана");
            Equal(suit.Story, "сломал мою башню", "и рассказ истца тоже");
            Check(!suit.NeedsConsent, "обычному иску согласия не надо");

            // Решает только судья и только не меньше запрошенного.
            Check(!game.Decide(plaintiff, suit.Id, accused, plaintiff, 300).Ok, "не судья не решает");
            Check(!game.Decide(judge.Seat, suit.Id, accused, plaintiff, 200).Ok,
                  "меньше запрошенного нельзя");

            // Помощник советует, но не решает.
            Check(!game.Advise(plaintiff, suit.Id, "я бы отказал").Ok, "советует только помощник");
            Check(game.Advise(game.Junior.Seat, suit.Id, "башня была ничья").Ok,
                  "помощник подсказал");
            Equal(suit.Advice.Count, 1, "подсказка записана");
            Check(!game.Decide(game.Junior.Seat, suit.Id, accused, plaintiff, 300).Ok,
                  "помощник решать не может");

            int hisPurse = game.At(accused).Balance, herPurse = game.At(plaintiff).Balance;
            Check(game.Decide(judge.Seat, suit.Id, accused, plaintiff, 400, "башня была его").Ok,
                  "судья присудил больше просимого");
            Equal(game.At(accused).Balance, hisPurse - 400, "с ответчика списали");
            Equal(game.At(plaintiff).Balance, herPurse + 400, "истцу пришло");
            Check(suit.Closed, "иск закрыт");
            Equal(suit.Getter, plaintiff, "деньги ушли истцу");
            Equal(suit.Verdict, "башня была его", "и объяснение судьи записано");
            Check(!game.Decide(judge.Seat, suit.Id, accused, plaintiff, 400).Ok, "дважды не решают");

            // Судья волен назначить платить самого истца: деньги уходят из игры.
            Check(game.Sue(plaintiff, accused, 100, "и снова он").Ok, "второй иск подан");
            Suit second = game.Suits[1];
            herPurse = game.At(plaintiff).Balance;
            hisPurse = game.At(accused).Balance;
            Check(game.Decide(judge.Seat, second.Id, plaintiff, -1, 100).Ok,
                  "платит сам истец, и деньги уходят из игры");
            Equal(game.At(plaintiff).Balance, herPurse - 100, "истец и заплатил");
            Equal(game.At(accused).Balance, hisPurse, "ответчику ничего не пришло");

            // Судья волен присудить деньги не истцу, а третьему: бывает, что
            // пострадал вовсе не тот, кто подал.
            int outsider = game.Junior.Seat;
            Check(game.Sue(plaintiff, accused, 70, "и опять он").Ok, "четвёртый иск подан");
            Suit toOutsider = game.Suits[game.Suits.Count - 1];
            int hadOutsider = game.At(outsider).Balance;
            hisPurse = game.At(accused).Balance;
            Check(!game.Decide(judge.Seat, toOutsider.Id, accused, accused, 70).Ok,
                  "сам себе не платят");
            Check(game.Decide(judge.Seat, toOutsider.Id, accused, outsider, 70).Ok,
                  "платят третьему");
            Equal(game.At(outsider).Balance, hadOutsider + 70, "третий и получил");
            Equal(game.At(accused).Balance, hisPurse - 70, "а платил ответчик");

            // Отказ: никто никому ничего не должен.
            Check(game.Sue(plaintiff, accused, 50, "третий раз").Ok, "третий иск подан");
            Suit third = game.Suits[game.Suits.Count - 1];
            hisPurse = game.At(accused).Balance;
            Check(!game.Dismiss(plaintiff, third.Id).Ok, "отказывает только судья");
            Check(game.Dismiss(judge.Seat, third.Id).Ok, "суд отказал");
            Equal(game.At(accused).Balance, hisPurse, "деньги не тронуты");
            Check(third.Closed && third.Payer < 0, "иск закрыт без выплаты");

            // Судья судится только с согласия второго судьи.
            Check(game.Sue(judge.Seat, plaintiff, 200, "он мне мешал").Ok, "судья подал иск");
            Suit ofJudge = game.Suits[game.Suits.Count - 1];
            Check(ofJudge.NeedsConsent, "иск судьи ждёт согласия");
            Check(!game.Decide(judge.Seat, ofJudge.Id, plaintiff, judge.Seat, 200).Ok,
                  "без согласия не решить");
            Check(!game.Consent(plaintiff, ofJudge.Id).Ok, "согласие даёт не всякий");
            Check(!game.Consent(judge.Seat, ofJudge.Id).Ok, "и не сам истец");
            Check(game.Consent(game.Junior.Seat, ofJudge.Id).Ok, "второй судья согласен");
            Check(!ofJudge.NeedsConsent, "согласие получено");
            Check(game.Decide(judge.Seat, ofJudge.Id, plaintiff, judge.Seat, 200).Ok,
                  "теперь иск разобран");

            // Отмена откатывает и решение суда.
            Check(game.Undo().Ok, "решение отменено");
            // После отмены иски в игре — новые копии: старую ссылку не берём.
            Check(!game.SuitById(ofJudge.Id).Closed, "иск снова открыт");
            Check(game.Redo().Ok, "и возвращается");
            Check(game.SuitById(ofJudge.Id).Closed, "иск снова решён");

            // Вдвоём помощника нет, и судейских исков тоже.
            Game duel = Fresh(out _, players: 2);
            Check(!duel.Crowded, "вдвоём тесно");
            Check(duel.Junior == null, "вдвоём помощника судьи нет");
            Card lonely = duel.Judge;
            Check(lonely != null, "а судья есть и вдвоём");
            int other = lonely.Seat == 0 ? 1 : 0;
            Check(!duel.Sue(lonely.Seat, other, 100, "вдвоём").Ok, "вдвоём судья не судится");
            Check(duel.Sue(other, lonely.Seat, 100, "обычный иск").Ok, "обычный иск вдвоём идёт");
            Check(!duel.Advise(other, duel.Suits[0].Id, "совет").Ok, "и советовать вдвоём некому");
        }

        static void Moves()
        {
            var moves = new List<Move>
            {
                Move.Transfer(0, 1, 250),
                Move.Place(2, new Spot(-5.25, -4.5), 90, Pose.Edge),
                Move.OpenTrade(1, TradeKind.Custom, "Извоз", "довожу до края стола", 40),
                Move.MoveWorker(0, 7, new Spot(1.5, -2.25), true),
                Move.AllowEverywhere(2, 0, false),
                Move.Hire(1, "Петрович"),
                Move.Sue(2, 0, 300, "уронил мою башню, пока тянулся за бруском"),
                Move.Decide(1, 4, 2, 0, 500, "так вышло"),
                Move.Advise(0, 4, "башня стояла на общей клетке"),
                Move.Consent(0, 4),
                Move.Dismiss(1, 4),
                Move.MakeBot(2, 9),
                Move.BreakBot(2, 9),
                Move.BuyToStock(0, 12),
                Move.SellDominoes(1, 3),
            };

            foreach (Move sent in moves)
            {
                Check(Move.Read(sent.Write(), out Move got), "ход читается обратно");
                Equal((long)got.Deed, (long)sent.Deed, "тот же ход");
                Equal(got.Seat, sent.Seat, "тот же игрок");
                Equal(got.A, sent.A, "первое число");
                Equal(got.B, sent.B, "второе число");
                Equal(got.C, sent.C, "третье число");
                Equal((long)(got.X * 10000), (long)(sent.X * 10000), "точка по X");
                Equal((long)(got.Z * 10000), (long)(sent.Z * 10000), "точка по Z");
                Equal(got.Text, sent.Text, "текст хода");
            }

            Check(!Move.Read("мусор", out _), "мусор ходом не считается");
            Check(!Move.Read("", out _), "пустая строка тоже");

            // Ход, пришедший строкой, делает в правилах то же, что и вызов руками.
            Game byHand = Fresh(out _), byWire = Fresh(out _);
            Check(byHand.Transfer(0, 1, 250).Ok, "перевод руками");

            Check(Move.Read(Move.Transfer(0, 1, 250).Write(), out Move wired), "перевод строкой");
            Check(wired.Apply(byWire).Ok, "и он проходит");
            Equal(byWire.At(0).Balance, byHand.At(0).Balance, "счета сошлись");
            Equal(byWire.At(1).Balance, byHand.At(1).Balance, "и у второго тоже");
        }

        /// <summary>Состояние партии строкой: хозяин шлёт, гость накладывает.</summary>
        static void StateText()
        {
            Game host = Fresh(out _);
            Land.CornerFor(0, out int x, out int z);

            host.Transfer(0, 1, 300);
            host.BuyBusiness(1, 3);
            host.PlaceDomino(0, new Spot(x + 0.4, z + 0.6), 90, Pose.Upright);
            host.HireWorker(0, "Петрович");
            host.OpenTrade(2, TradeKind.Custom, "Извоз", "довожу до края", 40);
            host.AllowEverywhere(0, 1, true);
            host.NextDay();

            Game guest = Game.Empty(3);
            Check(guest != null, "пустая партия заводится");
            Check(guest.Import(host.Export()), "состояние накладывается");

            Equal(guest.Day, host.Day, "день сошёлся");
            Equal(guest.Stock, host.Stock, "кучка сошлась");
            Equal(guest.Cards.Count, host.Cards.Count, "карточек столько же");
            Equal(guest.Plots.Count, host.Plots.Count, "участков столько же");
            Equal(guest.Table.Count, host.Table.Count, "брусков на столе столько же");
            Equal(guest.Trades.Count, host.Trades.Count, "дел столько же");
            Equal(guest.Workers.Count, host.Workers.Count, "работников столько же");

            for (int seat = 0; seat < host.Cards.Count; seat++)
            {
                Equal(guest.At(seat).Name, host.At(seat).Name, "имя карточки " + seat);
                Equal(guest.At(seat).Balance, host.At(seat).Balance, "счёт " + seat);
                Equal(guest.At(seat).Cash, host.At(seat).Cash, "наличка " + seat);
                Equal(guest.At(seat).Businesses, host.At(seat).Businesses, "бизнесы " + seat);
                Equal(guest.At(seat).Dominoes, host.At(seat).Dominoes, "бруски " + seat);
                Equal(guest.At(seat).Serial, host.At(seat).Serial, "серийник " + seat);
                Equal(guest.At(seat).Colour, host.At(seat).Colour, "цвет " + seat);
            }

            Placed piece = guest.Table[0];
            Equal(piece.Id, host.Table[0].Id, "номер бруска");
            Equal((long)piece.Pose, (long)host.Table[0].Pose, "положение бруска");
            Equal((long)(piece.Spot.X * 1000), (long)(host.Table[0].Spot.X * 1000), "место бруска");

            Check(guest.PlotAt(x, z).Lets(1), "разрешение на землю приехало");
            Equal(guest.Trades[guest.Trades.Count - 1].Name, "Извоз", "своё дело приехало");
            Equal(guest.Workers[0].Name, "Петрович", "работник приехал");

            // Гость может ходить дальше от полученного состояния — и приходит
            // туда же, куда пришёл бы хозяин.
            Check(guest.Transfer(1, 2, 100).Ok, "гость делает свой ход");
            Check(host.Transfer(1, 2, 100).Ok, "и хозяин тот же");
            Equal(guest.At(2).Balance, host.At(2).Balance, "оба насчитали одно");

            Check(!guest.Import("мусор"), "мусор не накладывается");
            Check(!guest.Import(""), "пустое тоже");
            Equal(guest.Cards.Count, 3, "и от мусора состояние не пострадало");
        }

        /// <summary>
        /// Настоящий разговор по сети: хозяин и гость на 127.0.0.1.
        ///
        /// Проверяем не выдумку, а живые сокеты — иначе «работает» означало бы
        /// только «собирается».
        /// </summary>
        static void Network()
        {
            Game table = Fresh(out _);
            int port = 7800 + new Random().Next(120);

            Host host;
            try { host = new Host(table, port); }
            catch (Exception error)
            {
                Check(false, "хозяин поднимается: " + error.Message);
                return;
            }

            using (host)
            using (var guest = new Guest())
            {
                Check(guest.Connect("127.0.0.1", "Гость", out string problem, port),
                      "гость подключается: " + problem);

                // Состояние отдаёт хозяин, как только разберёт пришедших.
                Check(Await(() => { host.Pump(); guest.Pump();
                                    return guest.Table != null &&
                                           guest.Table.Cards.Count == 3; }),
                      "гость получил стол");
                Equal(guest.Table.At(0).Balance, table.At(0).Balance, "счета совпали");

                // Карточку хозяин закрепляет сам, ею и ходим.
                Check(Await(() => { host.Pump(); guest.Pump(); return guest.Seat >= 0; }),
                      "гостю досталась карточка");

                // Ход гостя считает хозяин, и новое состояние возвращается всем.
                guest.Send(Move.Transfer(guest.Seat, 2, 250));
                Check(Await(() => { host.Pump(); guest.Pump();
                                    return table.At(2).Balance == 1750; }),
                      "ход гостя исполнен хозяином");
                Check(Await(() => { guest.Pump(); return guest.Table.At(2).Balance == 1750; }),
                      "и вернулся гостю");

                // Отказ приходит тому, кто просил, а стол не меняется.
                string refusal = null;
                guest.Note += line => { if (line.StartsWith("не вышло")) refusal = line; };
                guest.Send(Move.Transfer(guest.Seat, 2, 999999));
                Check(Await(() => { host.Pump(); guest.Pump(); return refusal != null; }),
                      "отказ дошёл до гостя");
                Equal(table.At(2).Balance, 1750, "и стол от него не поехал");

                // Сказанное разлетается по ленте.
                string said = null;
                guest.Note += line => { if (line.Contains("привет")) said = line; };
                guest.Say("привет");
                Check(Await(() => { host.Pump(); guest.Pump(); return said != null; }),
                      "сказанное дошло");

                // Ход хозяина тоже доезжает до гостя.
                table.NextDay();
                host.Spread();
                Check(Await(() => { guest.Pump(); return guest.Table.Day == table.Day; }),
                      "день у гостя тот же");
            }
        }

        /// <summary>
        /// Карточка закреплена за гостем: чужой не походишь, время и отмена —
        /// дело хозяина, а если свободных карточек нет, стол растёт.
        /// </summary>
        static void Binding()
        {
            Game table = Fresh(out _);
            int port = 7930 + new Random().Next(60);

            Host host;
            try { host = new Host(table, port); }
            catch (Exception error)
            {
                Check(false, "хозяин поднимается: " + error.Message);
                return;
            }

            using (host)
            using (var first = new Guest())
            using (var second = new Guest())
            {
                host.HostSeat = 0;                       // хозяин играет первой

                Check(first.Connect("127.0.0.1", "Первый", out _, port), "первый вошёл");
                Check(Await(() => { host.Pump(); first.Pump(); return first.Seat >= 0; }),
                      "и получил карточку");
                Equal(first.Seat, 1, "хозяйскую ему не дали");

                Check(second.Connect("127.0.0.1", "Второй", out _, port), "второй вошёл");
                Check(Await(() => { host.Pump(); second.Pump(); return second.Seat >= 0; }),
                      "и тоже получил");
                Equal(second.Seat, 2, "а вторая уже занята первым");

                // Чужой карточкой не походишь.
                string refusal = null;
                first.Note += line => { if (line.StartsWith("не вышло")) refusal = line; };

                int had = table.At(2).Balance;
                first.Send(Move.CashOut(2, 100));
                Check(Await(() => { host.Pump(); first.Pump(); return refusal != null; }),
                      "чужой ход отбит");
                Equal(table.At(2).Balance, had, "и денег не тронул");

                // Своей — пожалуйста.
                refusal = null;
                first.Send(Move.CashOut(1, 100));
                Check(Await(() => { host.Pump(); first.Pump(); return table.At(1).Cash == 100; }),
                      "своей карточкой ходит");
                Check(refusal == null, "и без отказа");

                // Время и отмена — только у хозяина.
                int day = table.Day;
                first.Send(Move.NextDay(1));
                Check(Await(() => { host.Pump(); first.Pump(); return refusal != null; }),
                      "день гостю не сменить");
                Equal(table.Day, day, "и день не сменился");

                    // Стол без хозяина: время двигают сами гости, если так велено.
                host.GuestsRuleTime = true;
                refusal = null;
                int was = table.Day;
                first.Send(Move.NextDay(1));
                Check(Await(() => { host.Pump(); first.Pump(); return table.Day == was + 1; }),
                      "на вольнице день двигает гость");
                Check(refusal == null, "и без отказа");
                host.GuestsRuleTime = false;

                // Занятую карточку не отобрать.
                refusal = null;
                second.Note += line => { if (line.StartsWith("не вышло")) refusal = line; };
                second.Claim(1);
                Check(Await(() => { host.Pump(); second.Pump(); return refusal != null; }),
                      "занятую карточку не занять");
                Equal(second.Seat, 2, "и своя осталась при нём");
            }

            // Стол на одного: карточки для гостей заводятся сами.
            var alone = Settings.Default;
            alone.DaySeconds = 0;
            Game solo = Game.Create(alone, new List<string> { "Хозяин" }, out string trouble,
                                    new Random(3));
            Check(trouble == null, "партия на одного создаётся: " + trouble);
            if (solo == null) return;

            solo.Begin();                    // из лобби в игру
            Equal(solo.Cards.Count, 1, "поначалу одна карточка");
            Equal(solo.PlotsOf(0), Land.StartPlots, "и надел при ней");

            Card joined = solo.AddCard("Пришедший");
            Check(joined != null, "гостю завели карточку");
            Equal(solo.Cards.Count, 2, "за столом стало двое");
            Equal(joined.Name, "Пришедший", "с его именем");
            Equal(joined.Balance, alone.StartBalance, "и стартовым балансом");
            Equal(solo.PlotsOf(joined.Seat), Land.StartPlots, "и своим наделом");
            Check(joined.Dominoes > 0, "и брусками из кучки");

            // Земля новичка не налезла на хозяйскую.
            Land.CornerFor(0, out int hx, out int hz);
            Equal(solo.PlotAt(hx, hz).Owner, 0, "хозяйская клетка осталась хозяйской");

            // Гость видит ровно те карточки, что есть у хозяина, — ни одной
            // лишней. Из-за лишних он щёлкал по несуществующей и получал
            // «нет такой карточки».
            int lonely = 7995 + new Random().Next(4);
            Host alone2;
            try { alone2 = new Host(solo, lonely); }
            catch (Exception error)
            {
                Check(false, "хозяин-одиночка поднимается: " + error.Message);
                return;
            }

            using (alone2)
            using (var comer = new Guest())
            {
                Equal(comer.Table == null ? 0 : comer.Table.Cards.Count, 0,
                      "до подключения стола нет вовсе");

                Check(comer.Connect("127.0.0.1", "Третий", out _, lonely), "гость вошёл");
                Check(Await(() => { alone2.Pump(); comer.Pump();
                                    return comer.Table != null &&
                                           comer.Table.Cards.Count == solo.Cards.Count; }),
                      "у гостя столько же карточек, сколько у хозяина");
                Check(comer.Seat >= 0 && comer.Seat < comer.Table.Cards.Count,
                      "и его карточка есть в этом списке");
            }
        }

        /// <summary>
        /// Дверь не закрывается от осечки в окне.
        ///
        /// Трёхмерная игра ругается, если в неё пишут не из её нити, — и
        /// раньше от этого умирала сама нить двери: первый гость входил, а
        /// второму и третьему карточка уже не доставалась.
        /// </summary>
        static void Doorway()
        {
            Game table = Fresh(out _);
            int port = 7710 + new Random().Next(60);

            Host host;
            try { host = new Host(table, port); }
            catch (Exception error)
            {
                Check(false, "хозяин поднимается: " + error.Message);
                return;
            }

            using (host)
            using (var first = new Guest())
            using (var second = new Guest())
            using (var third = new Guest())
            {
                host.HostSeat = 0;

                // Окно, которое падает на каждой строчке ленты.
                int heard = 0;
                host.Note += line => { heard++; throw new Exception("окно споткнулось"); };

                Check(first.Connect("127.0.0.1", "Первый", out _, port), "первый вошёл");
                Check(Await(() => { host.Pump(); first.Pump(); return first.Seat == 1; }),
                      "первому досталась карточка");

                Check(second.Connect("127.0.0.1", "Второй", out _, port), "второй вошёл");
                Check(Await(() => { host.Pump(); second.Pump(); return second.Seat == 2; }),
                      "и второму тоже, хоть окно и падало");

                Check(third.Connect("127.0.0.1", "Третий", out _, port), "третий вошёл");
                Check(Await(() => { host.Pump(); third.Pump(); return third.Seat == 3; }),
                      "и третьему завели свою");

                Check(heard > 0, "окно всё это время звали");
                Equal(table.Cards.Count, 4, "за столом четверо");
            }
        }

        /// <summary>
        /// Пока хозяин не прислал партию, стола у гостя нет.
        ///
        /// Раньше на его место подставлялся пустой стол на одну карточку, и
        /// гость, попавший не туда, видел «Место 1» с полутора тысячами и
        /// думал, что играет. Теперь молчание видно как молчание.
        /// </summary>
        static void Waiting()
        {
            // Никто не слушает: подключиться не выйдет вовсе.
            using (var nobody = new Guest())
            {
                Check(!nobody.Connect("127.0.0.1", "Никто", out _, 7699),
                      "в пустоту не подключиться");
                Check(nobody.Table == null, "и стола после этого нет");
            }

            Game table = Fresh(out _);
            int port = 7670 + new Random().Next(25);

            Host host;
            try { host = new Host(table, port); }
            catch (Exception error)
            {
                Check(false, "хозяин поднимается: " + error.Message);
                return;
            }

            using (host)
            using (var guest = new Guest())
            {
                Check(guest.Connect("127.0.0.1", "Гость", out _, port), "гость вошёл");
                Check(guest.Table == null, "до письма хозяина стола нет");

                // Хозяин молчит — ждать бесполезно, и это видно.
                Check(!guest.WaitForTable(120), "молчащий стол так и не пришёл");

                // А как разобрал пришедших — стол появился.
                Check(Await(() => { host.Pump(); guest.Pump(); return guest.Table != null; }),
                      "разобрал — и стол пришёл");
                Equal(guest.Table.Cards.Count, table.Cards.Count,
                      "карточек столько же, сколько у хозяина");
            }
        }

        /// <summary>Подождать, пока условие сбудется. Сеть не мгновенна.</summary>
        static bool Await(Func<bool> ready, int millis = 3000)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < millis)
            {
                if (ready()) return true;
                System.Threading.Thread.Sleep(10);
            }
            return ready();
        }

        /// <summary>
        /// Имя стола вместо адреса: вывеска хозяина и поиск гостя.
        ///
        /// Проверяем живой сетью, а не выдумкой: маячок и правда должен
        /// отзываться на вопрос, заданный в сеть.
        /// </summary>
        static void Names()
        {
            // Ответ читается обратно тем же, чем написан.
            string said = Sign.Describe("Стол у окна", 7788, 4, 2);
            Check(Sign.Read(said, "10.0.0.7", out Sign.Found back), "вывеска читается");
            Equal(back.Name, "Стол у окна", "имя стола");
            Equal(back.Port, 7788, "порт игры");
            Equal(back.Players, 4, "карточек за столом");
            Equal(back.Guests, 2, "людей в игре");
            Equal(back.Address, "10.0.0.7", "адрес берётся у ответившего");

            Check(!Sign.Read("чужая программа", "10.0.0.7", out _), "чужое не читаем");
            Check(!Sign.Read(null, "10.0.0.7", out _), "и пустое тоже");

            // Пустое имя вывеску не портит — вместо него ставится своё.
            Check(Sign.Read(Sign.Describe("  ", 7788, 2, 0), "1.2.3.4", out Sign.Found blank),
                  "безымянная вывеска читается");
            Check(blank.Name.Length > 0, "и имя у неё всё же есть");

            // Настоящий поиск: маячок отвечает на вопрос, заданный в сеть.
            int port = 7850 + new Random().Next(60);
            Beacon sign;
            try { sign = new Beacon("Проверка", 7788, 3, 1, port); }
            catch (Exception error)
            {
                Check(false, "вывеска вешается: " + error.Message);
                return;
            }

            using (sign)
            {
                List<Sign.Found> tables = Search.Look(900, port);
                Check(tables.Count > 0, "стол нашёлся по сети");

                bool ours = false;
                foreach (Sign.Found table in tables)
                    if (table.Name == "Проверка" && table.Players == 3) ours = true;
                Check(ours, "и это наш стол");

                Sign.Found? byName = Search.ByName("проверка", 900, port);
                Check(byName != null, "стол находится по имени, хоть строчными");
                Check(byName == null || byName.Value.Port == 7788, "и порт игры при нём");

                Check(Search.ByName("такого нет", 400, port) == null,
                      "чужое имя не находится");
            }
        }

        /// <summary>
        /// Лобби: люди сходятся, разбирают дела наперегонки, хозяин начинает.
        /// </summary>
        static void Lobby()
        {
            var rules = Settings.Default;
            rules.DaySeconds = 0;
            var names = new List<string> { "Раз", "Два", "Три" };

            Game game = Game.Create(rules, names, out string problem, new Random(4));
            Check(problem == null, "партия создаётся: " + problem);
            if (game == null) return;

            Check(!game.Started, "поначалу это лобби");
            Equal(game.Plots.Count, 0, "земля ещё не роздана");
            Equal(game.Trades.Count, TradeKinds.Mandatory, "дела заведены");

            foreach (Trade trade in game.Trades)
                Check(trade.Owner < 0, "и все они пока ничьи");

            // До начала ходить нельзя — ни деньгами, ни брусками.
            Check(!game.Transfer(0, 1, 100).Ok, "переводить рано");
            Check(!game.BuyBusiness(0, 1).Ok, "покупать рано");
            Check(!game.NextDay().Ok, "и день двигать рано");

            // Кто первый занял, того и дело.
            Trade court = game.TradeOfKind(TradeKind.Court);
            Check(game.ClaimTrade(1, court.Id).Ok, "первый занял суд");
            Equal(court.Owner, 1, "и он его хозяин");

            Check(!game.ClaimTrade(2, court.Id).Ok, "второму уже не достался");
            Equal(court.Owner, 1, "хозяин не сменился");
            Check(!game.ClaimTrade(1, court.Id).Ok, "и себе второй раз незачем");

            // Своё дело можно отпустить обратно, чужое — нет.
            Check(!game.DropTrade(2, court.Id).Ok, "чужое не отпустишь");
            Check(game.DropTrade(1, court.Id).Ok, "своё отпускается");
            Equal(court.Owner, -1, "и оно снова ничьё");
            Check(game.ClaimTrade(2, court.Id).Ok, "теперь успел второй");

            // Начало партии: что не разобрали — раскладывается само.
            Check(game.Begin().Ok, "партия начата");
            Check(game.Started, "и это уже не лобби");
            Equal(court.Owner, 2, "занятое осталось за тем, кто успел");

            foreach (Trade trade in game.Trades)
                Check(trade.Owner >= 0, "ничьих обязательных дел не осталось");

            Equal(game.Plots.Count, 3 * Land.StartPlots, "земля роздана всем");
            Check(!game.Begin().Ok, "второй раз не начать");

            // После начала занимать нельзя — теперь дела передают.
            Check(!game.ClaimTrade(0, court.Id).Ok, "в игре дела не занимают");
            Check(game.Transfer(0, 1, 100).Ok, "а ходить уже можно");

            // Лобби переживает пересылку по сети.
            Game fresh = Game.Create(rules, names, out _, new Random(5));
            Check(fresh.ClaimTrade(1, fresh.TradeOfKind(TradeKind.Banker).Id).Ok,
                  "в новом лобби дело занято");

            Game guest = Game.Empty(3);
            Check(guest.Import(fresh.Export()), "лобби уехало гостю");
            Check(!guest.Started, "и он видит, что партия не начата");
            Equal(guest.TradeOfKind(TradeKind.Banker).Owner, 1, "и кто что занял");
            Equal(guest.TradeOfKind(TradeKind.Court).Owner, -1, "и что ничьё");
        }

        static void UndoRedo()
        {
            Game game = Fresh(out _);
            Check(!game.CanUndo, "сначала отменять нечего");

            game.Transfer(0, 1, 300);
            game.CashOut(0, 200);
            game.BuyBusiness(0, 3);
            game.NextDay();

            int day = game.Day;
            int balance = game.At(0).Balance;

            Check(game.Undo().Ok, "отмена дня");
            Equal(game.Day, day - 1, "день откатился");
            Check(game.Redo().Ok, "повтор дня");
            Equal(game.Day, day, "день вернулся");
            Equal(game.At(0).Balance, balance, "и деньги вернулись");

            // полный откат до начала
            while (game.CanUndo) game.Undo();
            Equal(game.At(0).Balance, 1500, "откат до старта");
            Equal(game.At(0).Cash, 0, "наличка обнулилась");
            Equal(game.At(0).Businesses, 0, "бизнесы исчезли");
            Equal(game.At(1).Balance, 1500, "и у соседа тоже");
            Equal(game.Day, 1, "день первый");

            // и обратно
            while (game.CanRedo) game.Redo();
            Equal(game.At(0).Balance, balance, "повтор вернул всё");
            Equal(game.Day, day, "и день");

            // новая операция обрывает ветку повтора
            game.Undo();
            Check(game.CanRedo, "повтор доступен после отмены");
            game.AddMoney(0, 1);
            Check(!game.CanRedo, "новая операция стёрла повтор");

            // отмена возвращает бруски в кучку
            Game other = Fresh(out _);
            int stock = other.Stock;
            other.BuyDominoes(1, 5);
            Equal(other.Stock, stock - 5, "кучка уменьшилась");
            other.Undo();
            Equal(other.Stock, stock, "кучка восстановилась");
            Equal(other.At(1).Dominoes, other.Settings.DominoStart, "рука восстановилась");

            // отмена возвращает брусок со стола (строим на своей земле)
            other.BuyPlot(0, 2, 2);
            other.PlaceDomino(0, new Spot(2.5, 2.5), 0);
            Equal(other.Table.Count, 1, "брусок на столе");
            other.Undo();
            Equal(other.Table.Count, 0, "брусок убрана отменой");
        }
    }
}
