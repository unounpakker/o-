using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Cards.Core
{
    /// <summary>Игрок, который живёт дольше одной партии.</summary>
    public sealed class Account
    {
        public string Name = "";
        public int Colour;
        public string Serial = "";
        public byte[] Photo;

        public string SerialText => Core.Serial.Format(Serial);

        public override string ToString() => Name;
    }

    /// <summary>
    /// Аккаунты игроков: имя, цвет марки, серийный номер и фото. Хранятся
    /// одним текстовым файлом — по строке на аккаунт, поля через табуляцию,
    /// фото в base64.
    ///
    /// Формат нарочно простой: его видно глазами, можно поправить блокнотом
    /// и не нужна никакая библиотека.
    /// </summary>
    public static class Accounts
    {
        /// <summary>Куда складываем. Меняется в тестах.</summary>
        public static string Path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Karto4ki", "accounts.txt");

        public static List<Account> Load()
        {
            var accounts = new List<Account>();
            if (!File.Exists(Path)) return accounts;

            foreach (string line in File.ReadAllLines(Path, Encoding.UTF8))
            {
                if (line.Trim().Length == 0) continue;
                string[] parts = line.Split('\t');
                if (parts.Length < 3) continue;

                var account = new Account { Name = parts[0] };
                if (!int.TryParse(parts[1], out account.Colour)) account.Colour = 0;
                account.Colour = Palette.Wrap(account.Colour);

                string serial = Core.Serial.Normalize(parts[2]);
                account.Serial = serial ?? Core.Serial.New(new Random());

                if (parts.Length > 3 && parts[3].Length > 0)
                {
                    try { account.Photo = Convert.FromBase64String(parts[3]); }
                    catch (FormatException) { account.Photo = null; }
                }
                accounts.Add(account);
            }
            return accounts;
        }

        public static void Save(IEnumerable<Account> accounts)
        {
            string folder = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

            var text = new StringBuilder();
            foreach (Account account in accounts)
            {
                if (account == null || account.Name.Trim().Length == 0) continue;
                text.Append(Clean(account.Name)).Append('\t')
                    .Append(Palette.Wrap(account.Colour)).Append('\t')
                    .Append(account.Serial ?? "").Append('\t')
                    .Append(account.Photo == null ? "" : Convert.ToBase64String(account.Photo))
                    .Append('\n');
            }
            File.WriteAllText(Path, text.ToString(), Encoding.UTF8);
        }

        /// <summary>Добавить или обновить по имени. Возвращает итоговый список.</summary>
        public static List<Account> Remember(Account account)
        {
            List<Account> all = Load();
            for (int i = 0; i < all.Count; i++)
            {
                if (!Same(all[i].Name, account.Name)) continue;
                all[i] = account;
                Save(all);
                return all;
            }
            all.Add(account);
            Save(all);
            return all;
        }

        public static List<Account> Forget(string name)
        {
            List<Account> all = Load();
            all.RemoveAll(account => Same(account.Name, name));
            Save(all);
            return all;
        }

        public static Account Find(IEnumerable<Account> accounts, string name)
        {
            foreach (Account account in accounts)
                if (Same(account.Name, name)) return account;
            return null;
        }

        /// <summary>Аккаунт из карточки — чтобы сохранить игрока после партии.</summary>
        public static Account From(Card card) => new Account
        {
            Name = card.Name,
            Colour = card.Colour,
            Serial = card.Serial,
            Photo = card.Photo,
        };

        static bool Same(string one, string other) =>
            string.Equals((one ?? "").Trim(), (other ?? "").Trim(),
                          StringComparison.OrdinalIgnoreCase);

        /// <summary>Табуляции и переводы строк сломали бы формат.</summary>
        static string Clean(string text) =>
            text.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim();
    }
}
