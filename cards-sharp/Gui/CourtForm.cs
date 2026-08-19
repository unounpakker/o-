using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Cards.Core;

namespace Cards.Gui
{
    /// <summary>
    /// Суд: иски, подсказки помощника и решения судьи.
    ///
    /// Игра тут ничего не взвешивает — правоту определяет живой судья, глядя
    /// в ленту и в рассказ истца. Окно лишь записывает иск, показывает его
    /// всем и проводит выплату, чтобы деньги не считали на бумажке.
    /// </summary>
    public sealed class CourtForm : Form
    {
        readonly ITable _table;

        Game _game => _table.View;

        int _seat;

        readonly ListBox _suits = new ListBox
        {
            Dock = DockStyle.Fill,
            BackColor = Skin.Sunken,
            ForeColor = Skin.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
        };

        readonly ComboBox _against = Drop(190);
        readonly NumericUpDown _amount = Spin(0, 1000000000, 100, 110);
        readonly TextBox _story = Entry(360);

        readonly ComboBox _payer = Drop(190);
        readonly ComboBox _toWhom = Drop(190);
        readonly NumericUpDown _award = Spin(0, 1000000000, 100, 110);
        readonly TextBox _why = Entry(360);
        readonly TextBox _advice = Entry(360);

        /// <summary>Показывать ли решённые иски. Обычно они только мешают.</summary>
        readonly CheckBox _showClosed = new CheckBox
        {
            Text = "показывать решённые",
            AutoSize = true,
            ForeColor = Skin.Dim,
            Margin = new Padding(6, 8, 6, 0),
        };

        readonly Label _who = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = Skin.Dim,
            Padding = new Padding(4, 2, 4, 2),
        };

