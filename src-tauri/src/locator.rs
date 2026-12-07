//! Finds ARK: Survival Evolved's BaseDeviceProfiles.ini via Steam libraries, Epic manifests, then common folders.

use regex::Regex;
use std::collections::HashSet;
use std::fs;
use std::path::{Path, PathBuf};
use winreg::enums::{HKEY_CURRENT_USER, HKEY_LOCAL_MACHINE};
use winreg::RegKey;

const STEAM_APP_ID: &str = "346110";
const REL_PATH: &str = r"Engine\Config\BaseDeviceProfiles.ini";

const COMMON_FOLDERS: [&str; 7] = [
    r"Program Files (x86)\Steam\steamapps\common\ARK",
    r"Program Files\Steam\steamapps\common\ARK",
    r"SteamLibrary\steamapps\common\ARK",
    r"Steam\steamapps\common\ARK",
    r"Games\Steam\steamapps\common\ARK",
    r"Program Files\Epic Games\ARKSurvivalEvolved",
    r"Epic Games\ARKSurvivalEvolved",
];

/// Returns the ini path (with its real folder-name casing) and the source name.
pub fn find() -> Option<(String, String)> {
    let (path, source) = find_raw()?;
    Some((proper_case(&path), source.to_owned()))
}

/// Steam stores its path in lower case; rebuild it with the real folder-name casing for display.
fn proper_case(path: &str) -> String {
    rebuild_case(path).unwrap_or_else(|| path.to_owned())
}

fn rebuild_case(path: &str) -> Option<String> {
    let mut parts = path.split('\\');
    let mut current = PathBuf::from(format!("{}\\", parts.next()?.to_uppercase()));
    for part in parts.filter(|p| !p.is_empty()) {
        let actual = fs::read_dir(&current)
            .ok()?
            .flatten()
            .map(|e| e.file_name())
            .find(|n| n.to_string_lossy().eq_ignore_ascii_case(part));
        current = current.join(actual.as_deref().unwrap_or_else(|| std::ffi::OsStr::new(part)));
    }
    current.is_file().then(|| current.to_string_lossy().into_owned())
}

fn find_raw() -> Option<(String, &'static str)> {
    for lib in steam_libraries() {
        let install_dir = steam_install_dir(&lib);
        let p = Path::new(&lib).join("steamapps").join("common").join(install_dir).join(REL_PATH);
        if p.is_file() {
            return Some((p.to_string_lossy().into_owned(), "Steam"));
        }
    }
    for (dir, _) in epic_installs() {
        let p = Path::new(&dir).join(REL_PATH);
        if p.is_file() {
            return Some((p.to_string_lossy().into_owned(), "Epic Games"));
        }
    }
    for drive in fixed_drives() {
        for rel in COMMON_FOLDERS {
            let p = Path::new(&drive).join(rel).join(REL_PATH);
            if p.is_file() {
                return Some((p.to_string_lossy().into_owned(), "folder search"));
            }
        }
    }
    None
}

