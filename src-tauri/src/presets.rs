//! Presets: three built-ins plus user `.arkpreset` files (plain `+CVars` lines, `;` = turned off).

use crate::model::{to_cvars, to_entries, Entry, Preset};
use crate::profile::{format_line, parse_line, CVarEntry, ProfileFile};
use crate::storage::{io_message, Paths};
use std::fs;
use std::path::{Path, PathBuf};

pub const EXTENSION: &str = ".arkpreset";

fn built_in(name: &str, kind: &str, description: &str) -> Preset {
    Preset { name: name.to_owned(), kind: kind.to_owned(), description: description.to_owned(), entries: Vec::new() }
}

pub fn built_ins() -> Vec<Preset> {
    vec![
        built_in("Vanilla look", "vanilla", "ARK's normal graphics: every tweak off. Keeps your FPS cap."),
        built_in(
            "PvP-safe performance", "safe",
            "FPS and clarity tweaks that don't change what you can see. Fog, lighting, shadow and smoke tweaks are off.",
        ),
        built_in(
            "Everything on (max FPS)", "max",
            "Every quick toggle on: the most FPS and the clearest view. Includes PvP-flagged tweaks.",
        ),
    ]
}

fn file_stem(path: &Path) -> String {
    path.file_stem().map(|s| s.to_string_lossy().into_owned()).unwrap_or_default()
}

fn read_text(path: &Path) -> Result<String, String> {
    let bytes = fs::read(path).map_err(|e| io_message("Could not read the file", &e))?;
    let body = bytes.strip_prefix(&[0xEF, 0xBB, 0xBF]).unwrap_or(&bytes);
    Ok(String::from_utf8_lossy(body).into_owned())
}

fn user_preset(name: String, entries: Vec<CVarEntry>) -> Preset {
    let on = entries.iter().filter(|e| e.enabled).count();
    Preset {
        name,
        kind: "user".to_owned(),
        description: format!("Your preset ({on} of {} lines on).", entries.len()),
        entries: to_entries(&entries),
    }
}

fn no_cvars(path: &Path) -> String {
    let name = path.file_name().map(|n| n.to_string_lossy().into_owned()).unwrap_or_default();
    format!("No +CVars lines found in {name}.")
}

pub fn read(path: &Path) -> Result<Preset, String> {
    let mut name = file_stem(path);
    let mut entries = Vec::new();
    for line in read_text(path)?.lines() {
        let t = line.trim();
        if t.get(..7).is_some_and(|p| p.eq_ignore_ascii_case("; Name:")) {
            let n = t[7..].trim();
            if !n.is_empty() {
                name = n.to_owned();
            }
        } else if let Some(e) = parse_line(line) {
            entries.push(e);
        }
    }
    if entries.is_empty() {
        return Err(no_cvars(path));
    }
    Ok(user_preset(name, entries))
}

/// Accepts a `.arkpreset`, or a full BaseDeviceProfiles.ini / pasted config (`.ini` / `.txt`).
pub fn import(path: &Path) -> Result<Preset, String> {
    if path.to_string_lossy().to_lowercase().ends_with(EXTENSION) {
        return read(path);
    }
    let bytes = fs::read(path).map_err(|e| io_message("Could not read the file", &e))?;
    let mut entries = ProfileFile::parse(&bytes).read_cvars();
    if entries.is_empty() {
        entries = String::from_utf8_lossy(&bytes).lines().filter_map(parse_line).collect();
    }
    if entries.is_empty() {
        return Err(no_cvars(path));
    }
    Ok(user_preset(file_stem(path), entries))
}

pub fn write(path: &Path, name: &str, entries: &[CVarEntry]) -> std::io::Result<()> {
    let mut lines = vec![
        "; ARK Profile Editor preset".to_owned(),
        format!("; Name: {name}"),
        "; Lines starting with ; are turned off.".to_owned(),
    ];
    lines.extend(entries.iter().map(format_line));
    let mut text = lines.join("\r\n");
    text.push_str("\r\n");
    fs::write(path, text)
}

/// File name for a preset: invalid characters become `_`.
pub fn path_for(paths: &Paths, name: &str) -> PathBuf {
    let replaced: String = name.chars().map(|c| if "\\/:*?\"<>|".contains(c) { '_' } else { c }).collect();
    let safe = replaced.trim().trim_end_matches('.');
    let safe = if safe.is_empty() { "preset" } else { safe };
    paths.preset_dir.join(format!("{safe}{EXTENSION}"))
}

pub fn load_user(paths: &Paths) -> Vec<Preset> {
    let Ok(dir) = fs::read_dir(&paths.preset_dir) else { return Vec::new() };
    let mut files: Vec<PathBuf> = dir
        .flatten()
        .map(|e| e.path())
        .filter(|p| p.to_string_lossy().to_lowercase().ends_with(EXTENSION))
        .collect();
    files.sort_by_key(|p| p.file_name().map(|n| n.to_string_lossy().to_lowercase()));
    files.iter().filter_map(|p| read(p).ok()).collect()
}

pub fn list(paths: &Paths) -> Vec<Preset> {
    let mut all = built_ins();
    all.extend(load_user(paths));
    all
}

pub fn save(paths: &Paths, name: &str, entries: &[Entry], overwrite: bool) -> Result<Vec<Preset>, String> {
    let path = path_for(paths, name);
    if path.exists() && !overwrite {
        return Err("EXISTS".to_owned());
    }
    fs::create_dir_all(&paths.preset_dir).map_err(|e| io_message("Could not save the preset", &e))?;
    write(&path, name, &to_cvars(entries)).map_err(|e| io_message("Could not save the preset", &e))?;
    Ok(list(paths))
}

pub fn delete(paths: &Paths, name: &str) -> Result<Vec<Preset>, String> {
    match fs::remove_file(path_for(paths, name)) {
        Ok(()) => {}
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => {}
        Err(e) => return Err(io_message("Could not delete the preset", &e)),
    }
    Ok(list(paths))
}

/// Reads a file and stores it as a user preset under its own name.
pub fn import_and_store(paths: &Paths, path: &Path, overwrite: bool) -> Result<Preset, String> {
    let preset = import(path).map_err(|e| format!("Could not import that file: {e}"))?;
    let target = path_for(paths, &preset.name);
    if target.exists() && !overwrite {
        return Err("EXISTS".to_owned());
    }
    fs::create_dir_all(&paths.preset_dir).map_err(|e| io_message("Could not save the preset", &e))?;
    let cvars = to_cvars(&preset.entries);
    write(&target, &preset.name, &cvars).map_err(|e| io_message("Could not save the preset", &e))?;
    Ok(preset)
}

/// Writes an export file; the header name is the chosen file's name.
pub fn export(path: &Path, entries: &[Entry]) -> Result<String, String> {
    write(path, &file_stem(path), &to_cvars(entries)).map_err(|e| io_message("Could not export", &e))?;
    Ok(path.file_name().map(|n| n.to_string_lossy().into_owned()).unwrap_or_default())
}
