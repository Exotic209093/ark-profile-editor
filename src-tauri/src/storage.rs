//! App data: settings, snapshot, backups, read-only flag. Every function takes `Paths` so tests can use temp dirs.

use std::fs;
use std::io;
use std::path::{Path, PathBuf};

pub const MAX_TIMESTAMPED_BACKUPS: usize = 30;
pub const ORIGINAL_BACKUP: &str = "original-BaseDeviceProfiles.ini";

#[derive(Clone, Debug)]
pub struct Paths {
    pub app_dir: PathBuf,
    pub settings_file: PathBuf,
    pub preset_dir: PathBuf,
    pub snapshot_file: PathBuf,
    pub backup_dir: PathBuf,
}

impl Paths {
    /// `ARKPE_APPDATA` replaces both folders; backups then go to `<ARKPE_APPDATA>\backups`.
    pub fn from_env() -> Paths {
        match std::env::var_os("ARKPE_APPDATA").filter(|v| !v.is_empty()) {
            Some(root) => {
                let root = PathBuf::from(root);
                Self::build(root.clone(), root.join("backups"))
            }
            None => {
                let appdata = std::env::var_os("APPDATA").map(PathBuf::from).unwrap_or_else(std::env::temp_dir);
                Self::build(appdata.join("ArkProfileEditor"), documents_dir().join("ARK Profile Editor Backups"))
            }
        }
    }

    pub fn build(app_dir: PathBuf, backup_dir: PathBuf) -> Paths {
        Paths {
            settings_file: app_dir.join("settings.txt"),
            preset_dir: app_dir.join("presets"),
            snapshot_file: app_dir.join("last-saved.ini"),
            app_dir,
            backup_dir,
        }
    }
}

fn documents_dir() -> PathBuf {
    known_folder_documents().unwrap_or_else(|| {
        let home = std::env::var_os("USERPROFILE").map(PathBuf::from).unwrap_or_else(std::env::temp_dir);
        home.join("Documents")
    })
}

fn known_folder_documents() -> Option<PathBuf> {
    use std::os::windows::ffi::OsStringExt;
    use windows_sys::Win32::System::Com::CoTaskMemFree;
    use windows_sys::Win32::UI::Shell::{FOLDERID_Documents, SHGetKnownFolderPath};

    let mut raw: *mut u16 = std::ptr::null_mut();
    // SAFETY: on success `raw` points to a NUL-terminated wide string that we copy and then free.
    unsafe {
        if SHGetKnownFolderPath(&FOLDERID_Documents, 0, std::ptr::null_mut(), &mut raw) != 0 || raw.is_null() {
            return None;
        }
        let mut len = 0;
        while *raw.add(len) != 0 {
            len += 1;
        }
        let path = std::ffi::OsString::from_wide(std::slice::from_raw_parts(raw, len));
        CoTaskMemFree(raw as *const _);
        Some(PathBuf::from(path))
    }
}

/// Turns an I/O error into a user-facing sentence. Permission failures get the `ACCESS_DENIED: ` prefix.
pub fn io_message(context: &str, e: &io::Error) -> String {
    if e.kind() == io::ErrorKind::PermissionDenied {
        format!(
            "ACCESS_DENIED: Windows blocked the write. Right-click the app and choose 'Run as administrator', then try again. ({context})"
        )
    } else {
        format!("{context}: {e}")
    }
}

// ---------- Settings ----------

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Settings {
    pub file_path: Option<String>,
    pub last_saved_path: Option<String>,
    pub theme: String,
    pub auto_update: bool,
}

impl Default for Settings {
    fn default() -> Self {
        Settings { file_path: None, last_saved_path: None, theme: "auto".to_owned(), auto_update: true }
    }
}

impl Settings {
    pub fn parse(text: &str) -> Settings {
        let mut s = Settings::default();
        for raw in text.lines() {
            let line = raw.trim().trim_start_matches('\u{feff}');
            if line.is_empty() {
                continue;
            }
            let Some((k, v)) = line.split_once('=') else {
                // v1.0/1.1 stored only the game file path.
                s.file_path.get_or_insert_with(|| line.to_owned());
                continue;
            };
            let value = v.trim();
            match k.trim().to_lowercase().as_str() {
                "path" => s.file_path = Some(value.to_owned()),
                "lastsavedpath" => s.last_saved_path = Some(value.to_owned()),
                "theme" => s.theme = value.to_owned(),
                "autoupdate" => s.auto_update = value != "false",
                _ => {}
            }
        }
        s
    }

