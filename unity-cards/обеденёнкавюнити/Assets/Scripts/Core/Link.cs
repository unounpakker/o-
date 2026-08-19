using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Cards.Core
{
    /// <summary>
    /// Разговор по сети: строка на сообщение.
    ///
    /// Первое слово — о чём сообщение, остальное — само сообщение. Внутри
    /// состояния партии есть переводы строк, поэтому на время пересылки они
    /// заменяются служебным знаком: одно сообщение — одна строка, и разбор не
    /// требует ни длин, ни библиотек.
    /// </summary>
    public static class Wire
    {
        public const int Port = 7788;

        const char NewLine = '\u0002';   // служебный знак вместо перевода строки

        public static string Pack(string tag, string body) =>
            tag + " " + (body ?? "").Replace("\r", "").Replace('\n', NewLine);

        public static void Unpack(string line, out string tag, out string body)
        {
            int space = line.IndexOf(' ');
            if (space < 0) { tag = line; body = ""; return; }

            tag = line.Substring(0, space);
            body = line.Substring(space + 1).Replace(NewLine, '\n');
        }
    }

    /// <summary>Что пришло по сети. Окно разбирает это в своём кадре.</summary>
    public readonly struct Word
    {
        public readonly string Tag;
        public readonly string Body;

        public Word(string tag, string body) { Tag = tag; Body = body ?? ""; }
    }

    /// <summary>
    /// Одна нить разговора: сокет, чтение в свою нить и очередь сообщений.
    ///
    /// Сообщения складываются в очередь, а не дёргают чужой код прямо из
    /// сетевой нити: окно разберёт их у себя и не рассыплется от того, что
    /// его трогают со стороны.
    /// </summary>
    public sealed class Talk : IDisposable
    {
        readonly TcpClient _socket;
        readonly NetworkStream _stream;
        readonly Thread _reader;
        readonly ConcurrentQueue<Word> _heard = new ConcurrentQueue<Word>();
        readonly object _lock = new object();

        volatile bool _closed;

        public Talk(TcpClient socket)
        {
            _socket = socket;
            _socket.NoDelay = true;
            _stream = socket.GetStream();

            _reader = new Thread(Listen) { IsBackground = true, Name = "сеть" };
            _reader.Start();
        }

        public bool Alive => !_closed && _socket.Connected;

        /// <summary>Кто на том конце — чтобы отличать гостей в ленте.</summary>
        public string Name = "гость";

        /// <summary>Чья карточка закреплена за этим гостем. -1 — ничья.</summary>
        public int Seat = -1;

        public void Send(string tag, string body)
        {
            if (_closed) return;
            byte[] bytes = Encoding.UTF8.GetBytes(Wire.Pack(tag, body) + "\n");
            try
            {
                lock (_lock) _stream.Write(bytes, 0, bytes.Length);
            }
            catch (Exception) { Close(); }
        }

        public bool TryHear(out Word word) => _heard.TryDequeue(out word);

        void Listen()
        {
            var line = new StringBuilder();
            var buffer = new byte[4096];

            try
            {
                while (!_closed)
                {
                    int read = _stream.Read(buffer, 0, buffer.Length);
                    if (read <= 0) break;

                    string chunk = Encoding.UTF8.GetString(buffer, 0, read);
                    foreach (char letter in chunk)
                    {
                        if (letter != '\n') { line.Append(letter); continue; }

                        Wire.Unpack(line.ToString(), out string tag, out string body);
                        _heard.Enqueue(new Word(tag, body));
                        line.Clear();
                    }
                }
            }
            catch (Exception) { /* оборвалось — просто закрываемся */ }
            Close();
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            try { _socket.Close(); } catch (Exception) { }
        }

        public void Dispose() => Close();
    }

    /// <summary>
    /// Хозяин партии: держит правила у себя и рассылает новое состояние.
    ///
    /// Считает только он — гости лишь просят сделать ход. Поэтому стороны не
    /// могут разойтись: правила исполняются в одном месте.
    /// </summary>
    public sealed class Host : IDisposable
    {
        readonly Game _game;
        readonly TcpListener _door;
        readonly List<Talk> _guests = new List<Talk>();
        readonly Thread _porter;

        volatile bool _closed;

        readonly int _port;
        Beacon _sign;

        public Host(Game game, int port = Wire.Port)
        {
            _game = game;
            _port = port;
            _door = new TcpListener(IPAddress.Any, port);
            _door.Start();

            _porter = new Thread(Wait) { IsBackground = true, Name = "дверь" };
            _porter.Start();

            _game.Logged += line => Tell("log", line);
        }

        /// <summary>
        /// Как называется партия. Пусто — вывески нет, тогда подключаются
        /// по адресу, как раньше.
        /// </summary>
        public string Name { get; private set; } = "";

        /// <summary>
        /// Повесить вывеску: под этим именем стол видно в сети.
        ///
        /// Своим маячком, а не сетевым разговором: искать столы должны и те,
        /// кто ещё никуда не подключён.
        /// </summary>
        public bool Announce(string name)
        {
            Name = name ?? "";
            if (Name.Length == 0) { _sign?.Dispose(); _sign = null; return true; }

            try
            {
                if (_sign == null)
                    _sign = new Beacon(Name, _port, _game.Cards.Count, Guests);
                else
                    _sign.Update(Name, _port, _game.Cards.Count, Guests);
                return true;
            }
            catch (Exception)
            {
                // Кто-то уже слушает вывески на этой машине — не беда:
                // играть можно, просто стол не будет виден по имени.
                _sign = null;
                return false;
            }
        }

        /// <summary>Обновить вывеску: за столом прибавилось людей.</summary>
        void Refresh() => _sign?.Update(Name, _port, _game.Cards.Count, Guests);

        /// <summary>Сколько гостей сейчас за столом.</summary>
        public int Guests
        {
            get { lock (_guests) return _guests.Count; }
        }

        /// <summary>Что случилось у хозяина — для его собственной ленты.</summary>
        public event Action<string> Note;

        /// <summary>Кто вошёл, но кого ещё не встретили в главной нити.</summary>
        readonly List<Talk> _fresh = new List<Talk>();

        /// <summary>
        /// Нить двери: только принимает и записывает пришедших.
        ///
        /// Ни слова в ленту, ни взгляда в правила отсюда: и то и другое живёт
        /// в нити окна. Раньше дверь сама писала «кто-то подключился», окно
        /// трёхмерной игры на это ругалось из чужой нити — и нить двери на
        /// первом же госте умирала. Второй за стол уже не попадал.
        /// </summary>
        void Wait()
        {
            while (!_closed)
            {
                TcpClient socket;
                try { socket = _door.AcceptTcpClient(); }
                catch (Exception) { break; }

                var guest = new Talk(socket);
                lock (_guests) { _guests.Add(guest); _fresh.Add(guest); }
            }
        }

        /// <summary>
        /// Встретить пришедших: показать им стол и сказать о них своим.
        ///
        /// Зовётся из Pump, то есть из нити окна — правила и лента только там.
        /// </summary>
        bool Greet()
        {
            List<Talk> arrived;
            lock (_guests)
            {
                if (_fresh.Count == 0) return false;
                arrived = new List<Talk>(_fresh);
                _fresh.Clear();
            }

            foreach (Talk guest in arrived)
            {
                guest.Send("state", _game.Export());
                Say("Кто-то подключился.");
            }
            return true;
        }

        /// <summary>Сказать своему окну. Споткнулось окно — сеть не виновата:
        /// иначе одна осечка в показе рвала бы всем связь.</summary>
        void Say(string line)
        {
            try { Note?.Invoke(line); }
            catch (Exception) { }
        }

        /// <summary>
        /// Разобрать всё, что нагостило с прошлого раза.
        ///
        /// Зовётся из окна хозяина по таймеру: так ходы гостей исполняются в
        /// той же нити, что и его собственные, и очередь ходов сама собой
        /// оказывается честной.
        /// </summary>
        /// <summary>Было ли что разбирать. false — за столом тихо, и окну
        /// перерисовываться незачем.</summary>
        public bool Pump()
        {
            var gone = new List<Talk>();
            bool anything = Greet();

            lock (_guests)
                foreach (Talk guest in _guests)
                {
                    while (guest.TryHear(out Word word)) { Handle(guest, word); anything = true; }
                    if (!guest.Alive) gone.Add(guest);
                }

            if (gone.Count == 0) return anything;

            lock (_guests)
                foreach (Talk guest in gone) _guests.Remove(guest);

            foreach (Talk guest in gone)
            {
                Say(guest.Name + " ушёл.");
                Tell("log", guest.Name + " ушёл.");
            }
            return true;
        }

        /// <summary>Какая карточка у самого хозяина. Гостям её не отдаём.
        /// -1 — за столом хозяина нет, все карточки для гостей.</summary>
        public int HostSeat { get; set; } = -1;

        /// <summary>
        /// Можно ли гостям двигать время и объявлять общие акции.
        ///
        /// За столом с живым хозяином это его дело. Но стол может стоять и без
        /// него — тогда ждать было бы некого, и время двигают сами игроки.
        /// </summary>
        public bool GuestsRuleTime { get; set; }

        void Handle(Talk guest, Word word)
        {
            switch (word.Tag)
            {
                case "hello":
                    guest.Name = word.Body.Length > 0 ? word.Body : "гость";
                    Seat(guest, FreeSeat(guest.Name));
                    Say(guest.Name + " за столом.");
                    break;

                case "claim":
                    if (!int.TryParse(word.Body, out int wanted)) return;
                    if (Taken(wanted, guest))
                    {
                        guest.Send("fail", "Эта карточка уже занята.");
                        return;
                    }
                    if (_game.At(wanted) == null)
                    {
                        guest.Send("fail", "Нет такой карточки.");
                        return;
                    }
                    Seat(guest, wanted);
                    break;

                case "move":
                    if (!Move.Read(word.Body, out Move move))
                    {
                        guest.Send("fail", "Непонятный ход.");
                        return;
                    }
                    if (guest.Seat < 0)
                    {
                        guest.Send("fail", "Сначала займи карточку.");
                        return;
                    }
                    if (HostAlways(move.Deed) ||
                        (!GuestsRuleTime && HostOnly(move.Deed)))
                    {
                        guest.Send("fail", "Это делает хозяин партии.");
                        return;
                    }
                    if (move.Seat != guest.Seat)
                    {
                        guest.Send("fail", "Это чужая карточка.");
                        return;
                    }

                    Result result = move.Apply(_game);
                    if (!result.Ok) guest.Send("fail", result.Message);
                    Spread();
                    break;

                case "say":
                    string said = guest.Name + ": " + word.Body;
                    Say(said);
                    Tell("log", said);
                    break;

                default:
                    Heard?.Invoke(word.Tag, word.Body);
                    break;
            }
        }

        /// <summary>
        /// Что делает только хозяин: время, общие акции и отмена.
        ///
        /// Это ходы за весь стол, а не за карточку. Отмену тем более: гость
        /// откатил бы чужие ходы, и стол поехал бы у всех.
        /// </summary>
        static bool HostOnly(Deed deed) =>
            deed == Deed.NextDay || deed == Deed.SkipToPayday ||
            deed == Deed.SetPromo || deed == Deed.RollPromo ||
            deed == Deed.Undo || deed == Deed.Redo ||
            deed == Deed.Begin ||                     // партию начинает хозяин
            HostAlways(deed);

        /// <summary>
        /// Что не отдают гостям даже на вольнице.
        ///
        /// Время и акции стол без хозяина двигает сам, но выгонять из-за
        /// стола — не то же самое: этим гости выставили бы друг друга.
        /// </summary>
        static bool HostAlways(Deed deed) =>
            deed == Deed.Kick || deed == Deed.Pardon;

        /// <summary>
        /// Сидит ли за этой карточкой кто-то из гостей.
        ///
        /// Нужно хозяину: он выбирает карточку щелчком у себя в окне, и без
        /// этой проверки садился бы на занятую — двое ходили бы одной
        /// карточкой, а гость об этом даже не узнал бы.
        /// </summary>
        public bool GuestSits(int seat)
        {
            if (seat < 0) return false;
            lock (_guests)
                foreach (Talk other in _guests)
                    if (other.Seat == seat) return true;
            return false;
        }

        /// <summary>Занята ли карточка кем-то, кроме этого гостя.</summary>
        bool Taken(int seat, Talk asking)
        {
            if (seat == HostSeat) return true;
            lock (_guests)
                foreach (Talk other in _guests)
                    if (other != asking && other.Seat == seat) return true;
            return false;
        }

        /// <summary>
        /// Найти гостю свободную карточку, а если свободных нет — завести ему
        /// новую. Так хозяин может начать один и просто ждать людей.
        /// </summary>
        int FreeSeat(string name)
        {
            for (int seat = 0; seat < _game.Cards.Count; seat++)
                if (!Taken(seat, null)) return seat;

            Card added = _game.AddCard(name);
            return added == null ? -1 : added.Seat;
        }

        void Seat(Talk guest, int seat)
        {
            guest.Seat = seat;
            guest.Send("seat", seat.ToString());

            string who = seat < 0 ? guest.Name + " остался без карточки: мест нет."
                : guest.Name + " играет карточкой «" + _game.At(seat).Name + "».";
            Say(who);
            Tell("log", who);
            Spread();
        }

        /// <summary>Разослать всем новое состояние. Зовётся и после своих ходов.</summary>
        public void Spread()
        {
            Refresh();                   // на вывеске те же люди, что за столом
            Tell("state", _game.Export());
        }

        /// <summary>
        /// Своё сообщение всем гостям.
        ///
        /// Правилам оно ни к чему, а трёхмерной игре нужно: высота и наклон
        /// упавших брусков в правилах не живут. Кто такого сообщения не знает,
        /// тот его просто не заметит.
        /// </summary>
        public void Broadcast(string tag, string body) => Tell(tag, body);

        /// <summary>Что прислал гость помимо ходов. Тег и тело — как есть.</summary>
        public event Action<string, string> Heard;

        void Tell(string tag, string body)
        {
            lock (_guests)
                foreach (Talk guest in _guests) guest.Send(tag, body);
        }

        public void Dispose()
        {
            _closed = true;
            _sign?.Dispose();
            _sign = null;
            try { _door.Stop(); } catch (Exception) { }
            lock (_guests)
            {
                foreach (Talk guest in _guests) guest.Close();
                _guests.Clear();
            }
        }
    }

    /// <summary>
    /// Гость: своих правил не считает, а показывает присланное хозяином и
    /// просит его о ходах.
    /// </summary>
    public sealed class Guest : IDisposable
    {
        Talk _talk;

        public Game Table { get; private set; }

        /// <summary>Записи для ленты и отказы хозяина.</summary>
        public event Action<string> Note;

        /// <summary>Пришло новое состояние — окну пора перерисоваться.</summary>
        public event Action Changed;

        public bool Alive => _talk != null && _talk.Alive;

        /// <summary>Подключиться. false — не вышло, причина в problem.</summary>
        public bool Connect(string address, string name, out string problem,
                            int port = Wire.Port)
        {
            problem = null;
            try
            {
                var socket = new TcpClient();
                socket.Connect(address, port);
                _talk = new Talk(socket);
                _talk.Send("hello", name);
                return true;
            }
            catch (Exception error)
            {
                problem = error.Message;
                return false;
            }
        }

        /// <summary>
        /// Дождаться стола от хозяина.
        ///
        /// Подключение по сети — ещё не игра: пока хозяин не прислал партию,
        /// играть не во что. Раньше на это место подставлялся пустой стол на
        /// одну карточку, и человек видел «Место 1» с полутора тысячами —
        /// свою собственную выдумку вместо чужой игры.
        ///
        /// false — стол молчит: подключились, да не туда.
        /// </summary>
        public bool WaitForTable(int millis = 4000)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (Table == null && Alive && clock.ElapsedMilliseconds < millis)
            {
                Pump();
                Thread.Sleep(10);
            }
            return Table != null;
        }

        public void Send(Move move) => _talk?.Send("move", move.Write());

        public void Say(string words) => _talk?.Send("say", words);

        /// <summary>Своё сообщение хозяину — для того, что правил не касается.</summary>
        public void Send(string tag, string body) => _talk?.Send(tag, body);

        /// <summary>Что прислал хозяин помимо ходов и записей.</summary>
        public event Action<string, string> Heard;

        /// <summary>Какая карточка закреплена за нами. -1 — ещё никакая.</summary>
        public int Seat { get; private set; } = -1;

        /// <summary>Попросить другую карточку. Хозяин откажет, если занята.</summary>
        public void Claim(int seat) => _talk?.Send("claim", seat.ToString());

        /// <summary>Разобрать присланное. Зовётся окном по таймеру.</summary>
        public void Pump()
        {
            if (_talk == null) return;

            bool fresh = false;
            while (_talk.TryHear(out Word word))
            {
                switch (word.Tag)
                {
                    case "state":
                        if (Table == null) Table = Game.Empty(1);   // до первого письма хозяина стол пуст
                        if (Table.Import(word.Body)) fresh = true;
                        break;

                    case "seat":
                        if (int.TryParse(word.Body, out int seat)) { Seat = seat; fresh = true; }
                        break;

                    case "log": Note?.Invoke(word.Body); break;
                    case "fail": Note?.Invoke("не вышло: " + word.Body); break;

                    // Всё прочее — не наше дело: так трёхмерная игра получает
                    // свои мелочи, а настольная их не замечает.
                    default: Heard?.Invoke(word.Tag, word.Body); break;
                }
            }
            if (fresh) Changed?.Invoke();
        }

        public void Dispose() => _talk?.Close();
    }
}
