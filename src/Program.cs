// ARK Profile Editor - edits the [Windows DeviceProfile] CVars in ARK: Survival Evolved's BaseDeviceProfiles.ini.
// Unticking a setting comments the line out with ';' so the game falls back to its default.
// Build: powershell -File build.ps1 (uses the .NET Framework csc.exe that ships with Windows). Version: src\Version.cs.
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // --selftest <in.ini> <out.ini>: parser and preset round-trip checks, exit code 0 = pass.
            if (args.Length == 3 && args[0] == "--selftest")
                return SelfTest.Run(args[1], args[2]);

            // --find <out.txt>: write "path|source|refreshHz|launchTarget" for the auto-detection check.
            if (args.Length == 2 && args[0] == "--find")
            {
                string source;
                string path = GameLocator.Find(out source);
                File.WriteAllText(args[1], (path ?? "") + "|" + (source ?? "") + "|" + Display.RefreshRate()
                    + "|" + (path != null ? GameLocator.LaunchTarget(path) : ""));
                return path != null ? 0 : 1;
            }

            // --verify <file> <file.sig>: exit 0 when the signature matches the built-in release key.
            if (args.Length == 3 && args[0] == "--verify")
                return Updater.VerifySignature(File.ReadAllBytes(args[1]), File.ReadAllBytes(args[2])) ? 0 : 1;

            // --apply-update <new.exe> <new.exe.sig> <target.exe>: verify and swap without downloading (test hook).
            if (args.Length == 4 && args[0] == "--apply-update")
            {
                try
                {
                    Updater.Install(File.ReadAllBytes(args[1]), File.ReadAllBytes(args[2]), null, args[3]);
                    return 0;
                }
                catch { return 1; }
            }

            // --update-now <log.txt>: check GitHub and update this exe in place, no window. 0 = updated, 2 = up to date.
            if (args.Length == 2 && args[0] == "--update-now")
            {
                try
                {
                    ReleaseInfo r = Updater.FetchLatest();
                    if (r == null || r.Version <= Updater.Current)
                    {
                        File.WriteAllText(args[1], "up to date (" + Updater.Current + ")");
                        return 2;
                    }
                    Updater.DownloadAndInstall(r, Application.ExecutablePath);
                    File.WriteAllText(args[1], "updated " + Updater.Current + " -> " + r.Version);
                    return 0;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1], "failed: " + ex.Message);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // --autotest <copy.ini> <log.txt>: integration test of the window logic (see MainForm.AutoTest.cs).
            if (args.Length == 3 && args[0] == "--autotest")
            {
                var test = new MainForm("light");
                test.PrepareAutoTest(args[1], args[2]);
                Application.Run(test);
                return test.AutoTestExitCode;
            }

            // --screenshot <out.png> [quick|advanced] [light|dark]: render off-screen without taking focus, save, exit.
            bool shot = args.Length >= 2 && args[0] == "--screenshot";
            var form = new MainForm(shot && args.Length >= 4 ? args[3] : null);
            if (shot) form.PrepareScreenshot(args[1], args.Length >= 3 ? args[2] : null);

            // --updated-to <version>: passed by the previous exe after a self-update.
            Version updated;
            if (args.Length == 2 && args[0] == "--updated-to" && Version.TryParse(args[1], out updated))
                form.UpdatedTo = updated.ToString();

            Application.Run(form);
            return 0;
        }
    }

    static class SelfTest
    {
        public static int Run(string input, string output)
        {
            var pf = ProfileFile.Load(input);
            var entries = pf.ReadCVars();
            pf.WriteCVars(entries);
            pf.Save(output);
            bool same = File.ReadAllBytes(input).SequenceEqual(File.ReadAllBytes(output));

            // Preset round-trip keeps every line, value and on/off state.
            string presetPath = output + PresetStore.Extension;
            entries[0].Enabled = false;
            PresetStore.Write(presetPath, "Self test", entries);
            Preset back = PresetStore.Read(presetPath);
            bool presetOk = back.Name == "Self test" && back.Entries.Count == entries.Count
                && back.Entries.Zip(entries, (a, b) => a.Key == b.Key && a.Value == b.Value && a.Enabled == b.Enabled).All(x => x);
            File.Delete(presetPath);

            // Toggle one off and edit a value, then check the file parses back.
            entries[1].Value = "999";
            pf.WriteCVars(entries);
            var again = pf.ReadCVars();
            bool toggled = again.Count == entries.Count && !again[0].Enabled && again[1].Value == "999";

            // A garbage signature must never verify.
            bool sigRejects = !Updater.VerifySignature(new byte[] { 1, 2, 3 }, System.Text.Encoding.ASCII.GetBytes("AAAA"));

            Theme.Set("dark");
            Theme.Set("light");
            bool togglesKnown = QuickToggles.All.All(t => t.Settings.Count > 0);
            return same && presetOk && toggled && sigRejects && togglesKnown ? 0 : 1;
        }
    }
}
