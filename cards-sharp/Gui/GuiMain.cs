using System;
using System.Windows.Forms;

namespace Cards.Gui
{
    /// <summary>Точка входа: сперва создание партии, потом одно игровое окно.</summary>
    public static class GuiMain
    {
        [STAThread]
        public static int Main()
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            using var setup = new SetupForm();
            if (setup.ShowDialog() != DialogResult.OK) return 0;

            // Гость сел за чужой стол: своей партии он не создаёт, ему её
            // пришлёт хозяин.
            if (setup.Joined != null)
            {
                Application.Run(new GameForm(new GuestTable(setup.Joined, setup.MyName)));
                return 0;
            }

            if (setup.Game == null) return 0;

            ITable table = setup.OpenToNetwork
                ? new HostTable(setup.Game, setup.Port, setup.TableName)
                : (ITable)new LocalTable(setup.Game);

            Application.Run(new GameForm(table));
            return 0;
        }
    }
}
