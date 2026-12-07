using System;
using System.Drawing;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    // One quick-toggle tile: coloured accent bar, title checkbox, ARK description, current state and PvP warning.
    class ToggleCard : Panel
    {
        public readonly QuickToggle Toggle;
        public event EventHandler Toggled;

        readonly CheckBox box;
        readonly Label desc, state, warn;

        public ToggleCard(QuickToggle toggle, Font baseFont)
        {
            Toggle = toggle;
            Margin = new Padding(6);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;

            box = new CheckBox
            {
                Text = toggle.Title, AutoSize = true, AutoCheck = false, ThreeState = true,
                Font = new Font(baseFont.FontFamily, 10.5f, FontStyle.Bold), Cursor = Cursors.Hand,
            };
            desc = new Label { Text = toggle.Description, AutoSize = true };
            state = new Label { AutoSize = true, Font = new Font(baseFont, FontStyle.Bold) };
            warn = new Label
            {
                Text = "PvP: changes what you can see. Can count as an exploit on official servers.",
                AutoSize = true, Visible = toggle.PvpWarning,
            };
            Controls.Add(box);
            Controls.Add(desc);
            Controls.Add(state);
            Controls.Add(warn);

            EventHandler fire = delegate { if (Toggled != null) Toggled(this, EventArgs.Empty); };
            box.Click += fire;
            Click += fire;
            desc.Click += fire;
            state.Click += fire;
            warn.Click += fire;

            Paint += delegate (object s, PaintEventArgs e)
            {
                using (var bar = new SolidBrush(Toggle.Accent)) e.Graphics.FillRectangle(bar, 0, 0, 6, Height);
                using (var pen = new Pen(Theme.Border)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };
            ApplyTheme();
        }

        public CheckState State { get { return box.CheckState; } }

        public void ApplyTheme()
        {
            BackColor = Theme.Surface;
            box.ForeColor = Theme.Text;
            box.BackColor = Color.Transparent;
            desc.ForeColor = Theme.Text;
            desc.BackColor = Color.Transparent;
            state.BackColor = Color.Transparent;
            warn.ForeColor = Theme.Warn;
            warn.BackColor = Color.Transparent;
            SetState(box.CheckState);
            Invalidate();
        }

        public void SetState(CheckState s)
        {
            box.CheckState = s;
            if (s == CheckState.Checked)
            {
                state.Text = "On";
                state.ForeColor = Theme.Good;
            }
            else if (s == CheckState.Unchecked)
            {
                state.Text = "Off - ARK's normal setting";
                state.ForeColor = Theme.Muted;
            }
            else
            {
                state.Text = "Partly on - click to turn it fully on";
                state.ForeColor = Theme.Partial;
            }
        }

        public void LayoutFor(int width)
        {
            Width = width;
            int inner = Math.Max(120, width - 34);
            desc.MaximumSize = new Size(inner, 0);
            warn.MaximumSize = new Size(inner, 0);
            int y = 10;
            box.Location = new Point(16, y);
            y += box.Height + 3;
            desc.Location = new Point(18, y);
            y += desc.Height + 6;
            state.Location = new Point(18, y);
            y += state.Height + 2;
            if (warn.Visible)
            {
                warn.Location = new Point(18, y);
                y += warn.Height + 2;
            }
            Height = y + 10;
        }
    }
}
