using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ArkProfileEditor
{
    // Light/dark palette. Controls opt into roles through their Tag: "muted", "warn", "banner", "surface", "accent".
    static class Theme
    {
        public static string Mode = "auto";
        public static bool Dark;
        public static Color Back, Surface, Alt, Input, Text, Muted, Border, Accent, AccentText;
        public static Color Good, Partial, Bad, Warn, BannerBack, BannerText, Selection, OffText;

        public static void Set(string mode)
        {
            string m = (mode ?? "").ToLowerInvariant();
            Mode = m == "light" || m == "dark" ? m : "auto";
            Dark = Mode == "dark" || (Mode == "auto" && SystemPrefersDark());
            if (Dark)
            {
                Back = Color.FromArgb(24, 26, 30);
                Surface = Color.FromArgb(34, 37, 43);
                Alt = Color.FromArgb(40, 44, 51);
                Input = Color.FromArgb(46, 50, 58);
                Text = Color.FromArgb(230, 232, 236);
                Muted = Color.FromArgb(150, 156, 166);
                Border = Color.FromArgb(64, 69, 79);
                Accent = Color.FromArgb(32, 132, 142);
                AccentText = Color.White;
                Good = Color.FromArgb(95, 205, 125);
                Partial = Color.FromArgb(240, 170, 60);
                Bad = Color.FromArgb(240, 105, 95);
                Warn = Color.FromArgb(240, 150, 70);
                BannerBack = Color.FromArgb(72, 58, 22);
                BannerText = Color.FromArgb(255, 226, 150);
                Selection = Color.FromArgb(38, 86, 96);
                OffText = Color.FromArgb(96, 101, 112);
            }
            else
            {
                Back = Color.FromArgb(240, 242, 245);
                Surface = Color.White;
                Alt = Color.FromArgb(246, 248, 250);
                Input = Color.White;
                Text = Color.FromArgb(30, 30, 35);
                Muted = Color.FromArgb(105, 108, 115);
                Border = Color.FromArgb(218, 222, 228);
                Accent = Color.FromArgb(28, 116, 126);
                AccentText = Color.White;
                Good = Color.SeaGreen;
                Partial = Color.DarkOrange;
                Bad = Color.Firebrick;
                Warn = Color.FromArgb(185, 85, 0);
                BannerBack = Color.FromArgb(255, 243, 205);
                BannerText = Color.FromArgb(100, 70, 0);
                Selection = Color.FromArgb(204, 232, 236);
                OffText = Color.Silver;
            }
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
            if (c is ToggleCard) { ((ToggleCard)c).ApplyTheme(); return; }
            if (c is DataGridView) return; // styled by MainForm.StyleGrid
            string role = c.Tag as string;

            if (c is TextBox)
            {
                c.BackColor = Input;
                c.ForeColor = Text;
                ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
            }
            else if (c is ComboBox)
            {
                var cb = (ComboBox)c;
                cb.FlatStyle = Dark ? FlatStyle.Flat : FlatStyle.Standard;
                cb.BackColor = Input;
                cb.ForeColor = Text;
                // DropDownList ignores BackColor for its closed box, so draw items ourselves.
                if (cb.DrawMode != DrawMode.OwnerDrawFixed)
                {
                    cb.DrawMode = DrawMode.OwnerDrawFixed;
                    cb.DrawItem += DrawComboItem;
                }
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
                rb.FlatAppearance.CheckedBackColor = Accent;
                rb.FlatAppearance.MouseOverBackColor = rb.Checked ? Accent : Alt;
                rb.BackColor = Back;
                rb.ForeColor = rb.Checked ? AccentText : Text;
            }
            else if (c is Button)
            {
                var b = (Button)c;
                if (role == "accent")
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.BackColor = Accent;
                    b.ForeColor = AccentText;
                    b.FlatAppearance.BorderColor = Accent;
                    b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(Accent, 0.2f);
                }
                else if (Dark)
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.BackColor = Input;
                    b.ForeColor = Text;
                    b.FlatAppearance.BorderColor = Border;
                    b.FlatAppearance.MouseOverBackColor = Alt;
                }
                else
                {
                    b.FlatStyle = FlatStyle.Standard;
                    b.UseVisualStyleBackColor = true;
                    b.ForeColor = Text;
                }
            }
            else if (c is LinkLabel)
            {
                var l = (LinkLabel)c;
                l.BackColor = Color.Transparent;
                l.LinkColor = Dark ? Color.FromArgb(110, 200, 210) : Accent;
                l.ActiveLinkColor = l.LinkColor;
            }
            else if (c is Label || c is CheckBox)
            {
                c.BackColor = role == "surface" ? Surface : role == "banner" ? BannerBack : Color.Transparent;
                c.ForeColor = role == "muted" ? Muted : role == "warn" ? Warn : role == "banner" ? BannerText : Text;
            }
            else
            {
                c.BackColor = role == "surface" ? Surface : role == "banner" ? BannerBack : Back;
                c.ForeColor = Text;
            }

            foreach (Control child in c.Controls) Apply(child);
        }

        static void DrawComboItem(object sender, DrawItemEventArgs e)
        {
            var cb = (ComboBox)sender;
            bool highlighted = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var back = new SolidBrush(highlighted ? Selection : Input)) e.Graphics.FillRectangle(back, e.Bounds);
            if (e.Index < 0) return;
            var bounds = new Rectangle(e.Bounds.X + 2, e.Bounds.Y, e.Bounds.Width - 2, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), cb.Font, bounds, Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
}