        readonly Label _status = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            ForeColor = Skin.Dim,
            Padding = new Padding(10, 4, 10, 4),
        };

        readonly List<int> _suitIds = new List<int>();

        public CourtForm(ITable table, int seat)
        {
            _table = table;
            _seat = seat;

            Text = "Суд";
            BackColor = Skin.Back;
            ForeColor = Skin.Ink;
            Font = Skin.Body;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(860, 560);
            MinimumSize = new Size(720, 460);

            var box = new GroupBox
            {
                Text = "Иски",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
            };

            var bottom = new Panel { Dock = DockStyle.Bottom, AutoSize = true };

            // Панели Dock=Top ложатся снизу вверх — потому порядок обратный.
            bottom.Controls.Add(Row(
                Tag("подсказка суду"), _advice,
                Act("ПОДСКАЗАТЬ", Skin.Teal, Advise, 150)));
            bottom.Controls.Add(Row(
                Tag("объяснение суда"), _why,
                Act("РЕШИТЬ", Skin.Green, Decide, 130),
                Act("ОТКАЗАТЬ", Skin.Red, Dismiss, 130),
                Act("СОГЛАСЕН", Skin.Violet, Consent, 140)));
            bottom.Controls.Add(Row(
                Tag("платит"), _payer, Tag("кому"), _toWhom,
                Tag("сумма"), _award, _showClosed));
            bottom.Controls.Add(Row(
                Tag("что случилось"), _story,
                Act("ПОДАТЬ ИСК", Skin.Amber, Sue, 150)));
            bottom.Controls.Add(Row(
                Tag("на кого"), _against, Tag("требую"), _amount));

            box.Controls.Add(_suits);
            box.Controls.Add(bottom);

            Controls.Add(box);
            Controls.Add(_who);
            Controls.Add(_status);

            _suits.SelectedIndexChanged += (s, e) => ShowPicked();
            _showClosed.CheckedChanged += (s, e) => Redraw();

            Redraw();
        }

        /// <summary>Здесь двигаются деньги — главное окно на это
        /// перерисовывает карточки у себя.</summary>
        public event Action Changed;

        /// <summary>Кем играем. Главное окно зовёт это при смене карточки.</summary>
        public void SetSeat(int seat)
        {
            _seat = seat;
            Redraw();
        }

        // ------------------------------------------------------------ сборка

        static ComboBox Drop(int width) => new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = width,
            Margin = new Padding(0, 2, 6, 2),
        };

        static TextBox Entry(int width) => new TextBox
        {
            Width = width,
            BackColor = Skin.Sunken,
            ForeColor = Skin.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 2, 6, 2),
        };

        static NumericUpDown Spin(int min, int max, int value, int width) => new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            Width = width,
            BackColor = Skin.Sunken,
            ForeColor = Skin.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
            Margin = new Padding(0, 2, 6, 2),
        };

        static Label Tag(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = Skin.Dim,
            Margin = new Padding(0, 8, 6, 0),
        };

        static FlowLayoutPanel Row(params Control[] parts)
        {
            var row = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Margin = new Padding(0),
            };
            row.Controls.AddRange(parts);
            return row;
        }

        /// <summary>Наполнить список заново, только если он изменился: иначе
        /// выбор в нём слетал бы при каждой перерисовке.</summary>
        static void Refill(ComboBox box, List<string> lines)
        {
            bool same = box.Items.Count == lines.Count;
            if (same)
                for (int i = 0; i < lines.Count; i++)
                    if ((box.Items[i] as string) != lines[i]) { same = false; break; }
            if (same) return;

            int was = box.SelectedIndex;
            box.BeginUpdate();
            box.Items.Clear();
            foreach (string line in lines) box.Items.Add(line);
            if (was >= 0 && was < lines.Count) box.SelectedIndex = was;
            box.EndUpdate();
        }

        Button Act(string caption, Color colour, Func<Result> what, int width = 150)
        {
            Button button = Skin.Button(caption, colour);
            button.Width = width;
            button.Click += (s, e) =>
            {
                Result result = what();
                _status.ForeColor = result.Ok ? Skin.Dim : Skin.Amber;
                _status.Text = result.Ok ? result.Message : "не вышло: " + result.Message;
                Redraw();
                if (result.Ok) Changed?.Invoke();
            };
            return button;
        }

        // ------------------------------------------------------------ действия

        Suit Picked()
        {
            int index = _suits.SelectedIndex;
            return index >= 0 && index < _suitIds.Count
                ? _game.SuitById(_suitIds[index]) : null;
        }

        /// <summary>Кого выбрали в списке карточек. Первая строка — «на
        /// усмотрение суда»: истец не всегда знает, кто виноват.</summary>
        static int Seat(ComboBox box) => box.SelectedIndex - 1;

        void ShowPicked()
        {
            Suit suit = Picked();
            if (suit == null) return;

            // Меньше запрошенного присудить нельзя — с него и начинаем.
            _award.Value = Math.Min(_award.Maximum, suit.Amount);
            if (suit.Against >= 0 && suit.Against + 1 < _payer.Items.Count)
                _payer.SelectedIndex = suit.Against + 1;

            // Кому платить, по умолчанию истцу — судья может выбрать другого.
            if (suit.Plaintiff + 1 < _toWhom.Items.Count)
                _toWhom.SelectedIndex = suit.Plaintiff + 1;
        }

        Result Sue() => _table.Do(Core.Move.Sue(_seat, Seat(_against),
                                                (int)_amount.Value, _story.Text));

        Result Consent()
        {
            Suit suit = Picked();
            return suit == null ? Result.Fail("Сначала выбери иск.")
                                : _table.Do(Core.Move.Consent(_seat, suit.Id));
        }

        Result Advise()
        {
            Suit suit = Picked();
            return suit == null ? Result.Fail("Сначала выбери иск.")
                                : _table.Do(Core.Move.Advise(_seat, suit.Id, _advice.Text));
        }

        Result Decide()
        {
            Suit suit = Picked();
            if (suit == null) return Result.Fail("Сначала выбери иск.");
            int payer = Seat(_payer);
            if (payer < 0) return Result.Fail("Кто платит? Выбери карточку.");
            return _table.Do(Core.Move.Decide(_seat, suit.Id, payer, Seat(_toWhom),
                                              (int)_award.Value, _why.Text));
        }

        Result Dismiss()
        {
            Suit suit = Picked();
            return suit == null ? Result.Fail("Сначала выбери иск.")
                                : _table.Do(Core.Move.Dismiss(_seat, suit.Id));
        }

        // -------------------------------------------------------------- показ

        /// <summary>Идёт ли перерисовка. Список зовёт её на смену выбора, а
        /// она сама этот выбор трогает — без задвижки они звали бы друг друга
        /// без конца.</summary>
        bool _drawing;

        public void Redraw()
        {
            if (_drawing) return;
            _drawing = true;
            try { Draw(); }
            finally { _drawing = false; }
        }

        void Draw()
        {
            Card mine = _game.At(_seat);
            Text = mine == null ? "Суд" : "Суд — играем «" + mine.Name + "»";

            Card judge = _game.Judge;
            Card junior = _game.Junior;
            _who.Text = string.Format("Судит: {0}.   Помощник: {1}.",
                judge == null ? "никто — дело суда свободно" : judge.Name,
                junior == null
                    ? (_game.Crowded ? "никто" : "вдвоём его не бывает") : junior.Name);

            int pick = _suits.SelectedIndex;
            _suits.BeginUpdate();
            _suits.Items.Clear();
            _suitIds.Clear();
            foreach (Suit suit in _game.Suits)
            {
                // Решённое уходит из списка: разбирают то, что ещё висит.
                if (suit.Closed && !_showClosed.Checked) continue;

                Card from = _game.At(suit.Plaintiff);
                Card to = _game.At(suit.Against);
                Card payer = _game.At(suit.Payer);

                _suitIds.Add(suit.Id);
                _suits.Items.Add(string.Format("№{0}  {1} → {2}   просит {3}   {4}   «{5}»{6}",
                    suit.Id,
                    from == null ? "?" : from.Name,
                    to == null ? "на усмотрение суда" : to.Name,
                    Money.Format(suit.Amount),
                    suit.Closed
                        ? (suit.Payer < 0 ? "ОТКАЗАНО"
                           : "платит " + (payer == null ? "?" : payer.Name) + " → " +
                             (_game.At(suit.Getter) == null
                                ? "банку" : _game.At(suit.Getter).Name) + " " +
                             Money.Format(suit.Awarded))
                        : suit.NeedsConsent ? "ждёт согласия второго судьи" : "ждёт суда",
                    suit.Story,
                    suit.Advice.Count > 0 ? "   подсказок: " + suit.Advice.Count : ""));

                if (suit.Closed && suit.Verdict.Length > 0)
                {
                    _suits.Items.Add("        суд: «" + suit.Verdict + "»");
                    _suitIds.Add(suit.Id);
                }

                foreach (string advice in suit.Advice)
                    _suits.Items.Add("        помощник: «" + advice + "»");

                // Строки подсказок тоже нумеруются — иначе выбор в списке
                // указывал бы не на тот иск.
                for (int i = 0; i < suit.Advice.Count; i++) _suitIds.Add(suit.Id);
            }
            if (_suits.Items.Count == 0)
                _suits.Items.Add("Исков нет. Обидели — расскажи и потребуй компенсацию.");
            if (pick >= 0 && pick < _suitIds.Count) _suits.SelectedIndex = pick;
            _suits.EndUpdate();

            var names = new List<string> { "— на усмотрение суда —" };
            foreach (Card card in _game.Cards) names.Add(card.Name);
            Refill(_against, names);
            Refill(_payer, names);

            // «Кому» начинается с банка: бывает, что деньги просто уходят
            // из игры и получать их некому.
            var takers = new List<string> { "— банку, из игры —" };
            foreach (Card card in _game.Cards) takers.Add(card.Name);
            Refill(_toWhom, takers);

            if (_against.Items.Count > 0 && _against.SelectedIndex < 0) _against.SelectedIndex = 0;
            if (_payer.Items.Count > 0 && _payer.SelectedIndex < 0) _payer.SelectedIndex = 0;
            if (_toWhom.Items.Count > 0 && _toWhom.SelectedIndex < 0) _toWhom.SelectedIndex = 0;

            if (_status.Text.Length == 0)
                _status.Text = _game.Crowded
                    ? "Судья решает сам, глядя в ленту и чат: платить может кто угодно, " +
                      "даже сам истец, но не меньше запрошенного. Судейские судятся " +
                      "только с согласия второго судьи."
                    : "Вдвоём помощника судьи нет, и сам судья не судится — " +
                      "спрашивать согласия не у кого.";
        }
    }
}