    pub fn load(paths: &Paths) -> Settings {
        fs::read(&paths.settings_file).map(|b| Self::parse(&String::from_utf8_lossy(&b))).unwrap_or_default()
    }

    pub fn render(&self) -> String {
        format!(
            "path={}\r\nlastSavedPath={}\r\ntheme={}\r\nautoUpdate={}\r\n",
            self.file_path.as_deref().unwrap_or(""),
            self.last_saved_path.as_deref().unwrap_or(""),
            if self.theme.is_empty() { "auto" } else { &self.theme },
            if self.auto_update { "true" } else { "false" },
        )
    }

    /// Best effort, like v1.x: settings problems never block the user.
    pub fn save(&self, paths: &Paths) {
        if fs::create_dir_all(&paths.app_dir).is_ok() {
            let _ = fs::write(&paths.settings_file, self.render());
        }
    }
}

// ---------- Read-only flag ----------

pub fn set_read_only_flag(path: &Path, read_only: bool) -> io::Result<()> {
    let meta = fs::metadata(path)?;
    let mut perms = meta.permissions();
    if perms.readonly() != read_only {
        perms.set_readonly(read_only);
        fs::set_permissions(path, perms)?;
    }
    Ok(())
}

pub fn is_read_only(path: &Path) -> bool {
    fs::metadata(path).map(|m| m.permissions().readonly()).unwrap_or(false)
}

// ---------- Backups ----------

pub fn ensure_original_backup(paths: &Paths, file: &Path) {
    let _ = try_original_backup(paths, file);
}

fn try_original_backup(paths: &Paths, file: &Path) -> io::Result<()> {
    fs::create_dir_all(&paths.backup_dir)?;
    let original = paths.backup_dir.join(ORIGINAL_BACKUP);
    if original.exists() || !file.exists() {
        return Ok(());
    }
    fs::copy(file, &original)?;
    set_read_only_flag(&original, false)
}

/// Copies the game file to a timestamped backup and keeps only the newest `MAX_TIMESTAMPED_BACKUPS`.
pub fn backup_current(paths: &Paths, file: &Path) -> io::Result<()> {
    if !file.exists() {
        return Ok(());
    }
    fs::create_dir_all(&paths.backup_dir)?;
    let stamp = chrono::Local::now().format("%Y%m%d-%H%M%S");
    let dest = paths.backup_dir.join(format!("BaseDeviceProfiles-{stamp}.ini"));
    fs::copy(file, &dest)?;
    set_read_only_flag(&dest, false)?;
    prune_backups(&paths.backup_dir, MAX_TIMESTAMPED_BACKUPS);
    Ok(())
}

pub fn prune_backups(dir: &Path, keep: usize) {
    let Ok(read) = fs::read_dir(dir) else { return };
    let mut names: Vec<String> = read
        .flatten()
        .filter_map(|e| e.file_name().into_string().ok())
        .filter(|n| {
            let l = n.to_ascii_lowercase();
            l.starts_with("basedeviceprofiles-") && l.ends_with(".ini")
        })
        .collect();
    names.sort_by(|a, b| b.cmp(a));
    for name in names.into_iter().skip(keep) {
        let path = dir.join(name);
        let _ = set_read_only_flag(&path, false);
        let _ = fs::remove_file(path);
    }
}

// ---------- Snapshot / reset detection ----------

pub fn write_snapshot(paths: &Paths, file: &Path, data: &[u8]) -> io::Result<()> {
    fs::create_dir_all(&paths.app_dir)?;
    fs::write(&paths.snapshot_file, data)?;
    let mut settings = Settings::load(paths);
    settings.last_saved_path = Some(file.to_string_lossy().into_owned());
    settings.save(paths);
    Ok(())
}

/// True when the game file no longer matches the snapshot this app last wrote.
/// Seeds the snapshot when there is none for this file.
pub fn check_reset(paths: &Paths, file: &Path) -> bool {
    let Ok(current) = fs::read(file) else { return false };
    let settings = Settings::load(paths);
    let same_file = settings
        .last_saved_path
        .as_deref()
        .is_some_and(|p| p.eq_ignore_ascii_case(&file.to_string_lossy()));
    if same_file {
        if let Ok(snapshot) = fs::read(&paths.snapshot_file) {
            return snapshot != current;
        }
    }
    let _ = write_snapshot(paths, file, &current);
    false
}

pub fn read_snapshot(paths: &Paths) -> io::Result<Vec<u8>> {
    fs::read(&paths.snapshot_file)
}
