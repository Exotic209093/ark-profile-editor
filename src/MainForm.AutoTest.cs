using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    // --autotest <copy.ini> <log.txt>: drives the real form logic off-screen against a throwaway copy of the game file.
    // Run with ARKPE_APPDATA pointing at a temp folder so settings, presets, snapshot and backups stay isolated.
    public partial class MainForm
    {
        string autoTestIni, autoTestLog;
        readonly List<string> results = new List<string>();
        bool allPassed = true;
        public int AutoTestExitCode = 1;

        public void PrepareAutoTest(string ini, string log)
        {
            testMode = true;
            autoTestIni = ini;
            autoTestLog = log;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-5000, -5000);
            ShowInTaskbar = false;
            Shown += delegate
            {
                try { RunAutoTest(); }
                catch (Exception ex) { Check("no exception (" + ex.GetType().Name + ": " + ex.Message + ")", false); }
                File.WriteAllLines(autoTestLog, results);
                AutoTestExitCode = allPassed ? 0 : 1;
                dirty = false;
                pendingSave = false;
                Close();
            };
        }

        void Check(string name, bool ok)
        {
            results.Add((ok ? "PASS " : "FAIL ") + name);
            if (!ok) allPassed = false;
        }

        ToggleCard Card(string title)
        {
            return cards.First(c => c.Toggle.Title == title);
        }

        string FileText()
        {
            return File.ReadAllText(autoTestIni);
        }

        void RunAutoTest()
        {
            bool fakeRunning = false;
            GameProbe = () => fakeRunning;

            LoadFile(autoTestIni);
            Check("loads settings", grid.Rows.Count > 100);
            Check("snapshot seeded on first load", File.Exists(Paths.SnapshotFile));
            Check("no reset banner on first load", !bannerShown);

            // Quick toggle: fog tile goes partial -> on
            ToggleCard fog = Card("Remove fog and haze");
            CheckState before = fog.State;
            ToggleQuick(fog);
            Check("fog tile turns fully on (was " + before + ")", fog.State == CheckState.Checked && dirty);

            // Save while the game runs is queued, not written
            fakeRunning = true;
            string original = FileText();
            bool savedNow = SaveFile();
            Check("save while ARK runs is queued", !savedNow && pendingSave && FileText() == original);
            UpdateGameState();
            Check("save button says it will save on close", saveButton.Text == "Saves when ARK closes" && !saveButton.Enabled);

            // Game closes -> auto-save after the delay
            fakeRunning = false;
            UpdateGameState();
            Check("waits before auto-saving", pendingSave && FileText() == original);
            Thread.Sleep((AutoSaveDelaySeconds + 1) * 1000);
            UpdateGameState();
            string saved = FileText();
            Check("auto-saved after ARK closed", !pendingSave && !dirty && saved.Contains("+CVars=ShowFlag.Fog=0") && !saved.Contains("+CVars=ShowFlag.Fog=1"));
            Check("auto-save kept read-only", new FileInfo(autoTestIni).IsReadOnly == readOnlyBox.Checked);
            Check("snapshot matches saved file", File.ReadAllBytes(Paths.SnapshotFile).SequenceEqual(File.ReadAllBytes(autoTestIni)));

            // Reset detection: simulate Steam verify overwriting the file
            ClearReadOnly(autoTestIni);
            File.WriteAllText(autoTestIni, original);
            CheckForReset();
            Check("reset banner appears after outside change", bannerShown);
            PutTweaksBack();
            Check("put tweaks back restores saved file", FileText() == saved && !bannerShown);

            // Keep current file dismisses the banner and accepts the change
            ClearReadOnly(autoTestIni);
            File.WriteAllText(autoTestIni, original);
            CheckForReset();
            KeepCurrentFile();
            CheckForReset();
            Check("keep current file accepts the change", !bannerShown && FileText() == original);

            // Presets
            SelectPreset(Preset.Vanilla);
            ApplySelectedPreset();
            bool vanillaOk = grid.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow)
                .All(r => Convert.ToString(r.Cells["Category"].Value) == "FPS" || !IsOn(r));
            Check("vanilla preset turns off everything except FPS", vanillaOk && cards.All(c => c.State == CheckState.Unchecked));

            Directory.CreateDirectory(Paths.PresetDir);
            PresetStore.Write(PresetStore.PathFor("Test vanilla"), "Test vanilla", GatherEntries());
            ReloadPresets("Test vanilla");
            Check("user preset saved and listed", presetBox.SelectedItem is Preset && ((Preset)presetBox.SelectedItem).Name == "Test vanilla");

            SelectPreset(Preset.Max);
            ApplySelectedPreset();
            Check("max preset turns every tile on", cards.All(c => c.State == CheckState.Checked));

            SelectPreset(Preset.PvpSafe);
            ApplySelectedPreset();
            bool safeOk = cards.All(c => c.State == (c.Toggle.PvpWarning ? CheckState.Unchecked : CheckState.Checked))
                && grid.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow)
                    .All(r => !Describe.IsPvpSensitive(Convert.ToString(r.Cells["Key"].Value)) || !IsOn(r));
            Check("PvP-safe preset turns off every PvP-flagged line", safeOk);

            ReloadPresets("Test vanilla");
            ApplySelectedPreset();
            Check("user preset applies back", cards.All(c => c.State == CheckState.Unchecked));

            // Save writes the preset result and updates the snapshot
            bool savedPreset = SaveFile();
            Check("save after preset", savedPreset && !FileText().Contains("\n+CVars=ShowFlag.Fog=0"));

            // Import a pasted config (.txt with several sections) as a preset
            string txt = Path.Combine(Paths.AppDir, "pasted farm.txt");
            File.WriteAllText(txt, original);
            Preset imported = PresetStore.Import(txt);
            Check("import reads only the Windows section", imported.Entries.Count == GatherEntries().Count);

            // Theme switching
            Theme.Set("dark");
            ApplyTheme();
            bool darkOk = BackColor == Theme.Back && grid.DefaultCellStyle.BackColor == Theme.Surface && cards[0].BackColor == Theme.Surface;
            Theme.Set("light");
            ApplyTheme();
            Check("theme switches dark and back to light", darkOk && BackColor == Theme.Back);

            GameProbe = null;
        }

        void SelectPreset(string kind)
        {
            for (int i = 0; i < presetBox.Items.Count; i++)
                if (((Preset)presetBox.Items[i]).Kind == kind) { presetBox.SelectedIndex = i; return; }
        }
    }
}
