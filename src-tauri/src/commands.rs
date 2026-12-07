//! Tauri commands: thin wrappers over `ops`, `presets`, `updater` and `game`.
//! Anything that can block (disk scans, dialogs, network) is `async` so it runs off the main thread.

use crate::model::{AppInfo, Catalog, Entry, KeyInfo, Preset, Profile, Release};
use crate::storage::{Paths, Settings};
use crate::{app, describe, game, locator, ops, presets, toggles, updater};
use std::path::{Path, PathBuf};
use std::sync::Mutex;
use tauri::{AppHandle, WebviewWindow};
use tauri_plugin_dialog::{DialogExt, FilePath, MessageDialogButtons, MessageDialogKind};

/// Serialises everything that writes app data or the game file.
static IO_LOCK: Mutex<()> = Mutex::new(());

fn locked<T>(f: impl FnOnce() -> T) -> T {
    let _guard = IO_LOCK.lock().unwrap_or_else(|e| e.into_inner());
    f()
}

fn picked(file: Option<FilePath>) -> Option<PathBuf> {
    file.and_then(|f| f.into_path().ok())
}

#[tauri::command]
pub async fn app_info() -> AppInfo {
    app::current_app_info()
}

#[tauri::command]
pub async fn catalog() -> Catalog {
    toggles::catalog()
}

#[tauri::command]
pub async fn describe_key(key: String) -> KeyInfo {
    KeyInfo {
        category: describe::category(&key).to_owned(),
        description: describe::text(&key),
        pvp: describe::is_pvp_sensitive(&key),
    }
}

#[tauri::command]
pub async fn initial_profile() -> Result<Option<Profile>, String> {
    locked(|| ops::initial_profile(&Paths::from_env()))
}

#[tauri::command]
pub async fn find_profile() -> Result<Option<Profile>, String> {
    locked(|| ops::find_profile(&Paths::from_env()))
}

#[tauri::command]
pub async fn load_profile(path: String) -> Result<Profile, String> {
    locked(|| ops::load_profile(&Paths::from_env(), Path::new(&path), None))
}

#[tauri::command]
pub async fn pick_profile(window: WebviewWindow) -> Result<Option<Profile>, String> {
    let file = window
        .dialog()
        .file()
        .set_title("Find ARK's BaseDeviceProfiles.ini")
        .add_filter("INI files", &["ini"])
        .add_filter("All files", &["*"])
        .set_parent(&window)
        .blocking_pick_file();
    match picked(file) {
        Some(path) => locked(|| ops::load_profile(&Paths::from_env(), &path, None)).map(Some),
        None => Ok(None),
    }
}

#[tauri::command]
pub async fn save_profile(path: String, entries: Vec<Entry>, keep_read_only: bool) -> Result<Profile, String> {
    locked(|| ops::save_profile(&Paths::from_env(), Path::new(&path), &entries, keep_read_only))
}

#[tauri::command]
pub async fn set_read_only(path: String, read_only: bool) -> Result<(), String> {
    locked(|| ops::set_read_only(Path::new(&path), read_only))
}

#[tauri::command]
pub async fn check_reset(path: String) -> bool {
    locked(|| ops::check_reset(&Paths::from_env(), Path::new(&path)))
}

fn ensure_game_closed(message: &str) -> Result<(), String> {
    if game::is_running() {
        Err(message.to_owned())
    } else {
        Ok(())
    }
}

#[tauri::command]
pub async fn restore_snapshot(path: String, keep_read_only: bool) -> Result<Profile, String> {
    ensure_game_closed("Close ARK first, then put your tweaks back.")?;
    locked(|| ops::restore_snapshot(&Paths::from_env(), Path::new(&path), keep_read_only))
}

#[tauri::command]
pub async fn accept_current(path: String) -> Result<Profile, String> {
    locked(|| ops::accept_current(&Paths::from_env(), Path::new(&path)))
}

#[tauri::command]
pub async fn restore_backup(
    window: WebviewWindow,
    path: String,
    keep_read_only: bool,
) -> Result<Option<Profile>, String> {
    ensure_game_closed("ARK is running. Close the game first.")?;
    let paths = Paths::from_env();
    let _ = std::fs::create_dir_all(&paths.backup_dir);
    let file = window
        .dialog()
        .file()
        .set_title("Pick a backup to restore")
        .set_directory(&paths.backup_dir)
        .add_filter("INI files", &["ini"])
        .add_filter("All files", &["*"])
        .set_parent(&window)
        .blocking_pick_file();
    let Some(backup) = picked(file) else { return Ok(None) };
    let name = backup.file_name().map(|n| n.to_string_lossy().into_owned()).unwrap_or_default();
    let confirmed = window
        .dialog()
        .message(format!("Replace the game's file with:\n{name}?\n\nThe current file is backed up first."))
        .title("ARK Profile Editor")
        .kind(MessageDialogKind::Warning)
        .buttons(MessageDialogButtons::OkCancel)
        .parent(&window)
        .blocking_show();
    if !confirmed {
        return Ok(None);
    }
    locked(|| ops::restore_backup(&paths, Path::new(&path), &backup, keep_read_only)).map(Some)
}

