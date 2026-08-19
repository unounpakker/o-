using System.Drawing;
using System.Windows.Forms;

namespace Cards.Gui
{
    /// <summary>Цвета, шрифты и кнопки — чтобы окна выглядели одинаково
    /// и не приходилось повторять оформление в каждом файле.</summary>
    public static class Skin
    {
        public static readonly Color Back = Color.FromArgb(15, 23, 42);
        public static readonly Color Panel = Color.FromArgb(17, 24, 39);
        public static readonly Color Sunken = Color.FromArgb(33, 41, 61);
        public static readonly Color Ink = Color.FromArgb(248, 250, 252);
        public static readonly Color Dim = Color.FromArgb(148, 163, 184);

        public static readonly Color Blue = Color.FromArgb(59, 130, 246);
        public static readonly Color Green = Color.FromArgb(34, 197, 94);
        public static readonly Color Amber = Color.FromArgb(245, 158, 11);
        public static readonly Color Red = Color.FromArgb(239, 68, 68);
        public static readonly Color Violet = Color.FromArgb(139, 92, 246);
        public static readonly Color Teal = Color.FromArgb(13, 148, 136);
        public static readonly Color Slate = Color.FromArgb(71, 85, 105);
        public static readonly Color Cyan = Color.FromArgb(8, 145, 178);

        public static readonly Font Body = new Font("Segoe UI", 10f);
        public static readonly Font Small = new Font("Segoe UI", 8.5f);
        public static readonly Font Bold = new Font("Segoe UI", 10f, FontStyle.Bold);
        public static readonly Font Title = new Font("Segoe UI", 17f, FontStyle.Bold);
        public static readonly Font Big = new Font("Segoe UI", 13f, FontStyle.Bold);
        public static readonly Font Mono = new Font("Consolas", 9f);

        /// <summary>Цвета мест — те же, что в настольной версии.</summary>
        static readonly Color[] Seats =
        {
            Color.FromArgb(59, 130, 246), Color.FromArgb(239, 68, 68),
            Color.FromArgb(34, 197, 94), Color.FromArgb(234, 179, 8),
            Color.FromArgb(168, 85, 247), Color.FromArgb(6, 182, 212),
            Color.FromArgb(249, 115, 22), Color.FromArgb(236, 72, 153),
            Color.FromArgb(148, 163, 184), Color.FromArgb(132, 204, 22),
        };

        public static Color Seat(int seat) => Seats[((seat % Seats.Length) + Seats.Length) % Seats.Length];

        public static Button Button(string caption, Color color)
        {
            var button = new Button
            {
                Text = caption,
                BackColor = color,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = Bold,
                Height = 38,
                Margin = new Padding(0, 0, 6, 6),
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }
    }
}
