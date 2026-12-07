//! Profile-level operations behind the commands. All take `Paths` so tests never touch real app data.

use crate::locator;
use crate::model::{to_cvars, to_entries, Entry, Profile};
use crate::profile::ProfileFile;
use crate::storage::{self, io_message, Paths, Settings};
use std::path::Path;

pub fn read_profile(path: &Path, found: Option<&str>, reset_detected: bool) -> Result<Profile, String> {
    if !path.is_file() {
        return Err(format!("The file doesn't exist: {}", path.display()));
    }
    let pf = ProfileFile::load(path).map_err(|e| io_message("Could not read the file", &e))?;
    let shown = path.to_string_lossy().into_owned();
    Ok(Profile {
        path: shown,
        display_path: display_path(path),
        entries: to_entries(&pf.read_cvars()),
        read_only: storage::is_read_only(path),
        reset_detected,
        found: found.map(str::to_owned),
    })
}

/// The game folder (the file inside is always Engine\Config\BaseDeviceProfiles.ini), shortened to its last
/// three folders when long, e.g. `...\steamapps\common\ARK`. The full path goes in the window's tooltip.
pub fn display_path(path: &Path) -> String {
    let root = path.parent().and_then(Path::parent).and_then(Path::parent).unwrap_or(path);
    let text = root.to_string_lossy();
    let parts: Vec<&str> = text.split('\\').filter(|p| !p.is_empty()).collect();
    if parts.len() > 4 {
        format!("...\\{}", parts[parts.len() - 3..].join("\\"))
    } else {
        text.into_owned()
    }
}

/// `load_profile`: remembers the path, then reads it.
pub fn load_profile(paths: &Paths, path: &Path, found: Option<&str>) -> Result<Profile, String> {
    let mut settings = Settings::load(paths);
    settings.file_path = Some(path.to_string_lossy().into_owned());
    settings.save(paths);
    let reset = storage::check_reset(paths, path);
    read_profile(path, found, reset)
}

/// `initial_profile`: the saved path if it exists, otherwise auto-detect.
pub fn initial_profile(paths: &Paths) -> Result<Option<Profile>, String> {
    let saved = Settings::load(paths).file_path.filter(|p| Path::new(p).is_file());
    let (path, found) = match saved {
        Some(p) => (p, None),
        None => match locator::find() {
            Some((p, source)) => (p, Some(source)),
            None => return Ok(None),
        },
    };
    let path = Path::new(&path);
    storage::ensure_original_backup(paths, path);
    load_profile(paths, path, found.as_deref()).map(Some)
}

pub fn find_profile(paths: &Paths) -> Result<Option<Profile>, String> {
    match locator::find() {
        Some((p, source)) => load_profile(paths, Path::new(&p), Some(&source)).map(Some),
        None => Ok(None),
    }
}

/// Writes `data` over the game file, honouring the read-only flag, then refreshes the snapshot.
fn replace_game_file(paths: &Paths, path: &Path, data: &[u8], keep_read_only: bool) -> Result<(), String> {
    let ctx = "Could not write the game file";
    storage::set_read_only_flag(path, false).map_err(|e| io_message(ctx, &e))?;
    std::fs::write(path, data).map_err(|e| io_message(ctx, &e))?;
    if keep_read_only {
        storage::set_read_only_flag(path, true).map_err(|e| io_message(ctx, &e))?;
    }
    storage::write_snapshot(paths, path, data).map_err(|e| io_message("Could not update the snapshot", &e))
}

pub fn save_profile(paths: &Paths, path: &Path, entries: &[Entry], keep_read_only: bool) -> Result<Profile, String> {
    let mut pf = ProfileFile::load(path).map_err(|e| io_message("Could not read the file", &e))?;
    storage::backup_current(paths, path).map_err(|e| io_message("Could not back up the file", &e))?;
    pf.write_cvars(&to_cvars(entries));
    replace_game_file(paths, path, &pf.to_bytes(), keep_read_only)?;
    read_profile(path, None, false)
}

pub fn set_read_only(path: &Path, read_only: bool) -> Result<(), String> {
    storage::set_read_only_flag(path, read_only).map_err(|e| io_message("Could not change read-only", &e))
}

pub fn check_reset(paths: &Paths, path: &Path) -> bool {
    storage::check_reset(paths, path)
}

/// "Put my tweaks back": copy the snapshot over the game file.
pub fn restore_snapshot(paths: &Paths, path: &Path, keep_read_only: bool) -> Result<Profile, String> {
    let snapshot = storage::read_snapshot(paths).map_err(|_| "There is no saved snapshot to put back.".to_owned())?;
    storage::backup_current(paths, path).map_err(|e| io_message("Could not back up the file", &e))?;
    replace_game_file(paths, path, &snapshot, keep_read_only)?;
    read_profile(path, None, false)
}

/// "Keep the current file": the current file becomes the new snapshot.
pub fn accept_current(paths: &Paths, path: &Path) -> Result<Profile, String> {
    let data = std::fs::read(path).map_err(|e| io_message("Could not read the file", &e))?;
    storage::write_snapshot(paths, path, &data).map_err(|e| io_message("Could not update the snapshot", &e))?;
    read_profile(path, None, false)
}

/// Replaces the game file with a chosen backup (the current file is backed up first).
pub fn restore_backup(paths: &Paths, path: &Path, backup: &Path, keep_read_only: bool) -> Result<Profile, String> {
    let data = std::fs::read(backup).map_err(|e| io_message("Restore failed", &e))?;
    storage::backup_current(paths, path).map_err(|e| io_message("Could not back up the file", &e))?;
    replace_game_file(paths, path, &data, keep_read_only)?;
    read_profile(path, None, false)
}
