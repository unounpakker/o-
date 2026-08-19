using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Cards.Core;

namespace Cards.Gui
{
    /// <summary>
    /// Экран создания: игроки, их имена, правила партии.
    /// Правил не знает — только собирает Settings и отдаёт их ядру.
    /// </summary>
    public sealed class SetupForm : Form
    {
        public Game Game { get; private set; }

        /// <summary>Пускать ли к себе гостей по сети. Ставится галочкой.</summary>
        public bool OpenToNetwork => _network.Checked;

        /// <summary>Под каким именем стол видно в сети.</summary>
        public string TableName => _tableName.Text.Trim().Length > 0
            ? _tableName.Text.Trim() : Environment.MachineName;

        readonly TextBox _tableName = new TextBox
        {
            Width = 170,
            BackColor = Skin.Sunken,
            ForeColor = Skin.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 12, 8, 0),
        };

        public int Port => (int)_port.Value;

        readonly CheckBox _network = new CheckBox
        {
            Text = "пустить гостей по сети",
            AutoSize = true,
            ForeColor = Skin.Ink,
        };
        readonly NumericUpDown _port = Spin(1024, 65535, Wire.Port);

        readonly NumericUpDown _players = Spin(2, 10, 3);
        readonly NumericUpDown _balance = Spin(0, 1000000, 1500);
        readonly NumericUpDown _bizPrice = Spin(0, 1000000, 20);
        readonly NumericUpDown _bizIncome = Spin(1, 1000000, 5);
        readonly NumericUpDown _bizPeriod = Spin(1, 365, 1);
        readonly NumericUpDown _domStart = Spin(0, 77, 10);
        readonly NumericUpDown _domPrice = Spin(0, 100000, 5);
        readonly ComboBox _seller = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly Label _stock = new Label { AutoSize = true, ForeColor = Skin.Dim };
        readonly Label _problem = new Label { AutoSize = true, ForeColor = Skin.Red };
        readonly FlowLayoutPanel _names = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoScroll = true,
            WrapContents = false,
            Dock = DockStyle.Fill,
        };
        readonly List<TextBox> _nameBoxes = new List<TextBox>();
        readonly List<string> _serials = new List<string>();
        readonly List<TextBox> _serialBoxes = new List<TextBox>();
        readonly List<Label> _serialMarks = new List<Label>();
        readonly List<int> _colours = new List<int>();
        readonly List<byte[]> _photos = new List<byte[]>();
        readonly Random _random = new Random();
        List<Account> _accounts = new List<Account>();
        int _sellerSeat;

        public SetupForm()
        {
            Text = "Карточки — новая игра";
            BackColor = Skin.Back;
            ForeColor = Skin.Ink;
            Font = Skin.Body;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(840, 660);
            MinimumSize = new Size(760, 560);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(18),
                BackColor = Skin.Back,
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            root.Controls.Add(new Label
            {
                Text = "НОВАЯ ИГРА",
                Font = Skin.Title,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12),
            });

            root.Controls.Add(BuildOptions());
            root.Controls.Add(BuildNames());
            root.Controls.Add(_problem);

            var bottom = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 6, 0, 0),
            };
            Button remember = Skin.Button("ЗАПОМНИТЬ ИГРОКОВ", Skin.Slate);
            remember.AutoSize = true;
            remember.Click += (s, e) => RememberAll();
            bottom.Controls.Add(remember);

            // Сеть: хозяин держит партию у себя, гости подключаются к нему.
            bottom.Controls.Add(new Label
            {
                Text = "  порт",
                AutoSize = true,
                ForeColor = Skin.Dim,
                Margin = new Padding(0, 14, 4, 0),
            });
            _network.Margin = new Padding(0, 14, 8, 0);
            bottom.Controls.Add(_port);
            bottom.Controls.Add(_network);

            // Имя стола: по нему гости и находят игру, адрес им не нужен.
            bottom.Controls.Add(new Label
            {
                Text = "  имя стола",
                AutoSize = true,
                ForeColor = Skin.Dim,
                Margin = new Padding(0, 14, 4, 0),
            });
            _tableName.Text = Environment.MachineName;
            bottom.Controls.Add(_tableName);

            Button join = Skin.Button("ПОДКЛЮЧИТЬСЯ К ХОЗЯИНУ", Skin.Blue);
            join.AutoSize = true;
            join.Click += (s, e) => Join();
            bottom.Controls.Add(join);

            var start = Skin.Button("НАЧАТЬ ИГРУ", Skin.Green);
            start.AutoSize = true;
            start.Height = 48;
            start.Click += (s, e) => Start();
            bottom.Controls.Add(start);
            root.Controls.Add(bottom);

            Controls.Add(root);
            AcceptButton = start;

            // С гостями можно начать и одному: карточки для пришедших заведутся
            // сами. Без сети одна карточка — это игра с самим собой, поэтому
            // там по-прежнему хотя бы двое.
            _network.CheckedChanged += (s, e) =>
            {
                _players.Minimum = _network.Checked ? 1 : 2;
                _problem.ForeColor = Skin.Dim;
                _problem.Text = _network.Checked
                    ? "Гости подключаются к тебе. Можно начать и одному — " +
                      "карточка для каждого гостя заведётся сама."
                    : "";
            };

            _players.ValueChanged += (s, e) => RebuildNames();
            _domStart.ValueChanged += (s, e) => UpdateStock();
            _seller.SelectedIndexChanged += (s, e) =>
            {
                if (_seller.SelectedIndex >= 0) _sellerSeat = _seller.SelectedIndex;
            };

            _accounts = Accounts.Load();
            RebuildNames();
        }

        /// <summary>Сохранить всех игроков экрана в аккаунты — на следующий раз.</summary>
        void RememberAll()
        {
            for (int seat = 0; seat < _nameBoxes.Count; seat++)
            {
                _accounts = Accounts.Remember(new Account
                {
                    Name = Names()[seat],
                    Colour = _colours[seat],
                    Serial = _serials[seat],
                    Photo = seat < _photos.Count ? _photos[seat] : null,
                });
            }
            _problem.ForeColor = Skin.Dim;
            _problem.Text = "Запомнено игроков: " + _accounts.Count +
                            ". Файл: " + Accounts.Path;
            RebuildNames();
        }

        static NumericUpDown Spin(int min, int max, int value) => new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            Width = 90,
            BackColor = Skin.Sunken,
            ForeColor = Skin.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
        };

        Control BuildOptions()
        {
            var grid = new TableLayoutPanel
            {
                ColumnCount = 4,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, 10),
            };

            void Pair(string caption, Control field)
            {
                grid.Controls.Add(new Label
                {
                    Text = caption,
                    AutoSize = true,
                    ForeColor = Skin.Dim,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, 8, 10, 4),
                });
                field.Margin = new Padding(0, 4, 26, 4);
                grid.Controls.Add(field);
            }

            Pair("Игроков", _players);
            Pair("Стартовый баланс", _balance);
            Pair("Цена бизнеса", _bizPrice);
            Pair("Доход за выплату", _bizIncome);
            Pair("Платит раз в (дней)", _bizPeriod);
            Pair("Брусков на руки", _domStart);
            Pair("Цена бруски", _domPrice);
            Pair("Продавец брусков", _seller);
            _seller.Width = 170;

            grid.Controls.Add(_stock);
            grid.SetColumnSpan(_stock, 4);
            return grid;
        }

        Control BuildNames()
        {
            var box = new GroupBox
            {
                Text = "Карточки: название и две марки — чип и серийный номер",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(10),
            };
            box.Controls.Add(_names);
            return box;
        }

        void RebuildNames()
        {
            var kept = new List<string>();
            foreach (TextBox box in _nameBoxes) kept.Add(box.Text);

            _names.Controls.Clear();
            _nameBoxes.Clear();
            _serialBoxes.Clear();
            _serialMarks.Clear();

            int players = (int)_players.Value;
            while (_serials.Count < players) _serials.Add(Serial.New(_random));
            while (_colours.Count < players) _colours.Add(Palette.Wrap(_colours.Count));
            while (_photos.Count < players) _photos.Add(null);

            for (int seat = 0; seat < players; seat++)
            {
                int mine = seat;

                var row = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.LeftToRight,
                    AutoSize = true,
                    WrapContents = false,
                    Margin = new Padding(0, 0, 0, 6),
                };

                // марка первая — чип. В его середине цвет игрока, клик по
                // марке перебирает цвета.
                var chip = new PictureBox
                {
                    Image = ChipView.Draw(_colours[seat], 60, 2),
                    Width = 60,
                    Height = 60,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Margin = new Padding(0, 0, 8, 0),
                    Cursor = Cursors.Hand,
                };
                var colourName = new Label
                {
                    Text = Palette.Name(_colours[seat]),
                    Width = 92,
                    ForeColor = Skin.Dim,
                    Margin = new Padding(0, 20, 8, 0),
                };
                chip.Click += (s, e) =>
                {
                    _colours[mine] = Palette.Wrap(_colours[mine] + 1);
                    Image old = chip.Image;
                    chip.Image = ChipView.Draw(_colours[mine], 60, 2);
                    old?.Dispose();
                    colourName.Text = Palette.Name(_colours[mine]);
                };
                row.Controls.Add(chip);
                row.Controls.Add(colourName);

                var name = new TextBox
                {
                    Text = seat < kept.Count && kept[seat].Trim().Length > 0
                        ? kept[seat]
                        : "Игрок " + (seat + 1),
                    Width = 200,
                    BackColor = Skin.Sunken,
                    ForeColor = Skin.Ink,
                    BorderStyle = BorderStyle.FixedSingle,
                    Margin = new Padding(0, 14, 8, 0),
                };
                name.TextChanged += (s, e) => RefreshSellers();
                row.Controls.Add(name);
                _nameBoxes.Add(name);

                // марка вторая — серийный номер, его можно набрать руками
                var serial = new TextBox
                {
                    Text = Serial.Format(_serials[seat]),
                    Width = 210,
                    BackColor = Skin.Sunken,
                    ForeColor = Skin.Ink,
                    Font = Skin.Mono,
                    BorderStyle = BorderStyle.FixedSingle,
                    MaxLength = Serial.Digits + 6,      // запас на пробелы
                    Margin = new Padding(0, 14, 6, 0),
                };
                var mark = new Label
                {
                    Width = 96,
                    ForeColor = Skin.Dim,
                    Font = Skin.Small,
                    Margin = new Padding(0, 18, 6, 0),
                };
                _serialBoxes.Add(serial);
                _serialMarks.Add(mark);

                serial.TextChanged += (s, e) => TakeSerial(mine);
                row.Controls.Add(serial);
                row.Controls.Add(mark);

                Button again = Skin.Button("другой", Skin.Slate);
                again.Height = 24;
                again.AutoSize = true;
                again.Font = Skin.Small;
                again.Margin = new Padding(0, 14, 4, 0);
                again.Click += (s, e) =>
                {
                    _serials[mine] = Serial.New(_random);
                    _serialBoxes[mine].Text = Serial.Format(_serials[mine]);
                };
                row.Controls.Add(again);

                Button fix = Skin.Button("поправить", Skin.Slate);
                fix.Height = 24;
                fix.AutoSize = true;
                fix.Font = Skin.Small;
                fix.Margin = new Padding(0, 14, 8, 0);
                fix.Click += (s, e) =>
                {
                    string fixed_ = Serial.Fix(_serialBoxes[mine].Text);
                    if (fixed_ == null) return;
                    _serials[mine] = fixed_;
                    _serialBoxes[mine].Text = Serial.Format(fixed_);
                };
                row.Controls.Add(fix);

                // аккаунт: выбрал — подставились имя, цвет, номер и фото
                var pick = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Width = 150,
                    Margin = new Padding(0, 14, 0, 0),
                };
                pick.Items.Add("— аккаунт —");
                foreach (Account account in _accounts) pick.Items.Add(account.Name);
                pick.SelectedIndex = 0;
                pick.SelectedIndexChanged += (s, e) =>
                {
                    if (pick.SelectedIndex <= 0) return;
                    Account account = _accounts[pick.SelectedIndex - 1];
                    _nameBoxes[mine].Text = account.Name;
                    _colours[mine] = account.Colour;
                    _serials[mine] = account.Serial;
                    _photos[mine] = account.Photo;
                    _serialBoxes[mine].Text = Serial.Format(account.Serial);
                    Image old = chip.Image;
                    chip.Image = ChipView.Draw(account.Colour, 60, 2);
                    old?.Dispose();
                    colourName.Text = Palette.Name(account.Colour);
                };
                row.Controls.Add(pick);

                _names.Controls.Add(row);
                TakeSerial(seat);
            }
            RefreshSellers();
        }

        /// <summary>Прочитать набранный номер и показать, сходится ли он.</summary>
        void TakeSerial(int seat)
        {
            string typed = _serialBoxes[seat].Text;
            string full = Serial.Normalize(typed);

            if (full == null)
            {
                _serialMarks[seat].ForeColor = Skin.Red;
                _serialMarks[seat].Text = typed.Trim().Length == 0 ? "пусто" : "не число";
                return;
            }

            _serials[seat] = full;

            // Номер принимается любой, но видно, сходится ли контрольная цифра.
            bool right = Serial.IsValid(full);
            _serialMarks[seat].ForeColor = right ? Skin.Green : Skin.Amber;
            _serialMarks[seat].Text = right ? "✓ сходится" : "своя цифра";
        }

        List<string> Names()
        {
            var names = new List<string>();
            for (int i = 0; i < _nameBoxes.Count; i++)
            {
                string text = _nameBoxes[i].Text.Trim();
                names.Add(text.Length > 0 ? text : "Игрок " + (i + 1));
            }
            return names;
        }

        void RefreshSellers()
        {
            List<string> names = Names();
            if (_sellerSeat >= names.Count) _sellerSeat = 0;

            _seller.BeginUpdate();
            _seller.Items.Clear();
            foreach (string name in names) _seller.Items.Add(name);
            if (_seller.Items.Count > 0) _seller.SelectedIndex = _sellerSeat;
            _seller.EndUpdate();

            UpdateStock();
        }

        void UpdateStock()
        {
            int left = Settings.DominoTotal - (int)_domStart.Value * _nameBoxes.Count;
            if (left < 0)
            {
                _stock.ForeColor = Skin.Red;
                _stock.Text = string.Format(
                    "Всего {0} брусков — на {1} игроков по {2} не хватает {3} шт.",
                    Settings.DominoTotal, _nameBoxes.Count, (int)_domStart.Value, -left);
            }
            else
            {
                _stock.ForeColor = Skin.Dim;
                _stock.Text = string.Format(
                    "Всего {0} брусков: по {1} на руки, {2} остаётся продавцу.",
                    Settings.DominoTotal, (int)_domStart.Value, left);
            }
        }

        void Start()
        {
            var settings = new Settings
            {
                StartBalance = (int)_balance.Value,
                BusinessPrice = (int)_bizPrice.Value,
                BusinessIncome = (int)_bizIncome.Value,
                BusinessPeriod = (int)_bizPeriod.Value,
                DominoStart = (int)_domStart.Value,
                DominoPrice = (int)_domPrice.Value,
                DaySeconds = 0,
                Seller = _sellerSeat,
            };

            // Набранные руками номера могут совпасть — тогда по номеру не
            // понять, чья карточка. Ядро в таком случае молча выдаст свой,
            // поэтому ловим здесь и говорим вслух.
            var seenSerials = new HashSet<string>();
            for (int seat = 0; seat < _nameBoxes.Count; seat++)
            {
                if (seenSerials.Add(_serials[seat])) continue;
                _problem.ForeColor = Skin.Red;
                _problem.Text = "Серийные номера повторяются — у карточки " +
                                (seat + 1) + " такой же, как выше.";
                return;
            }

            Game = Game.Create(settings, Names(), out string problem, _random,
                               _serials.GetRange(0, _nameBoxes.Count));
            if (Game == null) { _problem.Text = problem; return; }

            // Цвета и фото ставим прямо: истории ещё нет, откатывать нечего.
            for (int seat = 0; seat < Game.Cards.Count; seat++)
            {
                if (seat < _colours.Count) Game.Cards[seat].Colour = _colours[seat];
                if (seat < _photos.Count) Game.Cards[seat].Photo = _photos[seat];
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        // ---------------------------------------------------------------- сеть

        /// <summary>Гость, если подключились. Тогда партию не создаём —
        /// её нам пришлёт хозяин.</summary>
        public Guest Joined { get; private set; }

        public string MyName { get; private set; } = "Гость";

        void Join()
        {
            // Сперва спрашиваем сеть: столы отзываются именами, и адрес
            // набирать не нужно. Не нашлось — можно ввести руками.
            _problem.ForeColor = Skin.Dim;
            _problem.Text = "Ищу столы в сети…";
            Application.DoEvents();

            List<Sign.Found> tables = Search.Look();
            _problem.Text = tables.Count > 0
                ? "Нашлось столов: " + tables.Count
                : "Столов в сети не видно — введи адрес руками.";

            string address = null;
            int port = (int)_port.Value;

            if (tables.Count > 0)
            {
                Sign.Found? picked = Choose(tables);
                if (picked == null) return;

                address = picked.Value.Address;
                port = picked.Value.Port;
            }
            else
            {
                address = Ask("Адрес хозяина", "127.0.0.1");
                if (address == null) return;
            }

            string name = Ask("Как тебя звать", _nameBoxes.Count > 0
                ? _nameBoxes[0].Text : "Гость");
            if (name == null) return;

            var guest = new Guest();
            if (!guest.Connect(address, name, out string problem, port))
            {
                _problem.ForeColor = Skin.Red;
                _problem.Text = "Не вышло подключиться: " + problem;
                guest.Dispose();
                return;
            }

            // Подключиться мало — надо дождаться самой партии. Молчит стол —
            // значит попали не туда, и лучше сказать это сразу, чем показать
            // пустую выдуманную игру.
            if (!guest.WaitForTable())
            {
                _problem.ForeColor = Skin.Red;
                _problem.Text = "Стол не ответил: хозяин не прислал партию. " +
                                "Проверь имя стола и порт.";
                guest.Dispose();
                return;
            }

            Joined = guest;
            MyName = name;
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>
        /// Выбрать стол из найденных.
        ///
        /// Показываем имена, а не адреса: адрес — дело машины, человеку нужно
        /// имя. Кнопка «по адресу» остаётся на случай, если стол за роутером и
        /// вывеска до нас не долетает.
        /// </summary>
        Sign.Found? Choose(List<Sign.Found> tables)
        {
            using var box = new Form
            {
                Text = "Столы в сети",
                BackColor = Skin.Back,
                ForeColor = Skin.Ink,
                Font = Skin.Body,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(520, 320),
                MinimizeBox = false,
                MaximizeBox = false,
            };

            var list = new ListBox
            {
                Dock = DockStyle.Top,
                Height = 230,
                BackColor = Skin.Sunken,
                ForeColor = Skin.Ink,
                BorderStyle = BorderStyle.FixedSingle,
                IntegralHeight = false,
            };
            foreach (Sign.Found table in tables) list.Items.Add(table.ToString());
            list.SelectedIndex = 0;

            var row = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.LeftToRight,
                Height = 60,
                Padding = new Padding(10, 8, 10, 8),
            };

            Button sit = Skin.Button("СЕСТЬ ЗА ЭТОТ СТОЛ", Skin.Green);
            sit.Width = 220;
            sit.DialogResult = DialogResult.OK;

            Button byHand = Skin.Button("ПО АДРЕСУ", Skin.Slate);
            byHand.Width = 130;
            byHand.DialogResult = DialogResult.Retry;

            Button no = Skin.Button("ОТМЕНА", Skin.Slate);
            no.Width = 120;
            no.DialogResult = DialogResult.Cancel;

            row.Controls.Add(sit);
            row.Controls.Add(byHand);
            row.Controls.Add(no);

            box.Controls.Add(list);
            box.Controls.Add(row);
            box.AcceptButton = sit;
            box.CancelButton = no;

            DialogResult answer = box.ShowDialog();

            if (answer == DialogResult.OK && list.SelectedIndex >= 0)
                return tables[list.SelectedIndex];

            if (answer != DialogResult.Retry) return null;

            string typed = Ask("Адрес хозяина", "127.0.0.1");
            return typed == null ? (Sign.Found?)null
                : new Sign.Found("по адресу", typed, (int)_port.Value, 0, 0);
        }

        /// <summary>Простой вопрос одной строкой — своего окна ради него не заводим.</summary>
        static string Ask(string question, string preset)
        {
            using var box = new Form
            {
                Text = question,
                BackColor = Skin.Back,
                ForeColor = Skin.Ink,
                Font = Skin.Body,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(380, 120),
                MinimizeBox = false,
                MaximizeBox = false,
            };

            var field = new TextBox
            {
                Text = preset,
                Width = 340,
                Left = 20,
                Top = 20,
                BackColor = Skin.Sunken,
                ForeColor = Skin.Ink,
                BorderStyle = BorderStyle.FixedSingle,
            };
            Button ok = Skin.Button("ЛАДНО", Skin.Green);
            ok.SetBounds(20, 60, 160, 40);
            ok.DialogResult = DialogResult.OK;

            Button no = Skin.Button("ОТМЕНА", Skin.Slate);
            no.SetBounds(200, 60, 160, 40);
            no.DialogResult = DialogResult.Cancel;

            box.Controls.Add(field);
            box.Controls.Add(ok);
            box.Controls.Add(no);
            box.AcceptButton = ok;
            box.CancelButton = no;

            return box.ShowDialog() == DialogResult.OK && field.Text.Trim().Length > 0
                ? field.Text.Trim() : null;
        }
    }
}
