# ARK Profile Editor

A Windows app for switching **ARK: Survival Evolved** graphics tweaks on and off without hand-editing `BaseDeviceProfiles.ini`.

![Quick toggles](docs/screenshot-quick-dark.png)

## What it does

- **Finds the game file for you.** Checks your Steam libraries, then Epic Games, then common install folders on every drive.
- **Quick toggles.** Each row switches a group of related settings and explains it in ARK terms.
  - Rows are grouped into **Visibility**, **Performance** and **Extras**.
  - Visibility holds the four PvP-sensitive tweaks: fog, fullbright, shadows and smoke. It carries the warning once.
  - A half-filled switch means **partly on**: your file has only some of that row's lines.
- **Presets.**
  - Built-in presets: **Vanilla look**, **PvP-safe performance** and **Everything on (max FPS)**.
  - Save your own, then export or import them as `.arkpreset` files.
  - **Import** also accepts a pasted config or a full `BaseDeviceProfiles.ini`.
- **Edit while you play.** While ARK is running, press **Save** and the changes are written a few seconds after the game closes. **Launch ARK** starts the game through Steam or Epic.
- **Spots when your tweaks are lost.** Steam's *Verify integrity of game files* and game updates can overwrite the file. When that happens, a banner offers to put your tweaks back in one click.
- **FPS cap.** Set a cap, or press **Match my monitor** to use your monitor's refresh rate.
- **All settings.** Every `+CVars=` line in a table: on/off switch, editable setting and value, category, plain description and PvP flag. Filter, search, add or remove lines.
- **ARK menu look.** Styled after ARK's inventory and crafting screens, matching Tek Crafter, ARK Hub and ExoDex.
- **Updates itself** from signed GitHub releases (see below).
- **Safe editing.**
  - Every save backs up the old file first to `Documents\ARK Profile Editor Backups`.
  - **Restore backup...** puts any backup back.
  - The file can be kept read-only so ARK doesn't reset it.

Turning a setting off comments its line out with `;`, so ARK falls back to its normal value. Everything outside the `[Windows DeviceProfile]` section is left exactly as it was.

![All settings](docs/screenshot-advanced.png)

## Download

Get `ARK-Profile-Editor.exe` from the [latest release](../../releases/latest) and run it. There's no installer.

It uses Microsoft Edge WebView2, which comes with Windows 11 and current Windows 10.

The exe isn't code-signed by Microsoft, so SmartScreen may show "Windows protected your PC" on the first run. Click **More info**, then **Run anyway**.

Keep the exe in a folder you can write to, such as your Desktop or Downloads, so it can update itself.

If you're on version 1.x, nothing to do: it updates itself to 2.x, and your settings and presets carry over.

## A note on PvP

Settings that change what you can see, such as fog, lighting, smoke and shadows, are marked in amber. Studio Wildcard has treated some of these tweaks as exploits on official servers. Using them there is at your own risk. The **PvP-safe performance** preset leaves all of them off.

The descriptions say what each setting is designed to do. ARK ignores some engine lines, so check the effect in game.

## Updates and privacy

On start, the app asks GitHub's public API whether a newer release exists. Nothing about you or your settings is sent.

Every release exe is signed with a private key that never leaves the developer's PC. The app holds only the public key (`src-tauri/src/update_key.xml`). It installs a download only if:
- the signature verifies, and
- the file version matches the release.

So a tampered or swapped download is refused, even one served from the real GitHub release page.

Settings, presets and the last-saved copy of the game file stay in `%APPDATA%\ArkProfileEditor`.

## Build from source

You need Windows 10 or 11, [Rust](https://rustup.rs) with the MSVC toolchain, and Node.js 20+.

```powershell
npm install
npx tauri build --no-bundle                                    # src-tauri\target\release\ark-profile-editor.exe
powershell -ExecutionPolicy Bypass -File tools\test.ps1         # build + cargo test + command-line checks
powershell -ExecutionPolicy Bypass -File tools\screenshots.ps1  # README screenshots via headless Edge
npm run dev                                                     # the window in a browser, against dev/fixture.json
```

The browser preview takes URL switches: `?theme=dark|light`, `?running=1`, `?reset=1`, `?update=1` and `?tab=all`.

`docs/ARCHITECTURE.md` describes:
- how the Rust side (`src-tauri/`) and the TypeScript window (`src/`) talk to each other;
- the compatibility rules with v1.x;
- the test-only command-line modes.

The old WinForms app (v1.x) is kept in `legacy-winforms/` for reference.

### Releasing

```powershell
powershell -ExecutionPolicy Bypass -File tools\new-signing-key.ps1   # once; keeps the private key outside the repo
# bump the version in package.json, src-tauri/Cargo.toml and src-tauri/tauri.conf.json, commit, then:
powershell -ExecutionPolicy Bypass -File tools\release.ps1 -Version 2.0.0 -NotesFile notes.md
```

The private key lives at `%USERPROFILE%\.ark-profile-editor\signing-key.xml`. Back it up and never commit it. Without it, future releases can't update existing installs automatically.

## Disclaimer

This is a fan-made tool. It is not affiliated with or endorsed by Studio Wildcard. ARK: Survival Evolved is a trademark of its owners. It is supported only for ARK: Survival Evolved (ASE), not ARK: Survival Ascended.

## License

[MIT](LICENSE).

The fonts are [Barlow and Barlow Condensed](https://github.com/jpt/barlow) by The Barlow Project Authors, under the [SIL Open Font License 1.1](assets/fonts/OFL.txt).
