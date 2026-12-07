# ARK Profile Editor

A small Windows app for switching **ARK: Survival Evolved** graphics tweaks on and off without hand-editing `BaseDeviceProfiles.ini`.

![Quick toggles](docs/screenshot-quick.png)

## What it does

- **Finds the game file for you.** Checks your Steam libraries, then Epic Games, then common install folders on every drive.
- **Quick toggles.** Each row switches a group of related settings and explains it in ARK terms.
  - Rows are grouped into **Visibility**, **Performance** and **Extras**.
  - Visibility holds the four PvP-sensitive tweaks: fog, fullbright, shadows and smoke. It carries the warning once.
  - A half-filled switch means **partly on**: your file has only some of that row's lines.
- **Presets.**
  - Switch between whole setups in one click.
  - Built-in presets: **Vanilla look**, **PvP-safe performance** and **Everything on (max FPS)**.
  - Save your own, such as "PvP" or "Farming".
  - Export them as `.arkpreset` files to share. **Import** also accepts a pasted config or a full `BaseDeviceProfiles.ini`.
- **Edit while you play.** While ARK is running, press **Save** and the changes are written automatically a few seconds after the game closes. **Launch ARK** starts the game through Steam or Epic.
- **Spots when your tweaks are lost.** Steam's *Verify integrity of game files* and game updates can overwrite the file. When that happens, a banner offers to put your tweaks back in one click.
- **FPS cap.** Set a cap, or press **Match my monitor** to use your monitor's refresh rate. All the frame-rate lines are updated together.
- **All settings (advanced).** Every `+CVars=` line in a table with an on/off tick, an editable value, a category, a plain description, and a PvP flag. You can filter, search and add your own lines.
- **Light and dark theme.** Follows Windows by default, or pick one.
- **Updates itself.** When a new release is out, the app downloads it, checks its signature, swaps itself and restarts.
  - If you have unsaved changes, it waits until they are saved.
  - Untick **Install updates automatically** to get a one-click **Update now** bar instead.
- **Safe editing.**
  - Every save backs up the old file first to `Documents\ARK Profile Editor Backups`.
  - **Restore backup...** puts any backup back.
  - The file can be kept read-only so ARK doesn't reset it.

Turning a setting off comments its line out with `;`, so ARK falls back to its normal value. Everything outside the `[Windows DeviceProfile]` section is left exactly as it was.

![All settings, dark theme](docs/screenshot-advanced.png)

## Download

Get `ARK-Profile-Editor.exe` from the [latest release](../../releases/latest) and run it. Nothing needs installing: it uses the .NET Framework 4.x built into Windows 10 and 11.

The exe isn't code-signed, so Windows SmartScreen may show "Windows protected your PC". Click **More info**, then **Run anyway**. If you'd rather not, you can build it yourself (below).

## How to use

1. Open the app. It loads the game file automatically.
2. Pick a preset, click tiles on **Quick toggles**, or edit lines under **All settings**.
3. Press **Save**. If ARK is open, the changes are written when it closes.
4. Start ARK, or press **Launch ARK**.

If saving fails with an access error, right-click the app and choose **Run as administrator**.

## A note on PvP

Settings that change what you can see, such as fog, lighting, smoke and shadows, are marked with an orange PvP warning. Studio Wildcard has treated some of these tweaks as exploits on official servers. Using them there is at your own risk. The **PvP-safe performance** preset leaves all of them off.

The descriptions say what each setting is designed to do. ARK ignores some engine lines, so check the effect in game.

## Updates and privacy

On start, the app asks GitHub's public API whether a newer release exists. Nothing about you or your settings is sent.

Every release exe is signed with a private key that never leaves the developer's PC. The app holds only the public key (`src/UpdateKey.cs`). It installs a download only if:
- the signature verifies, and
- the file version matches the release.

So a tampered or swapped download is refused, even one served from the real GitHub release page.

