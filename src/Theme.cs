using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ArkProfileEditor
{
    // "Jungle night + amber". Each colour has one job:
    //   Accent (amber) = switched on / the main action.  Warn (ember) = PvP-sensitive.  Good (sage) = game closed, safe to save.
    // Containers inherit their parent's background unless tagged: "surface", "back", "banner".
    // Text roles via Tag: "muted", "warn", "banner".  Buttons: "accent".
    static class Theme
    {
        public static string Mode = "auto";
        public static bool Dark;
        public static Color Back, Surface, Alt, Input, Text, Muted, Border, Accent, AccentText, AccentInk;
        public static Color Good, Warn, BannerBack, BannerText, Selection, OffText, Knob;

        public static void Set(string mode)
        {
            string m = (mode ?? "").ToLowerInvariant();
            Mode = m == "light" || m == "dark" ? m : "auto";
            Dark = Mode == "dark" || (Mode == "auto" && SystemPrefersDark());
            if (Dark)
            {
                Back = Hex("16201B");       // basalt
                Surface = Hex("1E2A24");    // moss
                Alt = Hex("2C3A32");        // lichen
                Input = Hex("121A16");
                Text = Hex("E7E2D4");       // bone
                Muted = Hex("9AA39B");      // ash
                Border = Hex("33433A");
                Accent = Hex("E8A33D");     // amber
                AccentText = Hex("16201B");
                AccentInk = Hex("EDB04F");
                Good = Hex("8CCB9E");       // sage
                Warn = Hex("E8693F");       // ember
                BannerBack = Hex("3B2F17");
                BannerText = Hex("F2D49A");
                Selection = Hex("3F3620");
                OffText = Hex("66726A");
                Knob = Hex("16201B");
            }
            else
            {
                Back = Hex("E9ECE6");       // limestone
                Surface = Hex("F5F6F2");    // chalk
                Alt = Hex("DCE1D8");
                Input = Hex("FFFFFF");
                Text = Hex("1B231E");       // basalt ink
                Muted = Hex("5D675F");
                Border = Hex("C9D0C6");
                Accent = Hex("E3A03A");     // amber
                AccentText = Hex("1B231E");
                AccentInk = Hex("8C5A0E");
                Good = Hex("2F7A4A");
                Warn = Hex("B9471F");       // ember
                BannerBack = Hex("F6E3BC");
                BannerText = Hex("5A3A06");
                Selection = Hex("F3DFB6");
                OffText = Hex("A3ABA3");
                Knob = Color.White;
            }
        }

        static Color Hex(string h)
        {
            return Color.FromArgb(Convert.ToInt32(h.Substring(0, 2), 16), Convert.ToInt32(h.Substring(2, 2), 16), Convert.ToInt32(h.Substring(4, 2), 16));
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        static bool SystemPrefersDark()
        {
            try
            {
                object v = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                return v is int && (int)v == 0;
            }
            catch { return false; }
        }

        public static void Apply(Control c)
        {
            Apply(c, Back);
        }

        static void Apply(Control c, Color inherited)
        {
            if (c is IThemed) { ((IThemed)c).ApplyTheme(); return; }
            if (c is DataGridView) return; // styled by MainForm.StyleGrid
            string role = c.Tag as string;
            Color back = role == "surface" ? Surface : role == "back" ? Back : role == "banner" ? BannerBack : inherited;

            if (c is TextBox)
            {
                c.BackColor = Input;
                c.ForeColor = Text;
                ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
            }
            else if (c is ComboBox)
            {
                var cb = (ComboBox)c;
                cb.FlatStyle = FlatStyle.Flat;
                cb.BackColor = Input;
                cb.ForeColor = Text;
                if (cb.DrawMode != DrawMode.OwnerDrawFixed)
                {
                    cb.DrawMode = DrawMode.OwnerDrawFixed;
                    cb.DrawItem += DrawComboItem;
                }
            }
            else if (c is ListBox)
            {
                c.BackColor = Input;
                c.ForeColor = Text;
                ((ListBox)c).BorderStyle = BorderStyle.None;
            }
            else if (c is NumericUpDown)
            {
                c.BackColor = Input;
                c.ForeColor = Text;
                ((NumericUpDown)c).BorderStyle = BorderStyle.FixedSingle;
            }
            else if (c is RadioButton && ((RadioButton)c).Appearance == Appearance.Button)
            {
                var rb = (RadioButton)c;
                rb.FlatStyle = FlatStyle.Flat;
                rb.FlatAppearance.BorderSize = 0;
                rb.FlatAppearance.CheckedBackColor = back;
                rb.FlatAppearance.MouseOverBackColor = back;
                rb.FlatAppearance.MouseDownBackColor = back;
                rb.BackColor = back;
                rb.ForeColor = rb.Checked ? Text : Muted;
            }
            else if (c is Button)
            {
                var b = (Button)c;
                b.FlatStyle = FlatStyle.Flat;
                b.UseVisualStyleBackColor = false;
                if (role == "accent")
                {
                    b.BackColor = Accent;
                    b.ForeColor = AccentText;
                    b.FlatAppearance.BorderColor = Accent;
                    b.FlatAppearance.MouseOverBackColor = Mix(Accent, Color.White, 0.15f);
                    b.FlatAppearance.MouseDownBackColor = Mix(Accent, Color.Black, 0.1f);
                }
                else
                {
                    b.BackColor = Alt;
                    b.ForeColor = Text;
                    b.FlatAppearance.BorderColor = Border;
                    b.FlatAppearance.MouseOverBackColor = Mix(Alt, Text, 0.08f);
                    b.FlatAppearance.MouseDownBackColor = Mix(Alt, Text, 0.14f);
                }
            }
            else if (c is Label || c is CheckBox)
            {
                c.BackColor = role == "banner" ? BannerBack : Color.Transparent;
                c.ForeColor = role == "muted" ? Muted : role == "warn" ? Warn : role == "banner" ? BannerText : Text;
            }
            else
            {
                c.BackColor = back;
                c.ForeColor = Text;
            }

            foreach (Control child in c.Controls) Apply(child, back);
        }

        static void DrawComboItem(object sender, DrawItemEventArgs e)
        {
            var cb = (ComboBox)sender;
            bool highlighted = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var back = new SolidBrush(highlighted ? Selection : Input)) e.Graphics.FillRectangle(back, e.Bounds);
            if (e.Index < 0) return;
            var bounds = new Rectangle(e.Bounds.X + 3, e.Bounds.Y, e.Bounds.Width - 3, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), cb.Font, bounds, Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        public static GraphicsPath Pill(RectangleF r)
        {
            float d = r.Height;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 90, 180);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 180);
            p.CloseFigure();
            return p;
        }

        // The app's switch: off = empty track, on = amber track, partly on = half amber with the knob in the middle.
        public static void DrawSwitch(Graphics g, Rectangle r, CheckState state, bool enabled)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
            float knobD = r.Height - 6;
            using (GraphicsPath path = Pill(track))
            {
                using (var off = new SolidBrush(Alt)) g.FillPath(off, path);
                if (state != CheckState.Unchecked)
                {
                    float fill = state == CheckState.Checked ? track.Width : track.Width / 2f;
                    Region old = g.Clip;
                    g.SetClip(new RectangleF(track.X, track.Y - 1, fill, track.Height + 2), CombineMode.Intersect);
                    using (var on = new SolidBrush(enabled ? Accent : Mix(Accent, Alt, 0.5f))) g.FillPath(on, path);
                    g.Clip = old;
                }
                using (var pen = new Pen(state == CheckState.Unchecked ? Border : Accent)) g.DrawPath(pen, path);
            }
            float knobX = state == CheckState.Checked ? r.Right - 3 - knobD
                : state == CheckState.Indeterminate ? r.X + (r.Width - knobD) / 2f : r.X + 3;
            Color knob = state == CheckState.Unchecked ? Muted : Knob;
            using (var b = new SolidBrush(knob)) g.FillEllipse(b, knobX, r.Y + 3, knobD, knobD);
            g.SmoothingMode = SmoothingMode.Default;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        public static void TitleBar(Form f)
        {
            if (!f.IsHandleCreated) return;
            try
            {
                int v = Dark ? 1 : 0;
                if (DwmSetWindowAttribute(f.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref v, 4);
            }
            catch { }
        }

        public static void Scrollbars(Control c)
        {
            try
            {
                string name = Dark ? "DarkMode_Explorer" : "Explorer";
                SetWindowTheme(c.Handle, name, null);
                foreach (Control child in c.Controls)
                    if (child is ScrollBar) SetWindowTheme(child.Handle, name, null);
            }
            catch { }
        }
    }

    interface IThemed
    {
        void ApplyTheme();
    }
}