fn steam_install_dir(lib: &str) -> String {
    let manifest = Path::new(lib).join("steamapps").join(format!("appmanifest_{STEAM_APP_ID}.acf"));
    let re = Regex::new(r#"(?i)"installdir"\s+"([^"]+)""#).expect("static regex");
    fs::read_to_string(manifest)
        .ok()
        .and_then(|t| re.captures(&t).map(|c| c[1].to_owned()))
        .unwrap_or_else(|| "ARK".to_owned())
}

fn registry_path(hive: winreg::HKEY, key: &str, value: &str) -> Option<String> {
    let p: String = RegKey::predef(hive).open_subkey(key).ok()?.get_value(value).ok()?;
    (!p.is_empty()).then(|| p.replace('/', "\\"))
}

fn steam_libraries() -> Vec<String> {
    let roots: Vec<String> = [
        registry_path(HKEY_CURRENT_USER, r"Software\Valve\Steam", "SteamPath"),
        registry_path(HKEY_LOCAL_MACHINE, r"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
        registry_path(HKEY_LOCAL_MACHINE, r"SOFTWARE\Valve\Steam", "InstallPath"),
    ]
    .into_iter()
    .flatten()
    .collect();

    let mut libs = Vec::new();
    let mut seen = HashSet::new();
    for root in &roots {
        add_unique(&mut libs, &mut seen, root);
        for vdf in [
            Path::new(root).join("steamapps").join("libraryfolders.vdf"),
            Path::new(root).join("config").join("libraryfolders.vdf"),
        ] {
            if let Ok(text) = fs::read_to_string(vdf) {
                for p in vdf_library_paths(&text) {
                    add_unique(&mut libs, &mut seen, &p);
                }
            }
        }
    }
    libs
}

pub fn vdf_library_paths(text: &str) -> Vec<String> {
    let new_format = Regex::new(r#"(?i)"path"\s+"([^"]+)""#).expect("static regex");
    // Old format: "1"  "D:\\SteamLibrary"
    let old_format = Regex::new(r#""\d+"\s+"([A-Za-z]:[^"]+)""#).expect("static regex");
    [&new_format, &old_format]
        .iter()
        .flat_map(|re| re.captures_iter(text).map(|c| c[1].replace(r"\\", "\\")).collect::<Vec<_>>())
        .collect()
}

fn add_unique(list: &mut Vec<String>, seen: &mut HashSet<String>, path: &str) {
    let norm = path.trim_end_matches(['\\', '/']);
    if !norm.is_empty() && seen.insert(norm.to_lowercase()) {
        list.push(norm.to_owned());
    }
}

/// Each item: (install folder, Epic app name).
fn epic_installs() -> Vec<(String, String)> {
    let Some(data) = std::env::var_os("ProgramData") else { return Vec::new() };
    let manifests = Path::new(&data).join(r"Epic\EpicGamesLauncher\Data\Manifests");
    let Ok(read) = fs::read_dir(manifests) else { return Vec::new() };
    let dir_re = Regex::new(r#""InstallLocation"\s*:\s*"([^"]+)""#).expect("static regex");
    let app_re = Regex::new(r#""AppName"\s*:\s*"([^"]+)""#).expect("static regex");
    let mut list = Vec::new();
    for entry in read.flatten() {
        let path = entry.path();
        if path.extension().is_none_or(|e| !e.eq_ignore_ascii_case("item")) {
            continue;
        }
        let Ok(text) = fs::read_to_string(&path) else { continue };
        if !text.to_lowercase().contains("survival evolved") {
            continue;
        }
        if let Some(dir) = dir_re.captures(&text) {
            let dir = dir[1].replace(r"\\", "\\").replace('/', "\\");
            list.push((dir, app_re.captures(&text).map_or_else(String::new, |c| c[1].to_owned())));
        }
    }
    list
}

/// How to start the game that owns this ini: a Steam or Epic launch link, or the game exe.
pub fn launch_target(ini_path: &str) -> Option<String> {
    let root = Path::new(ini_path).parent()?.parent()?.parent()?;
    let root_text = root.to_string_lossy().into_owned();
    if root_text.to_lowercase().contains(r"\steamapps\common\") {
        return Some(format!("steam://rungameid/{STEAM_APP_ID}"));
    }
    let trimmed = root_text.trim_end_matches('\\');
    for (dir, app) in epic_installs() {
        if dir.trim_end_matches('\\').eq_ignore_ascii_case(trimmed) && !app.is_empty() {
            return Some(format!("com.epicgames.launcher://apps/{app}?action=launch&silent=true"));
        }
    }
    let exe = root.join(r"ShooterGame\Binaries\Win64\ShooterGame.exe");
    exe.is_file().then(|| exe.to_string_lossy().into_owned())
}

fn fixed_drives() -> Vec<String> {
    use windows_sys::Win32::Storage::FileSystem::GetDriveTypeW;
    const DRIVE_FIXED: u32 = 3;
    ('A'..='Z')
        .map(|c| format!("{c}:\\"))
        .filter(|root| {
            let wide: Vec<u16> = root.encode_utf16().chain(std::iter::once(0)).collect();
            // SAFETY: `wide` is a valid NUL-terminated UTF-16 string.
            unsafe { GetDriveTypeW(wide.as_ptr()) == DRIVE_FIXED }
        })
        .collect()
}

/// The primary monitor's current refresh rate, or 0 when unknown.
pub fn refresh_rate() -> u32 {
    use windows_sys::Win32::Graphics::Gdi::{EnumDisplaySettingsW, DEVMODEW, ENUM_CURRENT_SETTINGS};
    // SAFETY: DEVMODEW is plain data; dmSize is set before the call as the API requires.
    unsafe {
        let mut dm: DEVMODEW = std::mem::zeroed();
        dm.dmSize = std::mem::size_of::<DEVMODEW>() as u16;
        if EnumDisplaySettingsW(std::ptr::null(), ENUM_CURRENT_SETTINGS, &mut dm) != 0 && dm.dmDisplayFrequency > 1 {
            return dm.dmDisplayFrequency;
        }
    }
    0
}
