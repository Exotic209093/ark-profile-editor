using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    // One quick toggle: name and plain description on the left, state + switch on the right.
    // Click anywhere or press Space/Enter to flip it. Fully custom-painted so it follows the theme exactly.
    class ToggleRow : Control, IThemed
    {
        public readonly QuickToggle Toggle;
        public event EventHandler Toggled;

        const int PadX = 16, PadY = 13, SwitchW = 46, SwitchH = 24, MaxTextWidth = 600;
        CheckState state;
        bool hover;
        int textWidth = MaxTextWidth, titleHeight;

        public ToggleRow(QuickToggle toggle, Font bodyFont)
        {
            Toggle = toggle;
            Font = bodyFont;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Margin = new Padding(0);
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleName = toggle.Title;
            AccessibleDescription = toggle.Description;
        }

        public CheckState State { get { return state; } }

        public void SetState(CheckState s)
        {
            state = s;
            AccessibleDefaultActionDescription = s == CheckState.Checked ? "Turn off" : "Turn on";
            AccessibleDescription = StateText + ". " + Toggle.Description;
            Invalidate();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Back;
            Invalidate();
        }

        string StateText
        {
            get { return state == CheckState.Checked ? "On" : state == CheckState.Indeterminate ? "Partly on" : "Off"; }
        }

        public void LayoutFor(int width)
        {
            Width = width;
            textWidth = Math.Min(MaxTextWidth, width - PadX * 2 - SwitchW - 110);
            titleHeight = TextRenderer.MeasureText("Ag", Fonts.Display(13f)).Height;
            int descHeight = TextRenderer.MeasureText(Toggle.Description, Font, new Size(textWidth, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            Height = PadY + titleHeight + descHeight + PadY + 1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (var bg = new SolidBrush(hover || Focused ? Theme.Surface : Theme.Back)) g.FillRectangle(bg, ClientRectangle);
            using (var line = new Pen(Theme.Border)) g.DrawLine(line, 0, Height - 1, Width, Height - 1);

            TextRenderer.DrawText(g, Toggle.Title, Fonts.Display(13f), new Point(PadX - 1, PadY - 2), Theme.Text, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, Toggle.Description, Font,
                new Rectangle(PadX, PadY + titleHeight, textWidth, Height - PadY - titleHeight), Theme.Muted,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

            var sw = new Rectangle(Width - PadX - SwitchW, (Height - SwitchH) / 2, SwitchW, SwitchH);
            Theme.DrawSwitch(g, sw, state, Enabled);
            // On and off read from the switch alone; only the in-between state needs words.
            if (state == CheckState.Indeterminate)
                TextRenderer.DrawText(g, StateText, Fonts.Display(12f), new Rectangle(sw.X - 110, sw.Y - 2, 100, SwitchH + 4),
                    Theme.AccentInk, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            if (Focused && ShowFocusCues)
                using (var focus = new Pen(Theme.Accent, 2)) g.DrawRectangle(focus, 1, 1, Width - 3, Height - 3);
        }

        void Fire()
        {
            if (Toggled != null) Toggled(this, EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Focus();
            Fire();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Fire();
                e.Handled = true;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    // Section title with a one-line explanation. A PvP section carries the ember mark, same colour as the PvP column.
    class SectionHeader : Control, IThemed
    {
        readonly string title, note;
        readonly bool pvp;
        int titleHeight;

        public SectionHeader(string title, string note, bool pvp, Font bodyFont)
        {
            this.title = title;
            this.note = note;
            this.pvp = pvp;
            Font = bodyFont;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Margin = new Padding(0);
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Back;
            Invalidate();
        }

        public void LayoutFor(int width, bool first)
        {
            Width = width;
            titleHeight = TextRenderer.MeasureText("Ag", Fonts.Display(17f)).Height;
            int noteHeight = string.IsNullOrEmpty(note) ? 0 : TextRenderer.MeasureText(note, Font, new Size(Math.Min(620, width - 20), 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
            Height = (first ? 6 : 26) + titleHeight + noteHeight + 8;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Back);
            int top = Height - 8 - titleHeight - (string.IsNullOrEmpty(note) ? 0 : TextRenderer.MeasureText(note, Font,
                new Size(Math.Min(620, Width - 20), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2);
            int x = 15;
            if (pvp)
            {
                using (var b = new SolidBrush(Theme.Warn)) g.FillRectangle(b, 15, top + 6, 4, titleHeight - 10);
                x = 26;
            }
            TextRenderer.DrawText(g, title, Fonts.Display(17f), new Point(x, top), Theme.Text, TextFormatFlags.NoPrefix);
            if (!string.IsNullOrEmpty(note))
                TextRenderer.DrawText(g, note, Font, new Rectangle(16, top + titleHeight, Math.Min(620, Width - 20), 60),
                    pvp ? Theme.Warn : Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    // Game status in the header: a dot and a short phrase.
    class StatusPill : Control, IThemed
    {
        Color tone;

        public StatusPill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 28;
            tone = Theme.Good;
        }

        public void Set(string text, Color color)
        {
            if (Text == text && tone == color) return;
            Text = text;
            tone = color;
            Width = TextRenderer.MeasureText(text, Fonts.Display(12.5f)).Width + 34;
            Invalidate();
        }

        public void ApplyTheme() { Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Theme.Pill(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1)))
            {
                using (var fill = new SolidBrush(Theme.Mix(Theme.Back, tone, Theme.Dark ? 0.16f : 0.14f))) g.FillPath(fill, p);
                using (var pen = new Pen(Theme.Mix(Theme.Back, tone, 0.45f))) g.DrawPath(pen, p);
            }
            using (var dot = new SolidBrush(tone)) g.FillEllipse(dot, 12, Height / 2f - 4, 8, 8);
            g.SmoothingMode = SmoothingMode.Default;
            TextRenderer.DrawText(g, Text, Fonts.Display(12.5f), new Rectangle(24, 0, Width - 28, Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    // A CheckBox drawn as a small version of the app's switch, for plain on/off options.
    class SwitchBox : CheckBox, IThemed
    {
        public SwitchBox(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            Cursor = Cursors.Hand;
            Height = 24;
            Margin = new Padding(0, 4, 0, 4);
        }

        public void ApplyTheme() { Invalidate(); }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            Width = TextRenderer.MeasureText(Text, Font).Width + 46;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Width = TextRenderer.MeasureText(Text, Font).Width + 46;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Back);
            Theme.DrawSwitch(g, new Rectangle(0, (Height - 18) / 2, 32, 18), Checked ? CheckState.Checked : CheckState.Unchecked, Enabled);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(40, 0, Width - 40, Height), Enabled ? Theme.Text : Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Theme.Accent)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    // Preset list: name on the left, "built-in" on the right in muted text, amber edge on the selected row.
    class PresetList : ListBox, IThemed
    {
        public PresetList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 30;
            IntegralHeight = false;
            BorderStyle = BorderStyle.None;
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Input;
            ForeColor = Theme.Text;
            Invalidate();
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(selected ? Theme.Selection : Theme.Input)) e.Graphics.FillRectangle(bg, e.Bounds);
            if (selected) using (var bar = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);
            var p = Items[e.Index] as Preset;
            string name = p != null ? p.Name : Convert.ToString(Items[e.Index]);
            var r = new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
            if (p != null && p.BuiltIn)
                TextRenderer.DrawText(e.Graphics, "built-in", Font, r, Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, name, Font, new Rectangle(r.X, r.Y, r.Width - 60, r.Height), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
