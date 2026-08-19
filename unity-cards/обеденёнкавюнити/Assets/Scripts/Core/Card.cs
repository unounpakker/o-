using System;
using System.Collections.Generic;

namespace Cards.Core
{
    /// <summary>Одна карточка игрока. Чистые данные, без поведения.</summary>
    public sealed class Card
    {
        public readonly int Seat;        // место за столом, оно же номер чипа
        public string Name;

        /// <summary>Вторая марка: 20 цифр. Хранится целиком, показывается
        /// без нулей в начале — Serial.Format.</summary>
        public string Serial;

        /// <summary>Цвет игрока — он стоит в самой середине марки и его можно
        /// менять. Индекс в Palette.</summary>
        public int Colour;

        public int Balance;              // деньги на счёте
        public int Cash;                 // наличка на руках
        public int Businesses;           // бизнесов куплено

        /// <summary>
        /// Что на руках: сколько чего из лавки, по одному числу на предмет.
        ///
        /// Брусок здесь такой же предмет, как плита или столб, — просто самый
        /// первый и самый нужный.
        /// </summary>
        public readonly int[] Hand = new int[Stuffs.Count];

        /// <summary>Брусков на руках — самый ходовой предмет, ему короткое имя.</summary>
        public int Dominoes
        {
            get => Hand[(int)Kind.Brick];
            set => Hand[(int)Kind.Brick] = value;
        }

        /// <summary>Сколько на руках этого предмета.</summary>
        public int Has(Kind kind) => Hand[(int)kind];

        /// <summary>Фото карточки маленьким JPEG. null — фото нет.
        /// Ядро его не разглядывает, только хранит и раздаёт.</summary>
        public byte[] Photo;

        /// <summary>
        /// Выгнана ли карточка из-за стола.
        ///
        /// Из списка её не убираем: за столом всё держится на местах — земля,
        /// дела, иски, — и, выдерни одну карточку, у остальных поехали бы
        /// номера. Выгнанная просто ничего не может и ничего не имеет.
        /// </summary>
        public bool Kicked;

        public Card(int seat, string name, int balance, int dominoes)
        {
            Seat = seat;
            Name = name;
            Balance = balance;
            Dominoes = dominoes;
            Colour = Palette.Wrap(seat);   // по умолчанию — цвет своего места
        }

        /// <summary>Первая марка: номер чипа. Совпадает с местом за столом,
        /// чтобы напечатанный лист чипов раскладывался по игрокам как есть.</summary>
        public int Chip => Seat;

        /// <summary>Серийный номер, как его пишут на карточке.</summary>
        public string SerialText => Core.Serial.Format(Serial);
    }

