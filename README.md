# ARK Profile Editor

A small Windows app for switching **ARK: Survival Evolved** graphics tweaks on and off without hand-editing `BaseDeviceProfiles.ini`.

![Quick toggles](docs/screenshot-quick.png)

## What it does

- **Finds the game file for you.** Checks your Steam libraries, then Epic Games, then common install folders on every drive.
- **Quick toggles.** Each tile groups related settings and explains them in ARK terms: remove fog, fullbright caves and nights, no shadows, flat "farm" textures, no smoke or explosions, no glare or blur, long view distance, damage numbers, and more.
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
- **Update notice.** Shows a link when a newer release is out.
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

## Privacy

On start, the app asks GitHub's public API whether a newer release exists. Nothing about you or your settings is sent.

Settings, presets and the last-saved copy of the game file stay in `%APPDATA%\ArkProfileEditor`.

## Build from source

You need Windows with .NET Framework 4.x, which is already installed on Windows 10 and 11. No SDK or Visual Studio is needed.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1               # builds bin\ARK Profile Editor.exe
powershell -ExecutionPolicy Bypass -File build.ps1 -CopyToDesktop
powershell -ExecutionPolicy Bypass -File tools\test.ps1          # self-test + integration test on throwaway copies
```

`tools\test.ps1` never touches your real game file. It works on temp copies, with app data redirected through `ARKPE_APPDATA`.

Test switches:

| Command | What it does |
| --- | --- |
| `--selftest in.ini out.ini` | Round-trips the parser and the preset format. |
| `--autotest copy.ini log.txt` | Drives the window logic off-screen: toggles, queued save, auto-save on game exit, reset detection, presets and theme switching. |
| `--find out.txt` | Writes the auto-detected path, its source, the monitor refresh rate and the launch target. |
| `--screenshot out.png [quick\|advanced] [light\|dark]` | Renders the window off-screen to a PNG. |

### Source layout

| File | What it holds |
| --- | --- |
| `src/MainForm.cs` | The window, saving, auto-save, reset detection, presets and backups |
| `src/QuickToggles.cs` | The quick-toggle tiles and their settings |
| `src/Describe.cs` | The ARK descriptions, categories and PvP flags |
| `src/Presets.cs` | Built-in presets, and reading and writing `.arkpreset` files |
| `src/GameLocator.cs` | Steam and Epic detection, launching, and the monitor refresh rate |
| `src/Theme.cs` | Light and dark palette |
| `src/ProfileFile.cs` | Reads and writes the ini |
| `src/UpdateChecker.cs` | The GitHub release check |
| `src/AppSettings.cs` | Settings and app-data paths |
| `tools/make-icon.ps1` | Generates `app.ico` |

## Disclaimer

This is a fan-made tool. It is not affiliated with or endorsed by Studio Wildcard. ARK: Survival Evolved is a trademark of its owners. It is supported only for ARK: Survival Evolved (ASE), not ARK: Survival Ascended.

## License

[MIT](LICENSE)
