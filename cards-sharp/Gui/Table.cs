using System;
using Cards.Core;

namespace Cards.Gui
{
    /// <summary>
    /// Стол, за которым играет окно.
    ///
    /// Окно не знает, играем мы сами с собой, держим партию для других или
    /// сидим гостем: оно просто делает ход и рисует то, что видно. Разница
    /// спрятана здесь.
    /// </summary>
    public interface ITable
    {
        /// <summary>На что смотреть при отрисовке.</summary>
        Game View { get; }

        /// <summary>Сделать ход.</summary>
        Result Do(Move move);

        /// <summary>Разобрать то, что пришло по сети. Зовётся по таймеру.</summary>
        void Pump();

        /// <summary>Подпись в заголовке окна.</summary>
        string Who { get; }

        /// <summary>Наши ли правила. У гостя — чужие, и отменять он не может.</summary>
        bool Mine { get; }

        /// <summary>Записи для ленты, пришедшие не из своих правил.</summary>
        event Action<string> Note;

        /// <summary>Пришло новое состояние — пора перерисоваться.</summary>
        event Action Changed;

        /// <summary>Сказать вслух. За столом с самим собой — просто в ленту.</summary>
        void Say(string words);

        /// <summary>Какой карточкой играем. -1 — ещё никакой.</summary>
        int Seat { get; }

        /// <summary>Сесть за карточку. У гостя — попросить её у хозяина.</summary>
        void Sit(int seat);

        /// <summary>Закреплена ли карточка намертво. У гостя — да.</summary>
        bool Bound { get; }
    }

    /// <summary>Игра сама с собой: ходы применяются на месте.</summary>
    public sealed class LocalTable : ITable
    {
        public LocalTable(Game game) { View = game; }

        public Game View { get; }
        public string Who => "Карточки";
        public bool Mine => true;

        public event Action<string> Note;
        public event Action Changed;

        public Result Do(Move move)
        {
            Result result = move.Apply(View);
            Changed?.Invoke();
            return result;
        }

        public void Pump() { }

        public void Say(string words) => Note?.Invoke("Я: " + words);

        public int Seat { get; private set; }
        public bool Bound => false;
        public void Sit(int seat) => Seat = seat;
    }

    /// <summary>
    /// Хозяин партии: правила считает у себя и рассылает новое состояние.
    /// </summary>
    public sealed class HostTable : ITable, IDisposable
    {
        readonly Host _host;

        public HostTable(Game game, int port, string name = null)
        {
            View = game;
            _host = new Host(game, port);
            _host.Note += line => Note?.Invoke(line);

            // Вывеска: под этим именем стол видно гостям, и адрес им не нужен.
            if (!_host.Announce(name))
                Note?.Invoke("Имя стола занято другой игрой — подключаться придётся по адресу.");
        }

        public Game View { get; }
        public string Who => "Карточки — хозяин партии (гостей: " + _host.Guests + ")";
        public bool Mine => true;

        public event Action<string> Note;
        public event Action Changed;

        public Result Do(Move move)
        {
            Result result = move.Apply(View);
            _host.Spread();
            Changed?.Invoke();
            return result;
        }

        /// <summary>
        /// Ходы гостей исполняем здесь же, в нити окна: так они встают в общую
        /// очередь с ходами хозяина и не сталкиваются с ними на полпути.
        /// </summary>
        public void Pump()
        {
            // Перерисовываем только когда правда что-то было: таймер стучит
            // двадцать раз в секунду, и на каждый стук окно перестраивало
            // списки — выбор в них не доживал до нажатия кнопки.
            if (_host.Pump()) Changed?.Invoke();
        }

        public void Say(string words)
        {
            Note?.Invoke("Хозяин: " + words);
            _host.Spread();
        }

        public int Seat { get; private set; }
        public bool Bound => false;

        /// <summary>Своя карточка занята и для гостей: они её не возьмут.
        /// Занятую гостем карточку хозяин, наоборот, не отбирает.</summary>
        public void Sit(int seat)
        {
            if (_host.GuestSits(seat))
            {
                Note?.Invoke("За этой карточкой уже сидит гость.");
                return;
            }
            Seat = seat;
            _host.HostSeat = seat;
        }

        public void Dispose() => _host.Dispose();
    }

    /// <summary>
    /// Гость: своих правил не считает, а просит хозяина и показывает
    /// присланное. Поэтому разойтись в подсчётах стороны не могут.
    /// </summary>
    public sealed class GuestTable : ITable, IDisposable
    {
        readonly Guest _guest;
        readonly string _name;

        public GuestTable(Guest guest, string name)
        {
            _guest = guest;
            _name = name;
            _guest.Note += line => Note?.Invoke(line);
            _guest.Changed += () => Changed?.Invoke();
        }

        public Game View => _guest.Table;
        public string Who => "Карточки — гость «" + _name + "»" +
                             (_guest.Alive ? "" : " (связь оборвалась)");
        public bool Mine => false;

        public event Action<string> Note;
        public event Action Changed;

        public Result Do(Move move)
        {
            if (!_guest.Alive) return Result.Fail("Связь с хозяином потеряна.");
            _guest.Send(move);
            return Result.Done("");     // ответ придёт вместе с новым состоянием
        }

        public void Pump() => _guest.Pump();

        public void Say(string words) => _guest.Say(words);

        /// <summary>Карточку выдаёт хозяин — сами себе её не назначаем.</summary>
        public int Seat => _guest.Seat;
        public bool Bound => true;

        public void Sit(int seat) => _guest.Claim(seat);

        public void Dispose() => _guest.Dispose();
    }
}