    /// <summary>Точка на столе. Не Vector3, чтобы ядро не зависело от движка;
    /// в Unity переводится в Vector3 одной строкой.</summary>
    public readonly struct Spot : IEquatable<Spot>
    {
        public readonly double X;
        public readonly double Z;

        public Spot(double x, double z) { X = x; Z = z; }

        public double DistanceTo(Spot other)
        {
            double dx = X - other.X, dz = Z - other.Z;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        public bool Equals(Spot other) => X == other.X && Z == other.Z;
        public override bool Equals(object other) => other is Spot spot && Equals(spot);
        public override int GetHashCode() => X.GetHashCode() * 397 ^ Z.GetHashCode();
        public override string ToString() => string.Format("({0:0.##}; {1:0.##})", X, Z);
    }

    /// <summary>
    /// Участок земли на столе. Один участок — клетка 1×1 в игровых
    /// условностях, той же ширины, что и брусок по короткой стороне.
    /// </summary>
    public sealed class Plot
    {
        public readonly int X, Z;      // клетка, целые числа
        public int Owner;              // место хозяина

        /// <summary>Кому хозяин разрешил тут строить. Ничья земля закрыта
        /// всем, чужая — только тем, кто в этом списке.</summary>
        public readonly List<int> Guests = new List<int>();

        /// <summary>Стартовый надел, доставшийся даром. Такую землю не
        /// продают: иначе девять клеток превращались бы в деньги из воздуха.</summary>
        public readonly bool Gifted;

        public Plot(int x, int z, int owner, bool gifted = false)
        {
            X = x; Z = z; Owner = owner; Gifted = gifted;
        }

        /// <summary>Сторона участка в тех же единицах, что и стол.</summary>
        public const double Side = 1.0;

        /// <summary>Середина участка — куда его рисовать.</summary>
        public Spot Centre => new Spot(X + Side / 2, Z + Side / 2);

        /// <summary>Пускает ли участок этого игрока строить.</summary>
        public bool Lets(int seat) => seat == Owner || Guests.Contains(seat);

        public Plot Copy()
        {
            var copy = new Plot(X, Z, Owner, Gifted);
            copy.Guests.AddRange(Guests);
            return copy;
        }

        public override string ToString() => "(" + X + "; " + Z + ")";
    }

    /// <summary>
    /// Как лежит брусок. Три положения, как у настоящего бруска дженги.
    /// </summary>
    public enum Pose
    {
        Flat = 0,      // плашмя, широкой стороной вниз
        Edge = 1,      // на боку, на узкой длинной грани
        Upright = 2,   // торчком, на попа
    }

    public static class Poses
    {
        public static readonly string[] Names = { "лёжа", "на боку", "торчком" };

        public static int Count => Names.Length;

        public static string Name(Pose pose) =>
            (int)pose >= 0 && (int)pose < Names.Length ? Names[(int)pose] : "как-то";

        /// <summary>Следующее положение по кругу — под одну кнопку.</summary>
        public static Pose Next(Pose pose) => (Pose)(((int)pose + 1) % Count);

        public static Pose Wrap(int pose) => (Pose)(((pose % Count) + Count) % Count);
    }

    /// <summary>
    /// Брусок, выложенный на стол, — как в дженге.
    ///
    /// Лежит плашмя, стоит на боку или торчком — от этого зависит и высота,
    /// и сколько места он занимает на столе.
    /// </summary>
    public sealed class Placed
    {
        /// <summary>Свой номер, не меняется до конца жизни бруска.
        ///
        /// По нему картинка на столе узнаёт «свой» брусок: без номера снятие
        /// одного бруска пересобирало бы всю башню заново.</summary>
        public readonly int Id;

        public readonly int Seat;      // кто выложил
        public readonly Spot Spot;
        public readonly int Yaw;       // поворот в градусах: 0, 90, 180, 270
        public readonly Pose Pose;     // плашмя, на боку или торчком
        public readonly int Level;     // какой ярус башни, 0 — на столе
        public readonly Kind Kind;     // что именно лежит: брусок, плита, столб

        public Placed(int id, int seat, Spot spot, int yaw,
                      Pose pose = Pose.Flat, int level = 0, Kind kind = Kind.Brick)
        {
            Id = id; Seat = seat; Spot = spot; Yaw = yaw;
            Pose = pose; Level = level; Kind = kind;
        }

        // Пропорции бруска дженги: 25 × 15 × 75 мм, в игровых единицах.
        // Остальные предметы носят свои размеры в лавке.
        public const double Width = 0.25;
        public const double Thickness = 0.15;
        public const double Length = 0.75;

        /// <summary>Высота предмета в этом положении.</summary>
        public double Height => Stuffs.HeightOf(Kind, Pose);

        /// <summary>Насколько близко другой предмет считается тем же местом.</summary>
        public double Reach => Stuffs.ReachOf(Kind, Pose);

        public override string ToString() =>
            Stuffs.Get(Kind).Name.ToLowerInvariant() + " " + Spot + " " +
            Poses.Name(Pose) + (Level > 0 ? ", ярус " + Level : "");
    }
}
