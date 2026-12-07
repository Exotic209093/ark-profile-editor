# ARK Profile Editor

A small Windows app for switching **ARK: Survival Evolved** graphics tweaks on and off without hand-editing `BaseDeviceProfiles.ini`.

![Quick toggles](docs/screenshot-quick.png)

## What it does

- **Finds the game file for you.** Checks your Steam libraries, then Epic Games, then common install folders on every drive.
- **Quick toggles.** Each tile groups related settings and explains them in ARK terms: remove fog, fullbright caves and nights, no shadows, flat "farm" textures, no smoke or explosions, no glare or blur, long view distance, damage numbers, and more.
- **FPS cap.** Set a cap, or press **Match my monitor** to use your monitor's refresh rate. All the frame-rate lines are updated together.
- **All settings (advanced).** Every `+CVars=` line in a table with an on/off tick, an editable value, a category, a plain description, and a PvP flag. You can filter, search and add your own lines.
- **Safe editing.**
  - Saving is blocked while ARK is running.
  - Every save backs up the old file first to `Documents\ARK Profile Editor Backups`.
  - **Restore backup...** puts any backup back.
  - The file can be kept read-only so ARK doesn't reset it.

Turning a setting off comments its line out with `;`, so ARK falls back to its normal value. Everything outside the `[Windows DeviceProfile]` section is left exactly as it was.

![All settings](docs/screenshot-advanced.png)

## Download

Get `ARK-Profile-Editor.exe` from the [latest release](../../releases/latest) and run it. Nothing needs installing: it uses the .NET Framework 4.x built into Windows 10 and 11.

The exe isn't code-signed, so Windows SmartScreen may show "Windows protected your PC". Click **More info**, then **Run anyway**. If you'd rather not, you can build it yourself (below).

## How to use

1. Close ARK.
2. Open the app. It loads the game file automatically.
3. Click tiles on **Quick toggles**, or edit lines under **All settings**.
4. Press **Save**, then start ARK.

If saving fails with an access error, right-click the app and choose **Run as administrator**.

## A note on PvP

Settings that change what you can see, such as fog, lighting, smoke and shadows, are marked with an orange PvP warning. Studio Wildcard has treated some of these tweaks as exploits on official servers. Using them there is at your own risk.

The descriptions say what each setting is designed to do. ARK ignores some engine lines, so check the effect in game.

## Build from source

You need Windows with .NET Framework 4.x, which is already installed on Windows 10 and 11. No SDK or Visual Studio is needed.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1               # builds bin\ARK Profile Editor.exe
powershell -ExecutionPolicy Bypass -File build.ps1 -CopyToDesktop
```

Test switches:

| Command | What it does |
| --- | --- |
| `"ARK Profile Editor.exe" --selftest in.ini out.ini` | Round-trips a profile through the parser. Exit code 0 means pass. |
| `"ARK Profile Editor.exe" --find out.txt` | Writes the auto-detected path, its source and your monitor's refresh rate. |
| `"ARK Profile Editor.exe" --screenshot out.png [quick\|advanced]` | Renders the window off-screen to a PNG. |

### Source layout

| File | What it holds |
| --- | --- |
| `src/MainForm.cs` | The window, saving and backups |
| `src/QuickToggles.cs` | The quick-toggle tiles and their settings |
| `src/Describe.cs` | The ARK descriptions, categories and PvP flags |
| `src/GameLocator.cs` | Steam and Epic detection, and the monitor refresh rate |
| `src/ProfileFile.cs` | Reads and writes the ini |
| `tools/make-icon.ps1` | Generates `app.ico` |

## Disclaimer

This is a fan-made tool. It is not affiliated with or endorsed by Studio Wildcard. ARK: Survival Evolved is a trademark of its owners. It is supported only for ARK: Survival Evolved (ASE), not ARK: Survival Ascended.

## License

[MIT](LICENSE)