Updating replaces the exe in the folder you run it from, so that folder must be writable. Your desktop or Downloads folder works; `Program Files` does not. If it can't update in place, the bar offers the download page instead.

Settings, presets and the last-saved copy of the game file stay in `%APPDATA%\ArkProfileEditor`.

## Build from source

You need Windows with .NET Framework 4.x, which is already installed on Windows 10 and 11. No SDK or Visual Studio is needed.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1               # builds bin\ARK Profile Editor.exe
powershell -ExecutionPolicy Bypass -File build.ps1 -CopyToDesktop
powershell -ExecutionPolicy Bypass -File tools\test.ps1          # self-test + integration test on throwaway copies
powershell -ExecutionPolicy Bypass -File tools\screenshots.ps1   # re-render the README screenshots off-screen
```

`tools\test.ps1` never touches your real game file. It works on temp copies, with app data redirected through `ARKPE_APPDATA`. The update-signature tests run only where the signing key exists.

### Releasing

```powershell
powershell -ExecutionPolicy Bypass -File tools\new-signing-key.ps1   # once: creates the key outside the repo, writes src\UpdateKey.cs
# bump src\Version.cs, commit, then:
powershell -ExecutionPolicy Bypass -File tools\release.ps1 -Version 1.3.0 -NotesFile notes.md
```

`release.ps1` does the following:
1. Builds and runs the tests.
2. Signs the exe as `ARK-Profile-Editor.exe.sig`.
3. Pushes.
4. Publishes the GitHub release with both files. Self-update needs both.

The private key lives at `%USERPROFILE%\.ark-profile-editor\signing-key.xml`. Back it up and never commit it. Without it, future releases can't update existing installs automatically.

Test switches:

| Command | What it does |
| --- | --- |
| `--selftest in.ini out.ini` | Round-trips the parser and the preset format. |
| `--autotest copy.ini log.txt` | Drives the window logic off-screen: toggles, queued save, auto-save on game exit, reset detection, presets and theme switching. |
| `--find out.txt` | Writes the auto-detected path, its source, the monitor refresh rate and the launch target. |
| `--verify file file.sig` | Exit code 0 if the signature matches the built-in release key. |
| `--apply-update new.exe new.exe.sig target.exe` | Verifies, then swaps `target.exe` (test hook, no download). |
| `--update-now log.txt` | Checks GitHub and updates this exe in place, with no window. |
| `--screenshot out.png [quick\|advanced] [light\|dark]` | Renders the window off-screen to a PNG. |

### Source layout

| File | What it holds |
| --- | --- |
| `src/MainForm.cs` | The window, saving, auto-save, reset detection, presets and backups |
| `src/QuickToggles.cs` | The quick toggles, their sections and their settings |
| `src/Controls.cs` | The custom-drawn row, switch, section header, status pill and preset list |
| `src/Fonts.cs` | Loads the embedded display font |
| `src/Describe.cs` | The ARK descriptions, categories and PvP flags |
| `src/Presets.cs` | Built-in presets, and reading and writing `.arkpreset` files |
| `src/GameLocator.cs` | Steam and Epic detection, launching, and the monitor refresh rate |
| `src/Theme.cs` | Light and dark palette |
| `src/ProfileFile.cs` | Reads and writes the ini |
| `src/Updater.cs` | The release check, download, signature check and exe swap |
| `src/UpdateKey.cs` | The public half of the release signing key |
| `src/Version.cs` | The app version |
| `src/AppSettings.cs` | Settings and app-data paths |
| `tools/make-icon.ps1` | Generates `app.ico` |

## Disclaimer

This is a fan-made tool. It is not affiliated with or endorsed by Studio Wildcard. ARK: Survival Evolved is a trademark of its owners. It is supported only for ARK: Survival Evolved (ASE), not ARK: Survival Ascended.

## License

[MIT](LICENSE).

The embedded display font is [Barlow Condensed](https://github.com/jpt/barlow) by The Barlow Project Authors, under the [SIL Open Font License 1.1](assets/fonts/OFL.txt).