#[tauri::command]
pub async fn open_folder(path: String) -> Result<(), String> {
    game::select_in_explorer(&path)
}

#[tauri::command]
pub async fn launch_game(path: String) -> Result<(), String> {
    ensure_game_closed("ARK is already running.")?;
    let target = locator::launch_target(&path)
        .ok_or("Couldn't work out how to start ARK from this folder. Start it from Steam or Epic.")?;
    game::launch(&target)
}

#[tauri::command]
pub async fn game_running() -> bool {
    game::is_running()
}

#[tauri::command]
pub async fn list_presets() -> Vec<Preset> {
    presets::list(&Paths::from_env())
}

#[tauri::command]
pub async fn save_preset(name: String, entries: Vec<Entry>, overwrite: bool) -> Result<Vec<Preset>, String> {
    locked(|| presets::save(&Paths::from_env(), &name, &entries, overwrite))
}

#[tauri::command]
pub async fn delete_preset(name: String) -> Result<Vec<Preset>, String> {
    locked(|| presets::delete(&Paths::from_env(), &name))
}

#[tauri::command]
pub async fn pick_import(window: WebviewWindow) -> Option<String> {
    let file = window
        .dialog()
        .file()
        .set_title("Import a preset or config")
        .add_filter("Presets and configs", &["arkpreset", "ini", "txt"])
        .add_filter("All files", &["*"])
        .set_parent(&window)
        .blocking_pick_file();
    picked(file).map(|p| p.to_string_lossy().into_owned())
}

#[tauri::command]
pub async fn import_preset(path: String, overwrite: bool) -> Result<Preset, String> {
    locked(|| presets::import_and_store(&Paths::from_env(), Path::new(&path), overwrite))
}

#[tauri::command]
pub async fn export_preset(
    window: WebviewWindow,
    default_name: String,
    entries: Vec<Entry>,
) -> Result<Option<String>, String> {
    let paths = Paths::from_env();
    let default_file = presets::path_for(&paths, &default_name)
        .file_name()
        .map(|n| n.to_string_lossy().into_owned())
        .unwrap_or_default();
    let file = window
        .dialog()
        .file()
        .set_title("Export your current settings")
        .set_file_name(default_file)
        .add_filter("ARK preset", &["arkpreset"])
        .set_parent(&window)
        .blocking_save_file();
    match picked(file) {
        Some(path) => presets::export(&path, &entries).map(Some),
        None => Ok(None),
    }
}

#[tauri::command]
pub async fn set_theme(theme: String) -> Result<(), String> {
    if !matches!(theme.as_str(), "auto" | "light" | "dark") {
        return Err("Theme must be auto, light or dark.".to_owned());
    }
    locked(|| {
        let paths = Paths::from_env();
        let mut settings = Settings::load(&paths);
        settings.theme = theme;
        settings.save(&paths);
    });
    Ok(())
}

#[tauri::command]
pub async fn set_auto_update(on: bool) {
    locked(|| {
        let paths = Paths::from_env();
        let mut settings = Settings::load(&paths);
        settings.auto_update = on;
        settings.save(&paths);
    });
}

fn newer_release() -> Result<Option<updater::ReleaseInfo>, String> {
    Ok(updater::fetch_latest()?.filter(|r| r.version > updater::current_version()))
}

#[tauri::command]
pub async fn check_update() -> Result<Option<Release>, String> {
    Ok(newer_release()?.map(|r| Release { version: updater::format_version(r.version), page_url: r.page_url }))
}

#[tauri::command]
pub async fn install_update() -> Result<String, String> {
    let release = newer_release()?.ok_or("You already have the latest version.")?;
    updater::download_and_install(&release, &app::exe_path())?;
    Ok(updater::format_version(release.version))
}

#[tauri::command]
pub async fn restart_after_update(app: AppHandle, version: String) -> Result<(), String> {
    let version = updater::parse_version(&version).map(updater::format_version).ok_or("Invalid version.")?;
    if std::env::var_os("ARKPE_NO_RESTART").is_none() {
        std::process::Command::new(app::exe_path())
            .args(["--updated-to", &version])
            .spawn()
            .map_err(|e| format!("Could not start the new version: {e}"))?;
    }
    app.exit(0);
    Ok(())
}

#[tauri::command]
pub async fn open_url(url: String) -> Result<(), String> {
    game::open_url(&url)
}
