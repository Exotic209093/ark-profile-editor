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

        TextBox searchBox;
        Label pathBox, statusNote, infoLabel, detailsLabel, fpsNote, bannerLabel, presetNote, versionLabel;
        StatusPill statusPill;
        CheckBox autoUpdateBox;
        Panel updateBar;
        Label updateLabel;
        Button updateNowButton;
        ReleaseInfo latestRelease;
        bool updating;
        int cleanupTicks;
        public string UpdatedTo;
        Panel banner, contentHost, quickPanel, advancedPanel, sidebar;
        RadioButton quickTabButton, advancedTabButton;
        FlowLayoutPanel rowsPanel, sidebarFlow;
        readonly ToolTip tips = new ToolTip();
        readonly List<ToggleRow> cards = new List<ToggleRow>();
        readonly List<SectionHeader> headers = new List<SectionHeader>();
        DataGridView grid;
        ComboBox categoryBox, themeBox;
        PresetList presetBox;
        NumericUpDown fpsBox;
        Button matchMonitorButton, saveButton, restoreButton, reloadButton, launchButton, bannerRestoreButton, presetDeleteButton;
        CheckBox readOnlyBox;
        Timer gameTimer;

        public MainForm(string themeOverride)
        {
            settings = AppSettings.Load();
            Theme.Set(themeOverride ?? settings.Theme);

            Text = "ARK Profile Editor";
            Width = 1240;
            Height = 880;
            MinimumSize = new Size(1000, 640);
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
        //
        //  header:  title | game status pill | status note ................ Launch ARK | Save
        //  banners: tweaks reset / update available (only when needed)
        //  body:    sidebar (frame rate, presets, game file; app options at the foot) | tabs + rows or table
        //           status line under the main column

        const int SideInner = 250;

        void BuildUi()
        {
            // Header
            var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 66, ColumnCount = 4, Padding = new Padding(20, 13, 16, 11), Tag = "back" };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Paint += delegate (object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            var title = new Label { Text = "ARK Profile Editor", AutoSize = true, Font = Fonts.Display(21f), Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 18, 0) };
            statusPill = new StatusPill { Anchor = AnchorStyles.Left, Margin = new Padding(0, 1, 12, 0) };
            statusNote = new Label { Dock = DockStyle.Fill, AutoSize = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Tag = "muted", Margin = new Padding(0) };
            var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            launchButton = MakeButton("Launch ARK");
            launchButton.Font = Fonts.Display(13f);
            launchButton.Click += delegate { LaunchGame(); };
            saveButton = MakeButton("Save");
            saveButton.Tag = "accent";
            saveButton.Font = Fonts.Display(13f);
            saveButton.MinimumSize = new Size(96, 36);
            saveButton.Margin = new Padding(8, 0, 0, 0);
            saveButton.Click += delegate { SaveFile(); };
            launchButton.MinimumSize = new Size(0, 36);
            actions.Controls.Add(launchButton);
            actions.Controls.Add(saveButton);
            header.Controls.Add(title, 0, 0);
            header.Controls.Add(statusPill, 1, 0);
            header.Controls.Add(statusNote, 2, 0);
            header.Controls.Add(actions, 3, 0);

            // "Your tweaks were reset" banner
            banner = new Panel { Dock = DockStyle.Top, Height = 46, Visible = false, Tag = "banner" };
            var bannerFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 6, 12, 4), WrapContents = false };
            bannerLabel = new Label
            {
                AutoSize = true, Margin = new Padding(0, 8, 14, 0), Tag = "banner",
                Text = "Your tweaks were reset. The game file changed since you last saved here, usually from Steam's file check or a game update.",
            };
            bannerRestoreButton = MakeButton("Put my tweaks back");
            bannerRestoreButton.Tag = "accent";
            bannerRestoreButton.Click += delegate { PutTweaksBack(); };
            var keepButton = MakeButton("Keep the current file");
            keepButton.Click += delegate { KeepCurrentFile(); };
            bannerFlow.Controls.Add(bannerLabel);
            bannerFlow.Controls.Add(bannerRestoreButton);
            bannerFlow.Controls.Add(keepButton);
            banner.Controls.Add(bannerFlow);

            // "New version available" bar
            updateBar = new Panel { Dock = DockStyle.Top, Height = 46, Visible = false, Tag = "surface" };
            var updateFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 6, 12, 4), WrapContents = false };
            updateLabel = new Label { AutoSize = true, Margin = new Padding(0, 8, 14, 0) };
            updateNowButton = MakeButton("Update now");
            updateNowButton.Tag = "accent";
            updateNowButton.Click += delegate { StartUpdate(false); };
            var notesButton = MakeButton("What's new");
            notesButton.Click += delegate { if (latestRelease != null) OpenUrl(latestRelease.PageUrl); };
            updateFlow.Controls.Add(updateLabel);
            updateFlow.Controls.Add(updateNowButton);
            updateFlow.Controls.Add(notesButton);
            updateBar.Controls.Add(updateFlow);

            BuildSidebar();

            // Main column: tabs, content, status line
            var main = new Panel { Dock = DockStyle.Fill, Tag = "back", Padding = new Padding(20, 6, 20, 0) };
            var tabBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, Padding = new Padding(0, 4, 0, 6) };
            quickTabButton = MakeTabButton("Quick toggles");
            advancedTabButton = MakeTabButton("All settings");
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

            infoLabel = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 32, Tag = "muted",
                TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Padding = new Padding(2, 0, 0, 2),
            };
            main.Controls.Add(contentHost);
            main.Controls.Add(tabBar);
            main.Controls.Add(infoLabel);
            contentHost.BringToFront();

            Controls.Add(main);
            Controls.Add(sidebar);
            Controls.Add(banner);
            Controls.Add(updateBar);
            Controls.Add(header);
            main.BringToFront();
        }

        void BuildSidebar()
        {
            sidebar = new Panel { Dock = DockStyle.Left, Width = SideInner + 44, Tag = "surface" };
            sidebar.Paint += delegate (object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            };
            var flow = sidebarFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
                Padding = new Padding(22, 8, 16, 8),
            };

            // Frame rate
            flow.Controls.Add(SideHeading("Frame rate", true));
            var fpsLine = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            fpsBox = new NumericUpDown { Minimum = 30, Maximum = 1000, Value = 144, Width = 92, Font = Fonts.Display(17f), Margin = new Padding(0, 0, 10, 0) };
            fpsBox.AccessibleName = "FPS cap";
            var fpsUnit = new Label { Text = "FPS cap", AutoSize = true, Tag = "muted", Margin = new Padding(0, 11, 12, 0) };
            var applyFps = MakeButton("Apply");
            applyFps.Margin = new Padding(0, 3, 0, 0);
            applyFps.Click += delegate { ApplyFps((int)fpsBox.Value); };
            fpsLine.Controls.Add(fpsBox);
            fpsLine.Controls.Add(fpsUnit);
            fpsLine.Controls.Add(applyFps);
            flow.Controls.Add(fpsLine);
            matchMonitorButton = MakeButton("Match my monitor (" + monitorHz + " Hz)");
            matchMonitorButton.AutoSize = false;
            matchMonitorButton.Size = new Size(SideInner, 32);
            matchMonitorButton.Margin = new Padding(0, 10, 0, 0);
            matchMonitorButton.Visible = monitorHz > 0;
            matchMonitorButton.Click += delegate
            {
                fpsBox.Value = Math.Max(fpsBox.Minimum, Math.Min(fpsBox.Maximum, monitorHz));
                ApplyFps(monitorHz);
            };
            flow.Controls.Add(matchMonitorButton);
            fpsNote = SideNote();
            flow.Controls.Add(fpsNote);

            // Presets
            flow.Controls.Add(SideHeading("Presets", false));
            presetBox = new PresetList { Width = SideInner, Height = 152, Margin = new Padding(0, 0, 0, 0) };
            presetBox.SelectedIndexChanged += delegate { UpdatePresetNote(); };
            presetBox.DoubleClick += delegate { ApplySelectedPreset(); };
            presetBox.AccessibleName = "Presets";
            flow.Controls.Add(presetBox);
            presetNote = SideNote();
            flow.Controls.Add(presetNote);
            var presetButtons = SideButtons();
            var applyPreset = MakeButton("Apply");
            applyPreset.Click += delegate { ApplySelectedPreset(); };
            var savePreset = MakeButton("Save current as...");
            savePreset.Click += delegate { SavePresetAs(); };
            presetDeleteButton = MakeButton("Delete");
            presetDeleteButton.Click += delegate { DeletePreset(); };
            var importPreset = MakeButton("Import...");
            importPreset.Click += delegate { ImportPreset(); };
            var exportPreset = MakeButton("Export...");
            exportPreset.Click += delegate { ExportPreset(); };
            presetButtons.Controls.AddRange(new Control[] { applyPreset, savePreset, importPreset, exportPreset, presetDeleteButton });
            flow.Controls.Add(presetButtons);
            ReloadPresets(null);

            // Game file
            flow.Controls.Add(SideHeading("Game file", false));
            pathBox = new Label { AutoSize = true, MaximumSize = new Size(SideInner, 0), Tag = "muted", Margin = new Padding(0, 0, 0, 8) };
            flow.Controls.Add(pathBox);
            var fileButtons = SideButtons();
            var findButton = MakeButton("Find automatically");
            findButton.Click += delegate
            {
                if (!dirty || Confirm("Discard your unsaved changes?")) AutoFind(true);
            };
            var browse = MakeButton("Browse...");
            browse.Click += delegate { BrowseForFile(); };
            var openFolder = MakeButton("Open folder");
            openFolder.Click += delegate { OpenFolder(); };
            restoreButton = MakeButton("Restore backup...");
            restoreButton.Click += delegate { RestoreBackup(); };
            reloadButton = MakeButton("Reload");
            reloadButton.Click += delegate
            {
                if (!dirty || Confirm("Discard your unsaved changes and reload the file?")) LoadFile(filePath);
            };
            fileButtons.Controls.AddRange(new Control[] { findButton, browse, openFolder, reloadButton, restoreButton });
            flow.Controls.Add(fileButtons);
            readOnlyBox = new SwitchBox("Keep the file read-only");
            readOnlyBox.Checked = true;
            readOnlyBox.Margin = new Padding(0, 10, 0, 0);
            readOnlyBox.CheckedChanged += delegate { ApplyReadOnlyNow(); };
            flow.Controls.Add(readOnlyBox);

            // App options at the foot of the sidebar
            var foot = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(22, 8, 16, 14),
            };
            foot.Paint += delegate (object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, 22, 0, foot.Width - 16, 0);
            };
            autoUpdateBox = new SwitchBox("Install updates automatically");
            autoUpdateBox.Checked = settings.AutoUpdate;
            autoUpdateBox.CheckedChanged += delegate
            {
                settings.AutoUpdate = autoUpdateBox.Checked;
                settings.Save();
            };
            foot.Controls.Add(autoUpdateBox);
            var themeLine = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
            themeLine.Controls.Add(new Label { Text = "Theme", AutoSize = true, Margin = new Padding(0, 6, 10, 0) });
            themeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 96, Margin = new Padding(0, 2, 14, 0) };
            themeBox.Items.AddRange(new object[] { "Auto", "Light", "Dark" });
            themeBox.SelectedIndex = settings.Theme == "light" ? 1 : settings.Theme == "dark" ? 2 : 0;
            themeBox.SelectedIndexChanged += delegate { ChangeTheme(); };
            themeLine.Controls.Add(themeBox);
            versionLabel = new Label { Text = "Version " + Updater.Current, AutoSize = true, Tag = "muted", Margin = new Padding(0, 6, 0, 0) };
            themeLine.Controls.Add(versionLabel);
            foot.Controls.Add(themeLine);

            sidebar.Controls.Add(flow);
            sidebar.Controls.Add(foot);
            flow.BringToFront();
        }

        // Shows the game folder (the file inside is always Engine\Config\BaseDeviceProfiles.ini); full path in the tooltip.
        void ShowPath(string path)
        {
            string shown = path ?? "";
            try
            {
                string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(shown)));
                string[] parts = (root ?? shown).Split('\\');
                shown = parts.Length > 4 ? "...\\" + string.Join("\\", parts, parts.Length - 3, 3) : (root ?? shown);
            }
            catch { }
            pathBox.Text = shown;
            tips.SetToolTip(pathBox, path);
        }

        static Label SideHeading(string text, bool first)
        {
            return new Label { Text = text, AutoSize = true, Font = Fonts.Display(16f), Margin = new Padding(0, first ? 4 : 18, 0, 8) };
        }

        static Label SideNote()
        {
            return new Label { AutoSize = true, MaximumSize = new Size(SideInner, 0), Tag = "muted", Margin = new Padding(0, 6, 0, 0) };
        }

        static FlowLayoutPanel SideButtons()
        {
            return new FlowLayoutPanel { Width = SideInner + 8, AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 0), MaximumSize = new Size(SideInner + 8, 0) };
        }

        static Button MakeButton(string text)
        {
            return new Button
            {
                Text = text, AutoSize = true, MinimumSize = new Size(0, 30), Padding = new Padding(6, 0, 6, 0),
                Margin = new Padding(0, 0, 6, 6), Cursor = Cursors.Hand,
            };
        }

        RadioButton MakeTabButton(string text)
        {
            var rb = new RadioButton
            {
                Text = text, Appearance = Appearance.Button, AutoSize = true, Font = Fonts.Display(16f),
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, 22, 0), Padding = new Padding(0, 0, 0, 6),
                Cursor = Cursors.Hand,
            };
            rb.Paint += delegate (object s, PaintEventArgs e)
            {
                if (!rb.Checked) return;
                using (var b = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(b, 4, rb.Height - 3, rb.Width - 8, 3);
            };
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
            {
                if (rb == null) continue;
                rb.ForeColor = rb.Checked ? Theme.Text : Theme.Muted;
                rb.Invalidate();
            }
        }

        void BuildQuickPanel()
        {
            var hint = new Label
            {
                Text = "Click a row to switch it, then press Save. Off means ARK's normal value. ARK ignores a few engine lines, so check in game.",
                Dock = DockStyle.Top, AutoSize = false, Height = 22, Tag = "muted", Padding = new Padding(2, 0, 0, 0),
            };

            rowsPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false, FlowDirection = FlowDirection.TopDown, Padding = new Padding(0, 0, 0, 16) };
            bool first = true;
            foreach (ToggleSection section in QuickToggles.Sections)
            {
                var header = new SectionHeader(section.Title, section.Note, section.Pvp, Font);
                header.Tag = first;
                first = false;
                headers.Add(header);
                rowsPanel.Controls.Add(header);
                foreach (QuickToggle t in QuickToggles.All.Where(x => x.Section == section.Title))
                {
                    var row = new ToggleRow(t, Font);
                    row.Toggled += delegate (object s, EventArgs e) { ToggleQuick((ToggleRow)s); };
                    cards.Add(row);
                    rowsPanel.Controls.Add(row);
                }
            }
            rowsPanel.Resize += delegate { LayoutRows(); };

            quickPanel.Controls.Add(rowsPanel);
            quickPanel.Controls.Add(hint);
            rowsPanel.BringToFront();
        }

        void BuildAdvancedPanel()
        {
            var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 8), WrapContents = false };
            filters.Controls.Add(new Label { Text = "Show", AutoSize = true, Margin = new Padding(0, 7, 8, 0) });
            categoryBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(0, 2, 16, 0) };
            categoryBox.Items.Add(AllCategory);
            categoryBox.Items.AddRange(Describe.Categories);
            categoryBox.Items.Add(OffCategory);
            categoryBox.Items.Add(PvpCategory);
            categoryBox.SelectedIndex = 0;
            categoryBox.SelectedIndexChanged += delegate { ApplyFilter(); };
            filters.Controls.Add(categoryBox);
            filters.Controls.Add(new Label { Text = "Search", AutoSize = true, Margin = new Padding(0, 7, 8, 0) });
            searchBox = new TextBox { Width = 200, Margin = new Padding(0, 3, 16, 0) };
            searchBox.TextChanged += delegate { ApplyFilter(); };
            filters.Controls.Add(searchBox);
            var enableShown = MakeButton("Turn on shown");
            enableShown.Click += delegate { SetShownEnabled(true); };
            filters.Controls.Add(enableShown);
            var disableShown = MakeButton("Turn off shown");
            disableShown.Click += delegate { SetShownEnabled(false); };
            filters.Controls.Add(disableShown);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true, AllowUserToDeleteRows = true,
                AllowUserToResizeRows = false, RowHeadersWidth = 24, BorderStyle = BorderStyle.None,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2, EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing, ColumnHeadersHeight = 34,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            };
            grid.RowTemplate.Height = 26;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "On", HeaderText = "On", Width = 40 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", ReadOnly = true, Width = 115 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Key", HeaderText = "Setting", Width = 250 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "Value", Width = 180 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Pvp", HeaderText = "PvP", ReadOnly = true, Width = 44 });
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
            grid.CellPainting += delegate (object s, DataGridViewCellPaintingEventArgs e)
            {
                // Draw the On column as the app's switch instead of a stock checkbox.
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns["On"].Index) return;
                e.PaintBackground(e.ClipBounds, true);
                object v = e.Value;
                var state = v is bool && (bool)v ? CheckState.Checked : CheckState.Unchecked;
                if (grid.Rows[e.RowIndex].IsNewRow) { e.Handled = true; return; }
                var r = new Rectangle(e.CellBounds.X + (e.CellBounds.Width - 30) / 2, e.CellBounds.Y + (e.CellBounds.Height - 16) / 2, 30, 16);
                Theme.DrawSwitch(e.Graphics, r, state, true);
                e.Handled = true;
            };
            grid.CurrentCellChanged += delegate { ShowDetails(); };
            grid.DefaultValuesNeeded += delegate (object s, DataGridViewRowEventArgs e) { e.Row.Cells["On"].Value = true; };
            grid.UserDeletedRow += delegate { if (!loading) SetDirty(true); };

            detailsLabel = new Label { Dock = DockStyle.Bottom, AutoSize = false, Height = 62, Tag = "surface", Padding = new Padding(12, 8, 12, 6) };
            var hint = new Label
            {
                Text = "Untick a line to turn it off. Double-click a value to edit it. Add lines in the empty row at the bottom; select a line and press Delete to remove it.",
                Dock = DockStyle.Bottom, AutoSize = false, Height = 26, Tag = "muted", Padding = new Padding(2, 6, 0, 0),
            };

            advancedPanel.Controls.Add(grid);
            advancedPanel.Controls.Add(detailsLabel);
            advancedPanel.Controls.Add(hint);
            advancedPanel.Controls.Add(filters);
            grid.BringToFront();
            ShowDetails();
        }

        void LayoutRows()
        {
            if (rowsPanel == null || cards.Count == 0) return;
            int w = Math.Min(900, rowsPanel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2);
            if (w < 300) return;
            rowsPanel.SuspendLayout();
            foreach (var h in headers) h.LayoutFor(w, h.Tag is bool && (bool)h.Tag);
            foreach (var r in cards) r.LayoutFor(w);
            rowsPanel.ResumeLayout();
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
            StyleGrid();
            ShowTab(quickTabButton.Checked);
            UpdateGameState();
            ResumeLayout();
            Theme.TitleBar(this);
            Theme.Scrollbars(rowsPanel);
            Theme.Scrollbars(sidebarFlow);
            Theme.Scrollbars(grid);
            Invalidate(true);
        }

        void StyleGrid()
        {
            grid.BackgroundColor = Theme.Back;
            grid.GridColor = Theme.Border;
            grid.DefaultCellStyle.BackColor = Theme.Back;
            grid.DefaultCellStyle.ForeColor = Theme.Text;
            grid.DefaultCellStyle.SelectionBackColor = Theme.Selection;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.Back;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Surface;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Surface;
            grid.ColumnHeadersDefaultCellStyle.Font = Fonts.Display(12.5f);
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.RowHeadersDefaultCellStyle.BackColor = Theme.Back;
            grid.RowHeadersDefaultCellStyle.SelectionBackColor = Theme.Accent;
            grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.Columns["Category"].DefaultCellStyle.ForeColor = Theme.Muted;
            grid.Columns["Desc"].DefaultCellStyle.ForeColor = Theme.Muted;
            grid.Columns["Pvp"].DefaultCellStyle.ForeColor = Theme.Warn;
            grid.Columns["Pvp"].DefaultCellStyle.Font = Fonts.Display(12.5f);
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
            LayoutRows();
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

        void ToggleQuick(ToggleRow card)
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
            presetBox.Height = Math.Min(6, Math.Max(3, presetBox.Items.Count)) * presetBox.ItemHeight + 2;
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
                ShowPath(path);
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

            if (gameRunning && pendingSave)
            {
                statusPill.Set("Waiting for ARK to close", Theme.Accent);
                statusNote.Text = "Keep this window open. Your changes are written a few seconds after the game closes.";
            }
            else if (gameRunning)
            {
                statusPill.Set("ARK is running", Theme.Warn);
                statusNote.Text = "You can still make changes. They're written when the game closes.";
            }
            else if (profile == null)
            {
                statusPill.Set("Game file not found", Theme.Warn);
                statusNote.Text = "Use Find automatically or Browse in the sidebar to pick BaseDeviceProfiles.ini.";
            }
            else
            {
                statusPill.Set("ARK is closed", Theme.Good);
                statusNote.Text = "Changes are written when you press Save.";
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
