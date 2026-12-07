# Architecture (v2, Tauri)

- **`src-tauri/`** (Rust) does all file, OS and network work.
- **`src/`** (TypeScript + CSS, built by Vite) holds the window and all editing logic: toggle states, presets, FPS cap.
- The two sides talk only through the commands and events below. Every command returns `Result<T, String>`. Errors are plain sentences for the user. A permission failure starts with `ACCESS_DENIED: `.

The WinForms app (v1.x) is kept in `legacy-winforms/` for reference only.

## Compatibility with v1.x (must not change)

- **App data:** `%APPDATA%\ArkProfileEditor`.
  - `settings.txt` holds `key=value` lines: `path`, `lastSavedPath`, `theme` (`auto|light|dark`), `autoUpdate` (`true|false`). A legacy file may hold only a bare path on its first line.
  - `presets\*.arkpreset`.
  - `last-saved.ini` is the snapshot used for reset detection.
- **Backups:** `Documents\ARK Profile Editor Backups`.
  - `original-BaseDeviceProfiles.ini` is never pruned.
  - `BaseDeviceProfiles-yyyyMMdd-HHmmss.ini` files are pruned to the newest 30.
- **`ARKPE_APPDATA`:** when set, it replaces both folders. Backups then go to `<ARKPE_APPDATA>\backups`.
- **Ini editing:**
  - Only `+CVars=` lines inside `[Windows DeviceProfile]` are rewritten. A leading `;` means the line is turned off.
  - Everything else is kept byte-for-byte: BOM, line endings, other sections, and the trailing newline state.
  - Loading and saving unchanged entries must give a byte-identical file.
- **`.arkpreset` format:**
  - Header lines `; ARK Profile Editor preset`, `; Name: <name>` and `; Lines starting with ; are turned off.`
  - Then one CVar line per entry, written as UTF-8 without a BOM.
- **Self-update:**
  - The GitHub release must carry `ARK-Profile-Editor.exe` and `ARK-Profile-Editor.exe.sig`. The `.sig` is base64 of an RSA PKCS#1 v1.5 SHA-256 signature, made by `tools/sign.ps1`.
  - The public key is the XML in `src-tauri/src/update_key.xml`, the same key v1.x carries.
  - The exe's Windows FileVersion must equal the release tag, because v1.x checks it before installing.
  - The swap renames the running exe to `<exe>.old`, then moves the download in. Leftover `.old` and `.new` files are removed on start.
  - After an update, the new exe is started with `--updated-to X.Y.Z`.
- **Command-line modes** (no window; exit code is the result):
  - `--selftest in.ini out.ini`
  - `--verify file sig`
  - `--apply-update new.exe sig target.exe`
  - `--update-now log.txt` (0 = updated, 2 = up to date, 1 = failed)
  - `--find out.txt`, which writes `path|source|hz|launchTarget`
  - `--dump-fixture in.ini out.json`, which writes `{appInfo, catalog, profile, presets}` for the browser preview (`dev/fixture.json`). It is read-only and touches no app data.

## Testing

- **`tools/test.ps1`:**
  - the release build;
  - `cargo test`;
  - the FileVersion check;
  - the `--selftest` round trip on a copy of the real profile;
  - a real HTTPS update check, run on a copy of the exe;
  - the signature, tamper and swap checks.
- **`tools/smoke.ps1`:** runs the real window. It uses a separate build (`tools/smoke.conf.json`) that opens off-screen, unfocused and off the taskbar. App data and the game file are swapped for temp copies. `tools/smoke.mjs` drives it over WebView2's DevTools port and checks rendering, clicks, IPC commands and a save.
- **`tools/screenshots.ps1`:** renders the browser preview in headless Edge.

None of these open a visible window or take focus, so they are safe while ARK is running.
- **HTTPS:** `ureq` must be configured for native-tls with `RootCerts::PlatformVerifier`, which uses the Windows certificate store. Its default provider is rustls, which isn't compiled in, and the first request would panic.

## Types (camelCase JSON)

