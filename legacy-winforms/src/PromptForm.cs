using System.Drawing;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    // Minimal "enter a name" dialog.
    class PromptForm : Form
    {
        readonly TextBox box;

        PromptForm(string title, string label, string initial)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(380, 120);

            var l = new Label { Text = label, AutoSize = true, Location = new Point(14, 14) };
            box = new TextBox { Text = initial ?? "", Location = new Point(16, 40), Width = 348 };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(196, 78), Width = 80, Tag = "accent" };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(284, 78), Width = 80 };
            Controls.Add(l);
            Controls.Add(box);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            Theme.Apply(this);
            HandleCreated += delegate { Theme.TitleBar(this); };
        }

        public static string Ask(IWin32Window owner, string title, string label, string initial)
        {
            using (var f = new PromptForm(title, label, initial))
            {
                if (f.ShowDialog(owner) != DialogResult.OK) return null;
                string v = f.box.Text.Trim();
                return v.Length == 0 ? null : v;
            }
        }
    }
}
