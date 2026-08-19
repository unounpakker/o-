using System.Collections.Generic;

namespace Cards.Core
{
    /// <summary>
    /// Иск: кто на кого подал, за что и чем кончилось.
    ///
    /// Игра ничего не решает сама — решает живой судья, глядя в ленту, в чат и
    /// в объяснение истца. Её дело — записать иск, дождаться решения и
    /// провести выплату, чтобы никто не считал деньги на бумажке.
    /// </summary>
    public sealed class Suit
    {
        public readonly int Id;
        public readonly int Plaintiff;    // кто подал
        public readonly int Against;      // на кого показывает истец, -1 — на усмотрение суда
        public readonly int Amount;       // сколько просит
        public readonly string Story;     // что случилось, своими словами

        /// <summary>Иск судьи ждёт согласия второго судьи.</summary>
        public bool NeedsConsent;

        public int Payer = -1;            // кого назначили платить
        public int Getter = -1;           // кому платят: не всегда это истец
        public int Awarded;               // сколько присудили
        public bool Closed;

        /// <summary>Чем судья объяснил решение. Пусто — объяснять не стал.</summary>
        public string Verdict = "";

        /// <summary>Что советовал помощник судьи. Решения не имеет.</summary>
        public readonly List<string> Advice = new List<string>();

        public Suit(int id, int plaintiff, int against, int amount, string story)
        {
            Id = id; Plaintiff = plaintiff; Against = against;
            Amount = amount; Story = story ?? "";
        }

        public Suit Copy()
        {
            var copy = new Suit(Id, Plaintiff, Against, Amount, Story)
            {
                NeedsConsent = NeedsConsent,
                Payer = Payer,
                Getter = Getter,
                Awarded = Awarded,
                Closed = Closed,
                Verdict = Verdict,
            };
            copy.Advice.AddRange(Advice);
            return copy;
        }

        public override string ToString() =>
            Closed ? string.Format("иск №{0}: присуждено {1}", Id, Money.Format(Awarded))
          : NeedsConsent ? string.Format("иск №{0}: ждёт согласия второго судьи", Id)
          : string.Format("иск №{0}: просят {1}", Id, Money.Format(Amount));
    }
}