```ts
type Entry = { enabled: boolean; key: string; value: string; hasEquals: boolean;
               category: string; description: string; pvp: boolean };
type Profile = { path: string; displayPath: string; entries: Entry[]; readOnly: boolean;
                 resetDetected: boolean; found: string | null };   // found = "Steam" | "Epic Games" | "folder search" | null
type Toggle = { title: string; description: string; section: string; pvp: boolean; settings: [string, string][] };
type Section = { title: string; note: string | null; pvp: boolean };
type Catalog = { sections: Section[]; toggles: Toggle[]; categories: string[] };
type Preset = { name: string; kind: "vanilla" | "safe" | "max" | "user"; description: string; entries: Entry[] };
type AppInfo = { version: string; monitorHz: number; theme: "auto" | "light" | "dark"; autoUpdate: boolean;
                 updatedTo: string | null };
type Release = { version: string; pageUrl: string };
type KeyInfo = { category: string; description: string; pvp: boolean };
```

## Commands

| Command | Args | Returns | Notes |
| --- | --- | --- | --- |
| `app_info` | | `AppInfo` | |
| `catalog` | | `Catalog` | |
| `describe_key` | `key` | `KeyInfo` | For lines the user types |
| `initial_profile` | | `Profile \| null` | Uses the saved path if it exists, otherwise auto-detect. Then: ensure the original backup, seed the snapshot if missing, check for a reset |
| `find_profile` | | `Profile \| null` | Auto-detect only |
| `load_profile` | `path` | `Profile` | Saves `path` to settings |
| `pick_profile` | | `Profile \| null` | File dialog |
| `save_profile` | `path, entries, keepReadOnly` | `Profile` | Backup, write CVars, set read-only, update snapshot |
| `set_read_only` | `path, readOnly` | | |
| `check_reset` | `path` | `bool` | |
| `restore_snapshot` | `path, keepReadOnly` | `Profile` | "Put my tweaks back" |
| `accept_current` | `path` | `Profile` | "Keep the current file" |
| `restore_backup` | `path, keepReadOnly` | `Profile \| null` | Dialog in the backup folder |
| `open_folder` | `path` | | Selects the file in Explorer |
| `launch_game` | `path` | | Steam or Epic link, or the game exe |
| `game_running` | | `bool` | |
| `list_presets` | | `Preset[]` | The 3 built-ins (empty `entries`), then user presets sorted by name |
| `save_preset` | `name, entries, overwrite` | `Preset[]` | Error `EXISTS` if the name is taken and `overwrite` is false |
| `delete_preset` | `name` | `Preset[]` | |
| `pick_import` | | `string \| null` | Dialog: `.arkpreset`, `.ini`, `.txt` |
| `import_preset` | `path, overwrite` | `Preset` | Same `EXISTS` rule. A `.ini` or `.txt` reads the Windows section, or else any CVar lines |
| `export_preset` | `defaultName, entries` | `string \| null` | Save dialog; returns the file name written |
| `set_theme` | `theme` | | Saved to settings |
| `set_auto_update` | `on` | | Saved to settings |
| `check_update` | | `Release \| null` | Only when it is newer than the running version |
| `install_update` | | `string` | Download, verify and swap; returns the version |
| `restart_after_update` | `version` | | Starts the new exe and exits. If `ARKPE_NO_RESTART` is set, it exits without starting one |
| `open_url` | `url` | | Only `https://github.com/` URLs |

## Events

| Event | Payload | When |
| --- | --- | --- |
| `game-state` | `{ running: bool }` | Emitted when ARK starts or stops, and once at start. ARK counts as running when any of these processes exists: `ShooterGame`, `ShooterGame_BE` or `ArkAscended` |

## Front-end-only logic (ported from v1.x MainForm)

- **Toggle state:** count the toggle's settings that are present, turned on and equal in value. Compare case-insensitively, or numerically when both parse as numbers. All of them = on, none = off, otherwise partly on.
- **Turning a toggle on:** set each line (add it if missing). **Turning it off:** turn its lines off.
- **Presets:**
  - `vanilla` turns off every line not in the FPS category.
  - `max` turns every toggle on.
  - `safe` turns on only the toggles without a PvP flag, then turns off every PvP-flagged line.
  - `user` replaces all entries.
- **FPS cap:** sets `FrameRateCap`, `FrameRateMinimum` and `MaxSmoothedFrameRate`, and sets the `UpperBound ... Value=` inside `SmoothedFrameRateRange` to fps + 1.
- **Saving while ARK runs:** the save is queued. A save runs 3 s after `game-state` reports `running: false`.
