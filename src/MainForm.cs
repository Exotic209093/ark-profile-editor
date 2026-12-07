using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    public partial class MainForm : Form
    {
        const string DefaultPath = @"C:\Program Files (x86)\Steam\steamapps\common\ARK\Engine\Config\BaseDeviceProfiles.ini";
        const string AllCategory = "All settings";
        const string OffCategory = "Turned off only";
        const string PvpCategory = "PvP-sensitive only";
        const int MaxTimestampedBackups = 30;
        const int AutoSaveDelaySeconds = 3;

        readonly AppSettings settings;
        string filePath;
        ProfileFile profile;
        bool dirty, loading, gameRunning, pendingSave, saving, themeReady, bannerShown, testMode;
        DateTime exitSeenAt = DateTime.MinValue;
        DateTime lastResetCheck = DateTime.MinValue;
        int monitorHz;
        string screenshotPath, screenshotTab;

        TextBox pathBox, searchBox;
        Label statusLabel, infoLabel, detailsLabel, fpsNote, bannerLabel, presetNote, versionLabel;
        CheckBox autoUpdateBox;
        Panel updateBar;
        Label updateLabel;
        Button updateNowButton;
        ReleaseInfo latestRelease;
        bool updating;
        int cleanupTicks;
        public string UpdatedTo;
        Panel banner, contentHost, quickPanel, advancedPanel;
        RadioButton quickTabButton, advancedTabButton;
        FlowLayoutPanel cardsPanel;
        readonly List<ToggleCard> cards = new List<ToggleCard>();
        DataGridView grid;
        ComboBox categoryBox, presetBox, themeBox;
        NumericUpDown fpsBox;
        Button matchMonitorButton, saveButton, restoreButton, reloadButton, launchButton, bannerRestoreButton, presetDeleteButton;
        CheckBox readOnlyBox;
        Timer gameTimer;

        public MainForm(string themeOverride)
        {
            settings = AppSettings.Load();
            Theme.Set(themeOverride ?? settings.Theme);

            Text = "ARK Profile Editor";
            Width = 1180;
            Height = 860;
            MinimumSize = new Size(860, 600);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            monitorHz = Display.RefreshRate();
            BuildUi();
            ApplyTheme();
            themeReady = true;

            gameTimer = new Timer();
            gameTimer.Interval = 1000;
            gameTimer.Tick += delegate
            {
                UpdateGameState();
                // The previous exe may still be closing right after an update; keep trying to remove it.
                if (cleanupTicks > 0)
                {
                    cleanupTicks--;
                    if (Updater.CleanupOld(Application.ExecutablePath)) cleanupTicks = 0;
                }
            };
            gameTimer.Start();

            Load += delegate
            {
                InitialLoad();
                if (screenshotPath == null && !testMode)
                {
                    EnsureOriginalBackup();
                    cleanupTicks = Updater.CleanupOld(Application.ExecutablePath) ? 0 : 15;
                    if (UpdatedTo != null) infoLabel.Text = "Updated to version " + UpdatedTo + ".";
                    Updater.CheckAsync(this, OnUpdateFound);
                }
            };
            Activated += delegate
            {
                if (screenshotPath == null && (DateTime.Now - lastResetCheck).TotalSeconds > 2) CheckForReset();
            };
            FormClosing += OnFormClosing;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TitleBar(this);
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
                if (screenshotTab == "advanced") advancedTabButton.Checked = true;
                if (Environment.GetEnvironmentVariable("ARKPE_SHOW_UPDATE_BAR") != null)
                {
                    updateLabel.Text = "Version 9.9.9 is available (you have " + Updater.Current + ").";
                    updateBar.Visible = true;
                }
                Application.DoEvents();
                using (var bmp = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    bmp.Save(screenshotPath, System.Drawing.Imaging.ImageFormat.Png);
                }
                dirty = false;
                pendingSave = false;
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
            var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 5, Padding = new Padding(8, 8, 8, 2) };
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

            // "Your tweaks were reset" banner
            banner = new Panel { Dock = DockStyle.Top, Height = 42, Visible = false, Tag = "banner" };
            var bannerFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4), Tag = "banner", WrapContents = false };
            bannerLabel = new Label
            {
                AutoSize = true, Margin = new Padding(3, 8, 12, 3), Tag = "banner",
                Text = "Your tweaks were reset: the game file changed since you last saved here (usually Steam 'Verify integrity' or a game update).",
            };
            bannerLabel.Font = new Font(Font, FontStyle.Bold);
            bannerRestoreButton = new Button { Text = "Put my tweaks back", AutoSize = true, Tag = "accent" };
            bannerRestoreButton.Click += delegate { PutTweaksBack(); };
            var keepButton = new Button { Text = "Keep the current file", AutoSize = true };
            keepButton.Click += delegate { KeepCurrentFile(); };
            bannerFlow.Controls.Add(bannerLabel);
            bannerFlow.Controls.Add(bannerRestoreButton);
            bannerFlow.Controls.Add(keepButton);
            banner.Controls.Add(bannerFlow);

            // "New version available" bar
            updateBar = new Panel { Dock = DockStyle.Top, Height = 42, Visible = false, Tag = "surface" };
            var updateFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4), Tag = "surface", WrapContents = false };
            updateLabel = new Label { AutoSize = true, Margin = new Padding(3, 8, 12, 3), Tag = "surface" };
            updateLabel.Font = new Font(Font, FontStyle.Bold);
            updateNowButton = new Button { Text = "Update now", AutoSize = true, Tag = "accent" };
            updateNowButton.Click += delegate { StartUpdate(false); };
            var notesButton = new Button { Text = "What's new", AutoSize = true };
            notesButton.Click += delegate { if (latestRelease != null) OpenUrl(latestRelease.PageUrl); };
            updateFlow.Controls.Add(updateLabel);
            updateFlow.Controls.Add(updateNowButton);
            updateFlow.Controls.Add(notesButton);
            updateBar.Controls.Add(updateFlow);

            // Presets row
            var presetRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 2, 8, 2) };
            var presetTitle = MakeLabel("Preset:");
            presetTitle.Font = new Font(Font, FontStyle.Bold);
            presetRow.Controls.Add(presetTitle);
            presetBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, Margin = new Padding(3, 5, 3, 3) };
            presetBox.SelectedIndexChanged += delegate { UpdatePresetNote(); };
            presetRow.Controls.Add(presetBox);
            var applyPreset = new Button { Text = "Apply", AutoSize = true };
            applyPreset.Click += delegate { ApplySelectedPreset(); };
            presetRow.Controls.Add(applyPreset);
            var savePreset = new Button { Text = "Save current as...", AutoSize = true };
            savePreset.Click += delegate { SavePresetAs(); };
            presetRow.Controls.Add(savePreset);
            presetDeleteButton = new Button { Text = "Delete", AutoSize = true };
            presetDeleteButton.Click += delegate { DeletePreset(); };
            presetRow.Controls.Add(presetDeleteButton);
            var importPreset = new Button { Text = "Import...", AutoSize = true };
            importPreset.Click += delegate { ImportPreset(); };
            presetRow.Controls.Add(importPreset);
            var exportPreset = new Button { Text = "Export current...", AutoSize = true };
            exportPreset.Click += delegate { ExportPreset(); };
            presetRow.Controls.Add(exportPreset);
            presetNote = MakeLabel("");
            presetNote.Tag = "muted";
            presetNote.MaximumSize = new Size(420, 0);
            presetRow.Controls.Add(presetNote);
            ReloadPresets(null);

            // Tab bar
            var tabBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 4, 8, 0) };
            quickTabButton = MakeTabButton("Quick toggles");
            advancedTabButton = MakeTabButton("All settings (advanced)");
            tabBar.Controls.Add(quickTabButton);
            tabBar.Controls.Add(advancedTabButton);
            quickTabButton.Checked = true;

            contentHost = new Panel { Dock = DockStyle.Fill };
            quickPanel = new Panel { Dock = DockStyle.Fill };
            advancedPanel = new Panel { Dock = DockStyle.Fill, Visible = false };
            contentHost.Controls.Add(quickPanel);
            contentHost.Controls.Add(advancedPanel);
            BuildQuickPanel();
            BuildAdvancedPanel();

            // Bottom bar: version/update/theme on the left, actions on the right
            var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 2, Padding = new Padding(8, 4, 8, 8) };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var left = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Left, WrapContents = false };
            versionLabel = MakeLabel("v" + Updater.Current);
            versionLabel.Tag = "muted";
            left.Controls.Add(versionLabel);
            autoUpdateBox = new CheckBox { Text = "Install updates automatically", AutoSize = true, Checked = settings.AutoUpdate, Margin = new Padding(10, 9, 6, 3) };
            autoUpdateBox.CheckedChanged += delegate
            {
                settings.AutoUpdate = autoUpdateBox.Checked;
                settings.Save();
            };
            left.Controls.Add(autoUpdateBox);
            left.Controls.Add(MakeLabel("Theme:"));
            themeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80, Margin = new Padding(3, 5, 3, 3) };
            themeBox.Items.AddRange(new object[] { "Auto", "Light", "Dark" });
            themeBox.SelectedIndex = settings.Theme == "light" ? 1 : settings.Theme == "dark" ? 2 : 0;
            themeBox.SelectedIndexChanged += delegate { ChangeTheme(); };
            left.Controls.Add(themeBox);
            bottom.Controls.Add(left, 0, 0);

            var right = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            saveButton = new Button { Text = "Save", AutoSize = true, MinimumSize = new Size(100, 32), Tag = "accent" };
            saveButton.Font = new Font(Font, FontStyle.Bold);
            saveButton.Click += delegate { SaveFile(); };
            right.Controls.Add(saveButton);
            launchButton = new Button { Text = "Launch ARK", AutoSize = true, MinimumSize = new Size(90, 32) };
            launchButton.Click += delegate { LaunchGame(); };
            right.Controls.Add(launchButton);
            reloadButton = new Button { Text = "Reload", AutoSize = true, MinimumSize = new Size(70, 32) };
            reloadButton.Click += delegate
            {
                if (!dirty || Confirm("Discard your unsaved changes and reload the file?")) LoadFile(filePath);
            };
            right.Controls.Add(reloadButton);
            restoreButton = new Button { Text = "Restore backup...", AutoSize = true, MinimumSize = new Size(80, 32) };
            restoreButton.Click += delegate { RestoreBackup(); };
            right.Controls.Add(restoreButton);
            readOnlyBox = new CheckBox { Text = "Keep file read-only", AutoSize = true, Checked = true, Margin = new Padding(12, 9, 12, 3) };
            readOnlyBox.CheckedChanged += delegate { ApplyReadOnlyNow(); };
            right.Controls.Add(readOnlyBox);
            bottom.Controls.Add(right, 1, 0);
            infoLabel = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 22, Tag = "muted",
                Padding = new Padding(12, 4, 12, 0), AutoEllipsis = true,
            };

            Controls.Add(contentHost);
            Controls.Add(tabBar);
            Controls.Add(presetRow);
            Controls.Add(banner);
            Controls.Add(updateBar);
            Controls.Add(top);
            Controls.Add(infoLabel);
            Controls.Add(bottom);
            contentHost.BringToFront();
        }

        RadioButton MakeTabButton(string text)
        {
            var rb = new RadioButton
            {
                Text = text, Appearance = Appearance.Button, AutoSize = true, MinimumSize = new Size(170, 32),
                TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 0, 4, 0), Cursor = Cursors.Hand,
            };
            rb.Font = new Font(Font, FontStyle.Bold);
            rb.CheckedChanged += delegate
            {
                if (!rb.Checked) return;
                ShowTab(rb == quickTabButton);
            };
            return rb;
        }

        void ShowTab(bool quick)
        {
            if (quickPanel == null || advancedPanel == null) return;
            CommitGridEdit();
            quickPanel.Visible = quick;
            advancedPanel.Visible = !quick;
            if (quick) RefreshQuick();
            else ApplyFilter();
            foreach (var rb in new[] { quickTabButton, advancedTabButton })
                if (rb != null) Theme.Apply(rb);
        }

        void BuildQuickPanel()
        {
            var fpsRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 0) };
            var fpsTitle = MakeLabel("FPS cap:");
            fpsTitle.Font = new Font(Font.FontFamily, 10.5f, FontStyle.Bold);
            fpsRow.Controls.Add(fpsTitle);
            fpsBox = new NumericUpDown { Minimum = 30, Maximum = 1000, Value = 144, Width = 70, Margin = new Padding(3, 6, 3, 3) };
            fpsRow.Controls.Add(fpsBox);
            var applyFps = new Button { Text = "Apply", AutoSize = true };
            applyFps.Click += delegate { ApplyFps((int)fpsBox.Value); };
            fpsRow.Controls.Add(applyFps);
            matchMonitorButton = new Button { AutoSize = true, Visible = monitorHz > 0, Text = "Match my monitor (" + monitorHz + " Hz)" };
            matchMonitorButton.Click += delegate
            {
                fpsBox.Value = Math.Max(fpsBox.Minimum, Math.Min(fpsBox.Maximum, monitorHz));
                ApplyFps(monitorHz);
            };
            fpsRow.Controls.Add(matchMonitorButton);
            fpsNote = MakeLabel("");
            fpsNote.Tag = "muted";
            fpsRow.Controls.Add(fpsNote);

            var note = new Label
            {
                Text = "Click a tile to switch it on or off, then press Save. Off = ARK's normal setting. "
                    + "The text says what each setting is meant to do; ARK ignores a few lines, so check in game.",
                Dock = DockStyle.Top, AutoSize = false, Height = 26, Tag = "muted", Padding = new Padding(12, 6, 8, 0),
            };

            cardsPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, Padding = new Padding(6, 2, 6, 6) };
            foreach (QuickToggle t in QuickToggles.All)
            {
                var card = new ToggleCard(t, Font);
                card.Toggled += delegate (object s, EventArgs e) { ToggleQuick((ToggleCard)s); };
                cards.Add(card);
                cardsPanel.Controls.Add(card);
            }
            cardsPanel.Resize += delegate { LayoutCards(); };

            quickPanel.Controls.Add(cardsPanel);
            quickPanel.Controls.Add(note);
            quickPanel.Controls.Add(fpsRow);
            cardsPanel.BringToFront();
        }

        void BuildAdvancedPanel()
        {
            var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 4) };
            filters.Controls.Add(MakeLabel("Show:"));
            categoryBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Margin = new Padding(3, 5, 3, 3) };
            categoryBox.Items.Add(AllCategory);
            categoryBox.Items.AddRange(Describe.Categories);
            categoryBox.Items.Add(OffCategory);
            categoryBox.Items.Add(PvpCategory);
            categoryBox.SelectedIndex = 0;
            categoryBox.SelectedIndexChanged += delegate { ApplyFilter(); };
            filters.Controls.Add(categoryBox);
            filters.Controls.Add(MakeLabel("Search:"));
            searchBox = new TextBox { Width = 180, Margin = new Padding(3, 6, 3, 3) };
            searchBox.TextChanged += delegate { ApplyFilter(); };
            filters.Controls.Add(searchBox);
            var enableShown = new Button { Text = "Turn on shown", AutoSize = true };
            enableShown.Click += delegate { SetShownEnabled(true); };
            filters.Controls.Add(enableShown);
            var disableShown = new Button { Text = "Turn off shown", AutoSize = true };
            disableShown.Click += delegate { SetShownEnabled(false); };
            filters.Controls.Add(disableShown);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true, AllowUserToDeleteRows = true,
                AllowUserToResizeRows = false, RowHeadersWidth = 28, BorderStyle = BorderStyle.None,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2, EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing, ColumnHeadersHeight = 30,
            };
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

            detailsLabel = new Label { Dock = DockStyle.Bottom, AutoSize = false, Height = 58, Tag = "surface", Padding = new Padding(10, 6, 10, 6) };
            var hint = new Label
            {
                Text = "Untick a setting to turn it off (ARK uses its normal value). Double-click a Value to edit it. "
                    + "Add rows at the bottom; select a row and press Delete to remove it.",
                Dock = DockStyle.Bottom, AutoSize = false, Height = 22, Tag = "muted", Padding = new Padding(10, 4, 8, 0),
            };

            advancedPanel.Controls.Add(grid);
            advancedPanel.Controls.Add(detailsLabel);
            advancedPanel.Controls.Add(hint);
            advancedPanel.Controls.Add(filters);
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

        // ---------- Theme ----------

        void ChangeTheme()
        {
            if (!themeReady) return;
            string mode = themeBox.SelectedIndex == 1 ? "light" : themeBox.SelectedIndex == 2 ? "dark" : "auto";
            settings.Theme = mode;
            settings.Save();
            Theme.Set(mode);
            ApplyTheme();
        }

        void ApplyTheme()
        {
            SuspendLayout();
            Theme.Apply(this);
            cardsPanel.BackColor = Theme.Back;
            StyleGrid();
            UpdateGameState();
            ResumeLayout();
            Theme.TitleBar(this);
            Theme.Scrollbars(cardsPanel);
            Theme.Scrollbars(grid);
            Invalidate(true);
        }

        void StyleGrid()
        {
            grid.BackgroundColor = Theme.Surface;
            grid.GridColor = Theme.Border;
            grid.DefaultCellStyle.BackColor = Theme.Surface;
            grid.DefaultCellStyle.ForeColor = Theme.Text;
            grid.DefaultCellStyle.SelectionBackColor = Theme.Selection;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.Alt;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Back;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Back;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font(Font, FontStyle.Bold);
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.RowHeadersDefaultCellStyle.BackColor = Theme.Back;
            grid.RowHeadersDefaultCellStyle.SelectionBackColor = Theme.Selection;
            grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.Columns["Category"].DefaultCellStyle.ForeColor = Theme.Muted;
            grid.Columns["Desc"].DefaultCellStyle.ForeColor = Theme.Text;
            grid.Columns["Pvp"].DefaultCellStyle.ForeColor = Theme.Warn;
            foreach (DataGridViewRow r in grid.Rows)
                if (!r.IsNewRow) StyleRow(r);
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

        void SetToggle(QuickToggle t, bool on)
        {
            foreach (var kv in t.Settings)
            {
                if (on) SetSetting(kv.Key, kv.Value);
                else
                {
                    DataGridViewRow r = FindRow(kv.Key);
                    if (r != null) r.Cells["On"].Value = false;
                }
            }
        }

        void ToggleQuick(ToggleCard card)
        {
            if (profile == null) return;
            CommitGridEdit();
            bool turnOff = card.State == CheckState.Checked;
            SetToggle(card.Toggle, !turnOff);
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

        // ---------- Presets ----------

        void ReloadPresets(string selectName)
        {
            presetBox.Items.Clear();
            foreach (var p in PresetStore.BuiltIns()) presetBox.Items.Add(p);
            foreach (var p in PresetStore.LoadUser()) presetBox.Items.Add(p);
            int index = 0;
            if (selectName != null)
            {
                for (int i = 0; i < presetBox.Items.Count; i++)
                {
                    var p = (Preset)presetBox.Items[i];
                    if (!p.BuiltIn && string.Equals(p.Name, selectName, StringComparison.OrdinalIgnoreCase)) index = i;
                }
            }
            presetBox.SelectedIndex = index;
            UpdatePresetNote();
        }

        void UpdatePresetNote()
        {
            var p = presetBox.SelectedItem as Preset;
            presetNote.Text = p != null ? p.Description : "";
            if (presetDeleteButton != null) presetDeleteButton.Enabled = p != null && !p.BuiltIn;
        }

        void ApplySelectedPreset()
        {
            var p = presetBox.SelectedItem as Preset;
            if (p == null || profile == null) return;
            CommitGridEdit();
            if (p.Kind == Preset.User) ReplaceEntries(p.Entries);
            else if (p.Kind == Preset.Vanilla)
            {
                foreach (DataGridViewRow r in grid.Rows)
                    if (!r.IsNewRow && Convert.ToString(r.Cells["Category"].Value) != "FPS") r.Cells["On"].Value = false;
            }
            else
            {
                foreach (QuickToggle t in QuickToggles.All)
                    SetToggle(t, p.Kind == Preset.Max || !t.PvpWarning);
                if (p.Kind == Preset.PvpSafe)
                {
                    foreach (DataGridViewRow r in grid.Rows)
                        if (!r.IsNewRow && Describe.IsPvpSensitive(Convert.ToString(r.Cells["Key"].Value))) r.Cells["On"].Value = false;
                }
            }
            SetDirty(true);
            RefreshQuick();
            ApplyFilter();
            infoLabel.Text = "Preset '" + p.Name + "' applied - press Save to write it (Reload undoes it).";
        }

        void ReplaceEntries(List<CVarEntry> entries)
        {
            loading = true;
            try
            {
                grid.Rows.Clear();
                foreach (var e in entries) AddRow(e.Enabled, e.Key, e.Value, e.HasEquals);
            }
            finally { loading = false; }
        }

        void SavePresetAs()
        {
            if (profile == null) return;
            CommitGridEdit();
            var current = presetBox.SelectedItem as Preset;
            string name = PromptForm.Ask(this, "Save preset", "Name for this preset (for example PvP, Farming, Boss fights):",
                current != null && !current.BuiltIn ? current.Name : "");
            if (name == null) return;
            string path = PresetStore.PathFor(name);
            if (File.Exists(path) && !Confirm("A preset called '" + name + "' already exists. Replace it?")) return;
            try
            {
                Directory.CreateDirectory(Paths.PresetDir);
                PresetStore.Write(path, name, GatherEntries());
                ReloadPresets(name);
                infoLabel.Text = "Saved preset '" + name + "'.";
            }
            catch (Exception ex) { ShowError("Could not save the preset", ex); }
        }

        void DeletePreset()
        {
            var p = presetBox.SelectedItem as Preset;
            if (p == null || p.BuiltIn) return;
            if (!Confirm("Delete the preset '" + p.Name + "'?")) return;
            try
            {
                File.Delete(PresetStore.PathFor(p.Name));
                ReloadPresets(null);
                infoLabel.Text = "Deleted preset '" + p.Name + "'.";
            }
            catch (Exception ex) { ShowError("Could not delete the preset", ex); }
        }

        void ImportPreset()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Import a preset or config";
                dlg.Filter = "Presets and configs (*.arkpreset;*.ini;*.txt)|*.arkpreset;*.ini;*.txt|All files (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Preset p = PresetStore.Import(dlg.FileName);
                    string path = PresetStore.PathFor(p.Name);
                    if (File.Exists(path) && !Confirm("A preset called '" + p.Name + "' already exists. Replace it?")) return;
                    Directory.CreateDirectory(Paths.PresetDir);
                    PresetStore.Write(path, p.Name, p.Entries);
                    ReloadPresets(p.Name);
                    if (profile != null && Confirm("Imported '" + p.Name + "' (" + p.Entries.Count + " lines). Apply it now?"))
                        ApplySelectedPreset();
                }
                catch (Exception ex) { ShowError("Could not import that file", ex); }
            }
        }

        void ExportPreset()
        {
            if (profile == null) return;
            CommitGridEdit();
            var current = presetBox.SelectedItem as Preset;
            string name = current != null && !current.BuiltIn ? current.Name : "My ARK settings";
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Export your current settings";
                dlg.Filter = "ARK preset (*.arkpreset)|*.arkpreset";
                dlg.FileName = Path.GetFileName(PresetStore.PathFor(name));
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    PresetStore.Write(dlg.FileName, Path.GetFileNameWithoutExtension(dlg.FileName), GatherEntries());
                    infoLabel.Text = "Exported to " + Path.GetFileName(dlg.FileName) + ".";
                }
                catch (Exception ex) { ShowError("Could not export", ex); }
            }
        }

        // ---------- Load / save ----------

        void InitialLoad()
        {
            if (!string.IsNullOrEmpty(settings.FilePath) && File.Exists(settings.FilePath))
            {
                LoadFile(settings.FilePath);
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
            pendingSave = false;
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
                    if (screenshotPath == null)
                    {
                        settings.FilePath = path;
                        settings.Save();
                    }
                    infoLabel.Text = "Loaded " + (grid.Rows.Count - 1) + " settings.";
                }
                else infoLabel.Text = "Game file not found.";
            }
            catch (Exception ex)
            {
                profile = null;
                ShowError("Could not read the file", ex);
            }
            finally
            {
                loading = false;
                SetDirty(false);
                ApplyFilter();
                RefreshQuick();
                CheckForReset();
                UpdateGameState();
            }
        }

        // Saves now, or - while ARK is running - queues the save for when the game closes.
        bool SaveFile()
        {
            if (profile == null) return false;
            if (!CommitGridEdit()) return false;
            if (IsGameRunning())
            {
                if (dirty)
                {
                    pendingSave = true;
                    infoLabel.Text = "ARK is running - your changes will save automatically when it closes.";
                }
                UpdateGameState();
                return false;
            }

            saving = true;
            try
            {
                BackupCurrent();
                profile.WriteCVars(GatherEntries());
                ClearReadOnly(filePath);
                profile.Save(filePath);
                if (readOnlyBox.Checked) new FileInfo(filePath).IsReadOnly = true;
                WriteSnapshot(File.ReadAllBytes(filePath));
                pendingSave = false;
                SetDirty(false);
                HideBanner();
                infoLabel.Text = "Saved at " + DateTime.Now.ToString("HH:mm:ss") + ". Start ARK to see the changes.";
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Windows blocked the write. Right-click the app and choose 'Run as administrator', then save again.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex) { ShowError("Save failed", ex); }
            finally { saving = false; }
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
                list.Add(new CVarEntry
                {
                    Enabled = IsOn(r),
                    Key = key,
                    Value = (Convert.ToString(r.Cells["Value"].Value) ?? "").Trim(),
                    HasEquals = !(r.Tag is bool) || (bool)r.Tag,
                });
            }
            return list;
        }

        void LaunchGame()
        {
            if (profile == null || IsGameRunning()) return;
            if (dirty)
            {
                var answer = MessageBox.Show(this, "Save your changes before starting ARK?", Text,
                    MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                if (answer == DialogResult.Yes && !SaveFile()) return;
            }
            string target = GameLocator.LaunchTarget(filePath);
            if (target == null)
            {
                MessageBox.Show(this, "Couldn't work out how to start ARK from this folder. Start it from Steam or Epic.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Process.Start(target);
                infoLabel.Text = "Starting ARK...";
            }
            catch (Exception ex) { ShowError("Could not start ARK", ex); }
        }

        // ---------- Reset detection ----------

        void CheckForReset()
        {
            lastResetCheck = DateTime.Now;
            if (profile == null || dirty || loading || !File.Exists(filePath)) return;
            try
            {
                byte[] current = File.ReadAllBytes(filePath);
                bool sameFile = string.Equals(settings.LastSavedPath, filePath, StringComparison.OrdinalIgnoreCase);
                if (sameFile && File.Exists(Paths.SnapshotFile))
                {
                    if (current.SequenceEqual(File.ReadAllBytes(Paths.SnapshotFile))) HideBanner();
                    else ShowBanner();
                }
                else if (screenshotPath == null)
                {
                    WriteSnapshot(current);
                    HideBanner();
                }
            }
            catch { }
        }

        void WriteSnapshot(byte[] data)
        {
            Directory.CreateDirectory(Paths.AppDir);
            File.WriteAllBytes(Paths.SnapshotFile, data);
            settings.LastSavedPath = filePath;
            settings.Save();
        }

        void ShowBanner()
        {
            if (bannerShown) return;
            bannerShown = true;
            banner.Visible = true;
            UpdateGameState();
        }

        void HideBanner()
        {
            bannerShown = false;
            banner.Visible = false;
        }

        void PutTweaksBack()
        {
            if (IsGameRunning())
            {
                MessageBox.Show(this, "Close ARK first, then put your tweaks back.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!File.Exists(Paths.SnapshotFile)) { HideBanner(); return; }
            if (dirty && !Confirm("This replaces your unsaved changes too. Continue?")) return;
            try
            {
                BackupCurrent();
                ClearReadOnly(filePath);
                File.Copy(Paths.SnapshotFile, filePath, true);
                ClearReadOnly(filePath);
                if (readOnlyBox.Checked) new FileInfo(filePath).IsReadOnly = true;
                LoadFile(filePath);
                infoLabel.Text = "Your tweaks are back. The reset file was backed up first.";
            }
            catch (Exception ex) { ShowError("Could not put your tweaks back", ex); }
        }

        void KeepCurrentFile()
        {
            try
            {
                WriteSnapshot(File.ReadAllBytes(filePath));
                HideBanner();
                LoadFile(filePath);
                infoLabel.Text = "Keeping the current file.";
            }
            catch (Exception ex) { ShowError("Could not update", ex); }
        }

        // ---------- Backups ----------

        void EnsureOriginalBackup()
        {
            try
            {
                Directory.CreateDirectory(Paths.BackupDir);
                string original = Path.Combine(Paths.BackupDir, "original-BaseDeviceProfiles.ini");
                if (File.Exists(original) || !File.Exists(filePath)) return;
                File.Copy(filePath, original);
                ClearReadOnly(original);
            }
            catch { }
        }

        void BackupCurrent()
        {
            if (!File.Exists(filePath)) return;
            Directory.CreateDirectory(Paths.BackupDir);
            string dest = Path.Combine(Paths.BackupDir, "BaseDeviceProfiles-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".ini");
            File.Copy(filePath, dest, true);
            ClearReadOnly(dest);
            var old = new DirectoryInfo(Paths.BackupDir).GetFiles("BaseDeviceProfiles-*.ini")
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
            if (IsGameRunning())
            {
                MessageBox.Show(this, "ARK is running. Close the game first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Directory.CreateDirectory(Paths.BackupDir);
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Pick a backup to restore";
                dlg.InitialDirectory = Paths.BackupDir;
                dlg.Filter = "INI files (*.ini)|*.ini|All files (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!Confirm("Replace the game's file with:\n" + Path.GetFileName(dlg.FileName) + "?\n\nThe current file is backed up first.")) return;
                try
                {
                    BackupCurrent();
                    ClearReadOnly(filePath);
                    File.Copy(dlg.FileName, filePath, true);
                    ClearReadOnly(filePath);
                    if (readOnlyBox.Checked) new FileInfo(filePath).IsReadOnly = true;
                    WriteSnapshot(File.ReadAllBytes(filePath));
                    LoadFile(filePath);
                    infoLabel.Text = "Restored " + Path.GetFileName(dlg.FileName) + ".";
                }
                catch (Exception ex) { ShowError("Restore failed", ex); }
            }
        }

        void ApplyReadOnlyNow()
        {
            if (loading || profile == null || !File.Exists(filePath) || IsGameRunning()) return;
            try { new FileInfo(filePath).IsReadOnly = readOnlyBox.Checked; }
            catch (Exception ex) { ShowError("Could not change read-only", ex); }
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
            Color c = IsOn(r) ? Theme.Text : Theme.OffText;
            r.Cells["Key"].Style.ForeColor = c;
            r.Cells["Value"].Style.ForeColor = c;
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
            if (dirty && !pendingSave) infoLabel.Text = "Unsaved changes.";
        }

        void UpdateGameState()
        {
            if (saving || saveButton == null) return;
            gameRunning = IsGameRunning();

            if (gameRunning) exitSeenAt = DateTime.MinValue;
            else if (pendingSave)
            {
                if (exitSeenAt == DateTime.MinValue) exitSeenAt = DateTime.Now;
                else if ((DateTime.Now - exitSeenAt).TotalSeconds >= AutoSaveDelaySeconds)
                {
                    exitSeenAt = DateTime.MinValue;
                    if (SaveFile())
                    {
                        infoLabel.Text = "Saved automatically after ARK closed (" + DateTime.Now.ToString("HH:mm:ss") + ").";
                        FlashTaskbar();
                    }
                    else pendingSave = false;
                }
            }

            saveButton.Enabled = profile != null && !(gameRunning && pendingSave);
            saveButton.Text = gameRunning ? (pendingSave ? "Saves when ARK closes" : "Save when ARK closes") : "Save";
            launchButton.Enabled = profile != null && !gameRunning;
            restoreButton.Enabled = !gameRunning;
            bannerRestoreButton.Enabled = !gameRunning;

            if (gameRunning)
            {
                statusLabel.Text = pendingSave
                    ? "ARK is running - your changes will save automatically when the game closes. Keep this window open."
                    : "ARK is running - make changes and press Save; they'll be written when the game closes.";
                statusLabel.ForeColor = pendingSave ? Theme.Partial : Theme.Bad;
            }
            else if (profile == null)
            {
                statusLabel.Text = "Game file not found - click 'Find automatically' or 'Browse...' (ARK\\Engine\\Config\\BaseDeviceProfiles.ini).";
                statusLabel.ForeColor = Theme.Partial;
            }
            else
            {
                statusLabel.Text = "ARK is closed - make your changes and press Save.";
                statusLabel.ForeColor = Theme.Good;
            }
        }

        internal static Func<bool> GameProbe;

        static bool IsGameRunning()
        {
            if (GameProbe != null) return GameProbe();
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
            if (screenshotPath != null || !dirty || updating) return;
            if (IsGameRunning())
            {
                var answer = MessageBox.Show(this,
                    "ARK is still running, so your changes haven't been written yet.\n\n"
                    + "Yes = keep this window open (minimised) and save automatically when the game closes.\n"
                    + "No = close and lose the changes.", Text,
                    MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.No) return;
                e.Cancel = true;
                if (answer == DialogResult.Yes)
                {
                    pendingSave = true;
                    UpdateGameState();
                    WindowState = FormWindowState.Minimized;
                }
                return;
            }
            var save = MessageBox.Show(this, "Save your changes before closing?", Text,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (save == DialogResult.Cancel) e.Cancel = true;
            else if (save == DialogResult.Yes && !SaveFile()) e.Cancel = true;
        }

        // ---------- Self-update ----------

        void OnUpdateFound(ReleaseInfo r)
        {
            latestRelease = r;
            updateLabel.Text = "Version " + r.Version + " is available (you have " + Updater.Current + ").";
            updateNowButton.Enabled = true;
            updateBar.Visible = true;
            if (settings.AutoUpdate) StartUpdate(true);
        }

        void StartUpdate(bool automatic)
        {
            if (latestRelease == null || updating) return;
            if (dirty || pendingSave)
            {
                if (automatic) updateLabel.Text += " Press Update now after you save.";
                else MessageBox.Show(this, "Save or reload your changes first, then update.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            updating = true;
            updateNowButton.Enabled = false;
            updateLabel.Text = "Downloading version " + latestRelease.Version + "...";
            ReleaseInfo r = latestRelease;
            string target = Application.ExecutablePath;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Exception error = null;
                try { Updater.DownloadAndInstall(r, target); }
                catch (Exception ex) { error = ex; }
                BeginInvoke((Action)(() => FinishUpdate(r, target, error, automatic)));
            });
        }

        void FinishUpdate(ReleaseInfo r, string target, Exception error, bool automatic)
        {
            if (error != null)
            {
                updating = false;
                updateNowButton.Enabled = true;
                bool blocked = error is UnauthorizedAccessException;
                updateLabel.Text = blocked
                    ? "Version " + r.Version + " is available, but Windows won't let the app update itself in this folder."
                    : "Update to " + r.Version + " failed: " + error.Message;
                if (!automatic && blocked && Confirm("Windows won't let the app replace itself in this folder. Open the download page instead?"))
                    OpenUrl(r.PageUrl);
                return;
            }
            if (dirty || pendingSave)
            {
                // Changes were made during the download: don't restart and lose them.
                updating = false;
                updateLabel.Text = "Version " + r.Version + " is installed. It starts next time you open the app.";
                return;
            }
            updateLabel.Text = "Updated to " + r.Version + " - restarting...";
            if (Environment.GetEnvironmentVariable("ARKPE_NO_RESTART") == null)
            {
                try { Process.Start(target, "--updated-to " + r.Version); }
                catch
                {
                    updating = false;
                    updateLabel.Text = "Updated to " + r.Version + ". Reopen the app to use it.";
                    return;
                }
            }
            Close();
        }

        bool Confirm(string message)
        {
            return MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        void ShowError(string what, Exception ex)
        {
            MessageBox.Show(this, what + ":\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        static void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)) return;
            try { Process.Start(url); } catch { }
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

        [StructLayout(LayoutKind.Sequential)]
        struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        [DllImport("user32.dll")]
        static extern bool FlashWindowEx(ref FLASHWINFO info);

        void FlashTaskbar()
        {
            if (ContainsFocus) return;
            var f = new FLASHWINFO { hwnd = Handle, dwFlags = 3 | 12 }; // FLASHW_ALL | FLASHW_TIMERNOFG
            f.cbSize = (uint)Marshal.SizeOf(f);
            FlashWindowEx(ref f);
        }
    }
}
