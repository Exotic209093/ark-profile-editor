using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    public class MainForm : Form
    {
        const string DefaultPath = @"C:\Program Files (x86)\Steam\steamapps\common\ARK\Engine\Config\BaseDeviceProfiles.ini";
        const string AllCategory = "All settings";
        const string OffCategory = "Turned off only";
        const string PvpCategory = "PvP-sensitive only";
        const int MaxTimestampedBackups = 30;

        static readonly string AppDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArkProfileEditor");
        static readonly string SettingsFile = Path.Combine(AppDir, "settings.txt");
        static readonly string BackupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ARK Profile Editor Backups");

        string filePath;
        ProfileFile profile;
        bool dirty, loading, gameRunning;
        int monitorHz;
        string screenshotPath, screenshotTab;

        TextBox pathBox, searchBox;
        Label statusLabel, infoLabel, detailsLabel, fpsNote;
        TabControl tabs;
        TabPage quickTab, advancedTab;
        FlowLayoutPanel cardsPanel;
        readonly List<ToggleCard> cards = new List<ToggleCard>();
        DataGridView grid;
        ComboBox categoryBox;
        NumericUpDown fpsBox;
        Button matchMonitorButton, saveButton, restoreButton, reloadButton;
        CheckBox readOnlyBox;
        Timer gameTimer;

        public MainForm()
        {
            Text = "ARK Profile Editor";
            Width = 1180;
            Height = 800;
            MinimumSize = new Size(820, 560);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            monitorHz = Display.RefreshRate();
            BuildUi();

            gameTimer = new Timer();
            gameTimer.Interval = 2000;
            gameTimer.Tick += delegate { UpdateGameState(); };
            gameTimer.Start();

            Load += delegate
            {
                InitialLoad();
                EnsureOriginalBackup();
            };
            FormClosing += OnFormClosing;
        }

        // ---------- Screenshot mode ----------

        public void PrepareScreenshot(string path, string tab)
        {
            screenshotPath = path;
            screenshotTab = tab;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-5000, -5000);
            ShowInTaskbar = false;
            Shown += delegate
            {
                if (screenshotTab == "advanced") tabs.SelectedTab = advancedTab;
                Application.DoEvents();
                using (var bmp = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    bmp.Save(screenshotPath, System.Drawing.Imaging.ImageFormat.Png);
                }
                dirty = false;
                Close();
            };
        }

        protected override bool ShowWithoutActivation
        {
            get { return screenshotPath != null; }
        }

        // ---------- UI ----------

        void BuildUi()
        {
            // File row + game status
            var top = new TableLayoutPanel();
            top.Dock = DockStyle.Top;
            top.AutoSize = true;
            top.ColumnCount = 5;
            top.Padding = new Padding(8, 8, 8, 2);
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.Controls.Add(new Label { Text = "Game file:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            pathBox = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
            top.Controls.Add(pathBox, 1, 0);
            var findButton = new Button { Text = "Find automatically", AutoSize = true };
            findButton.Click += delegate
            {
                if (!dirty || Confirm("Discard your unsaved changes?")) AutoFind(true);
            };
            top.Controls.Add(findButton, 2, 0);
            var browse = new Button { Text = "Browse...", AutoSize = true };
            browse.Click += delegate { BrowseForFile(); };
            top.Controls.Add(browse, 3, 0);
            var openFolder = new Button { Text = "Open folder", AutoSize = true };
            openFolder.Click += delegate { OpenFolder(); };
            top.Controls.Add(openFolder, 4, 0);
            statusLabel = new Label { AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
            statusLabel.Font = new Font(Font, FontStyle.Bold);
            top.Controls.Add(statusLabel, 0, 1);
            top.SetColumnSpan(statusLabel, 5);

            tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 5) };
            quickTab = new TabPage("Quick toggles");
            advancedTab = new TabPage("All settings (advanced)");
            tabs.TabPages.Add(quickTab);
            tabs.TabPages.Add(advancedTab);
            tabs.SelectedIndexChanged += delegate
            {
                CommitGridEdit();
                if (tabs.SelectedTab == quickTab) RefreshQuick();
                else ApplyFilter();
            };
            BuildQuickTab();
            BuildAdvancedTab();

            // Bottom bar
            var bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Bottom;
            bottom.AutoSize = true;
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(8, 4, 8, 8);
            saveButton = new Button { Text = "Save", AutoSize = true, MinimumSize = new Size(90, 30) };
            saveButton.Font = new Font(Font, FontStyle.Bold);
            saveButton.Click += delegate { SaveFile(); };
            bottom.Controls.Add(saveButton);
            reloadButton = new Button { Text = "Reload", AutoSize = true, MinimumSize = new Size(80, 30) };
            reloadButton.Click += delegate
            {
                if (!dirty || Confirm("Discard your unsaved changes and reload the file?")) LoadFile(filePath);
            };
            bottom.Controls.Add(reloadButton);
            restoreButton = new Button { Text = "Restore backup...", AutoSize = true, MinimumSize = new Size(80, 30) };
            restoreButton.Click += delegate { RestoreBackup(); };
            bottom.Controls.Add(restoreButton);
            readOnlyBox = new CheckBox { Text = "Keep file read-only", AutoSize = true, Checked = true, Margin = new Padding(12, 8, 12, 3) };
            readOnlyBox.CheckedChanged += delegate { ApplyReadOnlyNow(); };
            bottom.Controls.Add(readOnlyBox);
            infoLabel = new Label { AutoSize = true, Margin = new Padding(3, 8, 3, 3), ForeColor = Color.DimGray };
            bottom.Controls.Add(infoLabel);

            Controls.Add(tabs);
            Controls.Add(top);
            Controls.Add(bottom);
            tabs.BringToFront();
        }

        void BuildQuickTab()
        {
            quickTab.BackColor = Color.FromArgb(240, 242, 245);

            var fpsRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 0) };
            var fpsTitle = MakeLabel("FPS cap:");
            fpsTitle.Font = new Font(Font.FontFamily, 10.5f, FontStyle.Bold);
            fpsRow.Controls.Add(fpsTitle);
            fpsBox = new NumericUpDown { Minimum = 30, Maximum = 1000, Value = 144, Width = 70, Margin = new Padding(3, 6, 3, 3) };
            fpsRow.Controls.Add(fpsBox);
            var applyFps = new Button { Text = "Apply", AutoSize = true };
            applyFps.Click += delegate { ApplyFps((int)fpsBox.Value); };
            fpsRow.Controls.Add(applyFps);
            matchMonitorButton = new Button { AutoSize = true, Visible = monitorHz > 0 };
            matchMonitorButton.Text = "Match my monitor (" + monitorHz + " Hz)";
            matchMonitorButton.Click += delegate
            {
                fpsBox.Value = Math.Max(fpsBox.Minimum, Math.Min(fpsBox.Maximum, monitorHz));
                ApplyFps(monitorHz);
            };
            fpsRow.Controls.Add(matchMonitorButton);
            fpsNote = MakeLabel("");
            fpsNote.ForeColor = Color.DimGray;
            fpsRow.Controls.Add(fpsNote);

            var note = new Label
            {
                Text = "Click a tile to switch it on or off, then press Save. Off = ARK's normal setting. "
                    + "The text says what each setting is meant to do; ARK ignores a few lines, so check in game.",
                Dock = DockStyle.Top, AutoSize = false, Height = 26, ForeColor = Color.DimGray,
                Padding = new Padding(12, 6, 8, 0),
            };

            cardsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
                Padding = new Padding(6, 2, 6, 6), BackColor = quickTab.BackColor,
            };
            foreach (QuickToggle t in QuickToggles.All)
            {
                var card = new ToggleCard(t, Font);
                card.Toggled += delegate (object s, EventArgs e) { ToggleQuick((ToggleCard)s); };
                cards.Add(card);
                cardsPanel.Controls.Add(card);
            }
            cardsPanel.Resize += delegate { LayoutCards(); };

            quickTab.Controls.Add(cardsPanel);
            quickTab.Controls.Add(note);
            quickTab.Controls.Add(fpsRow);
            cardsPanel.BringToFront();
        }

        void BuildAdvancedTab()
        {
            var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 4, 8, 4) };
            filters.Controls.Add(MakeLabel("Show:"));
            categoryBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            categoryBox.Items.Add(AllCategory);
            categoryBox.Items.AddRange(Describe.Categories);
            categoryBox.Items.Add(OffCategory);
            categoryBox.Items.Add(PvpCategory);
            categoryBox.SelectedIndex = 0;
            categoryBox.SelectedIndexChanged += delegate { ApplyFilter(); };
            filters.Controls.Add(categoryBox);
            filters.Controls.Add(MakeLabel("Search:"));
            searchBox = new TextBox { Width = 180 };
            searchBox.TextChanged += delegate { ApplyFilter(); };
            filters.Controls.Add(searchBox);
            var enableShown = new Button { Text = "Turn on shown", AutoSize = true };
            enableShown.Click += delegate { SetShownEnabled(true); };
            filters.Controls.Add(enableShown);
            var disableShown = new Button { Text = "Turn off shown", AutoSize = true };
            disableShown.Click += delegate { SetShownEnabled(false); };
            filters.Controls.Add(disableShown);

            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.AutoGenerateColumns = false;
            grid.AllowUserToAddRows = true;
            grid.AllowUserToDeleteRows = true;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersWidth = 28;
            grid.BackgroundColor = SystemColors.Window;
            grid.BorderStyle = BorderStyle.None;
            grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(246, 248, 250);
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "On", HeaderText = "On", Width = 40 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", ReadOnly = true, Width = 115 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Key", HeaderText = "Setting", Width = 260 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "Value", Width = 190 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Pvp", HeaderText = "PvP", ReadOnly = true, Width = 42 });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Desc", HeaderText = "What it does in ARK", ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            });
            grid.Columns["Category"].DefaultCellStyle.ForeColor = Color.DimGray;
            grid.Columns["Desc"].DefaultCellStyle.ForeColor = Color.FromArgb(55, 55, 60);
            grid.Columns["Pvp"].DefaultCellStyle.ForeColor = Color.FromArgb(185, 85, 0);
            grid.Columns["Pvp"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            grid.CurrentCellDirtyStateChanged += delegate
            {
                if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.CellValueChanged += OnCellValueChanged;
            grid.CurrentCellChanged += delegate { ShowDetails(); };
            grid.DefaultValuesNeeded += delegate (object s, DataGridViewRowEventArgs e) { e.Row.Cells["On"].Value = true; };
            grid.UserDeletedRow += delegate { if (!loading) SetDirty(true); };

            detailsLabel = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 58, BackColor = Color.White,
                Padding = new Padding(10, 6, 10, 6), ForeColor = Color.FromArgb(40, 40, 45),
            };
            var hint = new Label
            {
                Text = "Untick a setting to turn it off (ARK uses its normal value). Double-click a Value to edit it. "
                    + "Add rows at the bottom; select a row and press Delete to remove it.",
                Dock = DockStyle.Bottom, AutoSize = false, Height = 22, ForeColor = Color.DimGray,
                Padding = new Padding(10, 4, 8, 0),
            };

            advancedTab.Controls.Add(grid);
            advancedTab.Controls.Add(detailsLabel);
            advancedTab.Controls.Add(hint);
            advancedTab.Controls.Add(filters);
            grid.BringToFront();
            ShowDetails();
        }

        static Label MakeLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(6, 9, 3, 3) };
        }

        void LayoutCards()
        {
            if (cardsPanel == null || cards.Count == 0) return;
            int avail = cardsPanel.ClientSize.Width - cardsPanel.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 2;
            int cols = avail >= 780 ? 2 : 1;
            int w = avail / cols - 12;
            if (w < 200) return;
            cardsPanel.SuspendLayout();
            foreach (var c in cards) c.LayoutFor(w);
            for (int i = 0; i < cards.Count; i += cols)
            {
                int h = 0;
                for (int j = i; j < Math.Min(i + cols, cards.Count); j++) h = Math.Max(h, cards[j].Height);
                for (int j = i; j < Math.Min(i + cols, cards.Count); j++) cards[j].Height = h;
            }
            cardsPanel.ResumeLayout();
        }

        // ---------- Quick toggles ----------

        void RefreshQuick()
        {
            foreach (var card in cards) card.SetState(StateOf(card.Toggle));
            DataGridViewRow cap = FindRow("FrameRateCap");
            string capText = cap != null && IsOn(cap) ? Convert.ToString(cap.Cells["Value"].Value) : null;
            fpsNote.Text = capText != null ? "Current cap: " + capText + " FPS" : "No FPS cap set";
            LayoutCards();
        }

        CheckState StateOf(QuickToggle t)
        {
            int matched = 0;
            foreach (var kv in t.Settings)
            {
                DataGridViewRow r = FindRow(kv.Key);
                if (r != null && IsOn(r) && SameValue(Convert.ToString(r.Cells["Value"].Value), kv.Value)) matched++;
            }
            if (matched == t.Settings.Count) return CheckState.Checked;
            return matched == 0 ? CheckState.Unchecked : CheckState.Indeterminate;
        }

        static bool SameValue(string a, string b)
        {
            a = (a ?? "").Trim();
            b = (b ?? "").Trim();
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            double x, y;
            return double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                && double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                && Math.Abs(x - y) < 1e-9;
        }

        void ToggleQuick(ToggleCard card)
        {
            if (profile == null) return;
            CommitGridEdit();
            bool turnOff = card.State == CheckState.Checked;
            foreach (var kv in card.Toggle.Settings)
            {
                if (turnOff)
                {
                    DataGridViewRow r = FindRow(kv.Key);
                    if (r != null) r.Cells["On"].Value = false;
                }
                else SetSetting(kv.Key, kv.Value);
            }
            SetDirty(true);
            RefreshQuick();
            infoLabel.Text = "'" + card.Toggle.Title + "' turned " + (turnOff ? "off" : "on") + " - press Save to apply.";
        }

        void ApplyFps(int fps)
        {
            if (profile == null) return;
            CommitGridEdit();
            string v = fps.ToString(CultureInfo.InvariantCulture);
            SetSetting("FrameRateCap", v);
            SetSetting("FrameRateMinimum", v);
            SetSetting("MaxSmoothedFrameRate", v);
            DataGridViewRow range = FindRow("SmoothedFrameRateRange");
            if (range != null)
            {
                string old = Convert.ToString(range.Cells["Value"].Value);
                range.Cells["Value"].Value = Regex.Replace(old,
                    @"(UpperBound=\(Type=""ERangeBoundTypes::\w+"",Value=)\d+", "${1}" + (fps + 1));
            }
            SetDirty(true);
            RefreshQuick();
            infoLabel.Text = "FPS cap set to " + v + " - press Save to apply.";
        }

        // ---------- Load / save ----------

        void InitialLoad()
        {
            string saved = ReadSavedPath();
            if (saved != null)
            {
                LoadFile(saved);
                return;
            }
            AutoFind(false);
        }

        void AutoFind(bool userClicked)
        {
            string source;
            string found = GameLocator.Find(out source);
            if (found != null)
            {
                LoadFile(found);
                infoLabel.Text = "Found ARK automatically (" + source + ").";
            }
            else
            {
                LoadFile(DefaultPath);
                if (userClicked)
                    MessageBox.Show(this, "Couldn't find ARK: Survival Evolved. Use Browse... and pick\nARK\\Engine\\Config\\BaseDeviceProfiles.ini",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        void LoadFile(string path)
        {
            loading = true;
            try
            {
                filePath = path;
                pathBox.Text = path;
                grid.Rows.Clear();
                profile = null;
                if (File.Exists(path))
                {
                    profile = ProfileFile.Load(path);
                    foreach (var e in profile.ReadCVars()) AddRow(e.Enabled, e.Key, e.Value, e.HasEquals);
                    readOnlyBox.Checked = new FileInfo(path).IsReadOnly;
                    int fps;
                    DataGridViewRow capRow = FindRow("FrameRateCap");
                    if (capRow != null && int.TryParse(Convert.ToString(capRow.Cells["Value"].Value), out fps))
                        fpsBox.Value = Math.Max(fpsBox.Minimum, Math.Min(fpsBox.Maximum, fps));
                    SaveSettings();
                    infoLabel.Text = "Loaded " + (grid.Rows.Count - 1) + " settings.";
                }
                else infoLabel.Text = "Game file not found.";
            }
            catch (Exception ex)
            {
                profile = null;
                MessageBox.Show(this, "Could not read the file:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                loading = false;
                SetDirty(false);
                ApplyFilter();
                RefreshQuick();
                UpdateGameState();
            }
        }

        bool SaveFile()
        {
            UpdateGameState();
            if (gameRunning)
            {
                MessageBox.Show(this, "ARK is running. Close the game, then save.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (profile == null) return false;
            if (!CommitGridEdit()) return false;
            try
            {
                BackupCurrent();
                profile.WriteCVars(GatherEntries());
                var fi = new FileInfo(filePath);
                if (fi.Exists && fi.IsReadOnly) fi.IsReadOnly = false;
                profile.Save(filePath);
                if (readOnlyBox.Checked) new FileInfo(filePath).IsReadOnly = true;
                SetDirty(false);
                infoLabel.Text = "Saved at " + DateTime.Now.ToString("HH:mm:ss") + ". Start ARK to see the changes.";
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Windows blocked the write. Right-click the app and choose 'Run as administrator', then save again.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Save failed:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }

        List<CVarEntry> GatherEntries()
        {
            var list = new List<CVarEntry>();
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                string key = (Convert.ToString(r.Cells["Key"].Value) ?? "").Trim();
                if (key.Length == 0) continue;
                var e = new CVarEntry();
                e.Enabled = IsOn(r);
                e.Key = key;
                e.Value = (Convert.ToString(r.Cells["Value"].Value) ?? "").Trim();
                e.HasEquals = !(r.Tag is bool) || (bool)r.Tag;
                list.Add(e);
            }
            return list;
        }

        // ---------- Backups ----------

        void EnsureOriginalBackup()
        {
            try
            {
                Directory.CreateDirectory(BackupDir);
                string original = Path.Combine(BackupDir, "original-BaseDeviceProfiles.ini");
                if (File.Exists(original)) return;
                string[] earlier =
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Documents\ARK-BaseDeviceProfiles.backup.ini"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ARK-BaseDeviceProfiles.backup.ini"),
                };
                foreach (string p in earlier)
                {
                    if (File.Exists(p)) { File.Copy(p, original); ClearReadOnly(original); return; }
                }
                if (File.Exists(filePath)) { File.Copy(filePath, original); ClearReadOnly(original); }
            }
            catch { }
        }

        void BackupCurrent()
        {
            if (!File.Exists(filePath)) return;
            Directory.CreateDirectory(BackupDir);
            string dest = Path.Combine(BackupDir, "BaseDeviceProfiles-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".ini");
            File.Copy(filePath, dest, true);
            ClearReadOnly(dest);
            var old = new DirectoryInfo(BackupDir).GetFiles("BaseDeviceProfiles-*.ini")
                .OrderByDescending(f => f.Name).Skip(MaxTimestampedBackups);
            foreach (var f in old) { try { f.Delete(); } catch { } }
        }

        static void ClearReadOnly(string path)
        {
            var fi = new FileInfo(path);
            if (fi.Exists && fi.IsReadOnly) fi.IsReadOnly = false;
        }

        void RestoreBackup()
        {
            UpdateGameState();
            if (gameRunning)
            {
                MessageBox.Show(this, "ARK is running. Close the game first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Directory.CreateDirectory(BackupDir);
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Pick a backup to restore";
                dlg.InitialDirectory = BackupDir;
                dlg.Filter = "INI files (*.ini)|*.ini|All files (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!Confirm("Replace the game's file with:\n" + Path.GetFileName(dlg.FileName) + "?\n\nThe current file is backed up first.")) return;
                try
                {
                    BackupCurrent();
                    ClearReadOnly(filePath);
                    File.Copy(dlg.FileName, filePath, true);
                    if (readOnlyBox.Checked) new FileInfo(filePath).IsReadOnly = true;
                    else ClearReadOnly(filePath);
                    LoadFile(filePath);
                    infoLabel.Text = "Restored " + Path.GetFileName(dlg.FileName) + ".";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Restore failed:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        void ApplyReadOnlyNow()
        {
            if (loading || profile == null || !File.Exists(filePath)) return;
            if (IsGameRunning()) return;
            try { new FileInfo(filePath).IsReadOnly = readOnlyBox.Checked; }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not change read-only:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ---------- Grid helpers ----------

        DataGridViewRow AddRow(bool enabled, string key, string value, bool hasEquals)
        {
            int i = grid.Rows.Add(enabled, Describe.Category(key), key, value,
                Describe.IsPvpSensitive(key) ? "!" : "", Describe.Text(key));
            DataGridViewRow row = grid.Rows[i];
            row.Tag = hasEquals;
            StyleRow(row);
            return row;
        }

        DataGridViewRow FindRow(string key)
        {
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                if (string.Equals((Convert.ToString(r.Cells["Key"].Value) ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase)) return r;
            }
            return null;
        }

        static bool IsOn(DataGridViewRow r)
        {
            object v = r.Cells["On"].Value;
            return v is bool && (bool)v;
        }

        static void StyleRow(DataGridViewRow r)
        {
            bool on = IsOn(r);
            r.Cells["Key"].Style.ForeColor = on ? SystemColors.ControlText : Color.Silver;
            r.Cells["Value"].Style.ForeColor = on ? SystemColors.ControlText : Color.Silver;
        }

        void SetSetting(string key, string value)
        {
            DataGridViewRow r = FindRow(key);
            if (r == null) { AddRow(true, key, value, true); return; }
            r.Cells["Value"].Value = value;
            r.Cells["On"].Value = true;
        }

        void OnCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (loading || e.RowIndex < 0) return;
            DataGridViewRow row = grid.Rows[e.RowIndex];
            string col = grid.Columns[e.ColumnIndex].Name;
            if (col == "Key")
            {
                string key = Convert.ToString(row.Cells["Key"].Value);
                row.Cells["Category"].Value = Describe.Category(key);
                row.Cells["Desc"].Value = Describe.Text(key);
                row.Cells["Pvp"].Value = Describe.IsPvpSensitive(key) ? "!" : "";
            }
            if (col == "On" || col == "Key") StyleRow(row);
            if (col == "On" || col == "Key" || col == "Value")
            {
                SetDirty(true);
                ShowDetails();
            }
        }

        void ShowDetails()
        {
            if (detailsLabel == null) return;
            DataGridViewRow r = grid.CurrentRow;
            if (r == null || r.IsNewRow)
            {
                detailsLabel.Text = "Select a setting to see what it does in ARK.";
                return;
            }
            string key = Convert.ToString(r.Cells["Key"].Value);
            string text = key + " = " + Convert.ToString(r.Cells["Value"].Value) + (IsOn(r) ? "" : "   (turned off)")
                + "\n" + Describe.Text(key);
            if (Describe.IsPvpSensitive(key))
                text += "\nPvP: changes what you can see. Can count as an exploit on official servers.";
            detailsLabel.Text = text;
        }

        bool CommitGridEdit()
        {
            try
            {
                if (grid.IsCurrentCellInEditMode) grid.EndEdit();
                return true;
            }
            catch { return false; }
        }

        void ApplyFilter()
        {
            if (grid == null || categoryBox == null) return;
            CommitGridEdit();
            string cat = categoryBox.SelectedItem as string ?? AllCategory;
            string q = searchBox.Text.Trim();
            try { grid.CurrentCell = null; } catch { }
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                string key = Convert.ToString(r.Cells["Key"].Value);
                string rowCat = Convert.ToString(r.Cells["Category"].Value);
                string text = key + " " + Convert.ToString(r.Cells["Value"].Value) + " " + Convert.ToString(r.Cells["Desc"].Value);
                bool catOk;
                if (cat == AllCategory) catOk = true;
                else if (cat == OffCategory) catOk = !IsOn(r);
                else if (cat == PvpCategory) catOk = Describe.IsPvpSensitive(key);
                else catOk = rowCat == cat;
                bool searchOk = q.Length == 0 || text.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                r.Visible = catOk && searchOk;
            }
            ShowDetails();
        }

        void SetShownEnabled(bool on)
        {
            CommitGridEdit();
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow || !r.Visible) continue;
                r.Cells["On"].Value = on;
            }
            if (categoryBox.SelectedItem as string == OffCategory) ApplyFilter();
        }

        // ---------- State ----------

        void SetDirty(bool value)
        {
            dirty = value;
            Text = "ARK Profile Editor" + (dirty ? " *" : "");
            if (dirty) infoLabel.Text = "Unsaved changes.";
        }

        void UpdateGameState()
        {
            gameRunning = IsGameRunning();
            saveButton.Enabled = !gameRunning && profile != null;
            restoreButton.Enabled = !gameRunning;
            if (gameRunning)
            {
                statusLabel.Text = "ARK is running - you can look around, but close the game before saving.";
                statusLabel.ForeColor = Color.Firebrick;
            }
            else if (profile == null)
            {
                statusLabel.Text = "Game file not found - click 'Find automatically' or 'Browse...' (ARK\\Engine\\Config\\BaseDeviceProfiles.ini).";
                statusLabel.ForeColor = Color.DarkOrange;
            }
            else
            {
                statusLabel.Text = "ARK is closed - make your changes and press Save.";
                statusLabel.ForeColor = Color.SeaGreen;
            }
        }

        static bool IsGameRunning()
        {
            foreach (string name in new[] { "ShooterGame", "ShooterGame_BE", "ArkAscended" })
            {
                Process[] ps = Process.GetProcessesByName(name);
                bool any = ps.Length > 0;
                foreach (var p in ps) p.Dispose();
                if (any) return true;
            }
            return false;
        }

        void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!dirty) return;
            var answer = MessageBox.Show(this, "Save your changes before closing?", Text,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) e.Cancel = true;
            else if (answer == DialogResult.Yes && !SaveFile()) e.Cancel = true;
        }

        bool Confirm(string message)
        {
            return MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        void BrowseForFile()
        {
            if (dirty && !Confirm("Discard your unsaved changes?")) return;
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Pick BaseDeviceProfiles.ini (ARK\\Engine\\Config)";
                dlg.Filter = "BaseDeviceProfiles.ini|BaseDeviceProfiles.ini|INI files (*.ini)|*.ini";
                try { dlg.InitialDirectory = Path.GetDirectoryName(filePath); } catch { }
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadFile(dlg.FileName);
            }
        }

        void OpenFolder()
        {
            try
            {
                if (File.Exists(filePath)) Process.Start("explorer.exe", "/select,\"" + filePath + "\"");
                else Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(filePath) + "\"");
            }
            catch { }
        }

        static string ReadSavedPath()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    string p = File.ReadAllText(SettingsFile).Trim();
                    if (p.Length > 0 && File.Exists(p)) return p;
                }
            }
            catch { }
            return null;
        }

        void SaveSettings()
        {
            try
            {
                Directory.CreateDirectory(AppDir);
                File.WriteAllText(SettingsFile, filePath);
            }
            catch { }
        }
    }
}
