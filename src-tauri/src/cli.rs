//! Command-line modes: no window, the exit code is the result.

use crate::profile::ProfileFile;
use crate::storage::Settings;
use crate::{app, locator, ops, presets, toggles, updater};
use std::fs;
use std::path::Path;

/// Runs a CLI mode when `args` (without the program name) selects one. `None` means "start the window".
pub fn run(args: &[String]) -> Option<i32> {
    let a: Vec<&str> = args.iter().map(String::as_str).collect();
    match a.as_slice() {
        ["--selftest", input, output] => Some(selftest(Path::new(input), Path::new(output))),
        ["--find", out] => Some(find(Path::new(out))),
        ["--verify", file, sig] => Some(verify(Path::new(file), Path::new(sig))),
        ["--apply-update", exe, sig, target] => Some(apply_update(exe, sig, target)),
        ["--update-now", log] => Some(update_now(Path::new(log))),
        ["--dump-fixture", input, output] => Some(dump_fixture(Path::new(input), Path::new(output))),
        _ => None,
    }
}

fn find(out: &Path) -> i32 {
    let found = locator::find();
    let (path, source) = found.clone().unwrap_or_default();
    let target = found.and_then(|(p, _)| locator::launch_target(&p)).unwrap_or_default();
    let line = format!("{path}|{source}|{}|{target}", locator::refresh_rate());
    if fs::write(out, line).is_err() || path.is_empty() {
        return 1;
    }
    0
}

fn verify(file: &Path, sig: &Path) -> i32 {
    match (fs::read(file), fs::read(sig)) {
        (Ok(data), Ok(sig)) if updater::verify_signature(&data, &sig) => 0,
        _ => 1,
    }
}

fn apply_update(exe: &str, sig: &str, target: &str) -> i32 {
    let (Ok(exe), Ok(sig)) = (fs::read(exe), fs::read(sig)) else { return 1 };
    i32::from(updater::install(&exe, &sig, None, Path::new(target)).is_err())
}

fn update_now(log: &Path) -> i32 {
    let (code, message) = match updater::fetch_latest() {
        Ok(Some(r)) if r.version > updater::current_version() => {
            match updater::download_and_install(&r, &app::exe_path()) {
                Ok(()) => (
                    0,
                    format!(
                        "updated {} -> {}",
                        updater::format_version(updater::current_version()),
                        updater::format_version(r.version)
                    ),
                ),
                Err(e) => (1, format!("failed: {e}")),
            }
        }
        Ok(_) => (2, format!("up to date ({})", updater::format_version(updater::current_version()))),
        Err(e) => (1, format!("failed: {e}")),
    };
    let _ = fs::write(log, message);
    code
}

/// Parser, preset round-trip, write/read-back, signature rejection and toggle catalog checks.
fn selftest(input: &Path, output: &Path) -> i32 {
    i32::from(!selftest_passes(input, output).unwrap_or(false))
}

fn selftest_passes(input: &Path, output: &Path) -> Option<bool> {
    let mut pf = ProfileFile::load(input).ok()?;
    let mut entries = pf.read_cvars();
    if entries.len() < 2 {
        return Some(false);
    }
    pf.write_cvars(&entries);
    pf.save(output).ok()?;
    let same = fs::read(input).ok()? == fs::read(output).ok()?;

    // Preset round-trip keeps every line, value and on/off state.
    let mut preset_path = output.as_os_str().to_owned();
    preset_path.push(presets::EXTENSION);
    let preset_path = std::path::PathBuf::from(preset_path);
    entries[0].enabled = false;
    presets::write(&preset_path, "Self test", &entries).ok()?;
    let back = presets::read(&preset_path).ok();
    let _ = fs::remove_file(&preset_path);
    let back = back?;
    let preset_ok = back.name == "Self test"
        && back.entries.len() == entries.len()
        && back
            .entries
            .iter()
            .zip(&entries)
            .all(|(a, b)| a.key == b.key && a.value == b.value && a.enabled == b.enabled);

    // Toggle one off and edit a value, then check the file parses back.
    entries[1].value = "999".to_owned();
    pf.write_cvars(&entries);
    let again = pf.read_cvars();
    let toggled = again.len() == entries.len() && !again[0].enabled && again[1].value == "999";

    let sig_rejects = !updater::verify_signature(&[1, 2, 3], b"AAAA");
    let toggles_known = toggles::all_toggles().iter().all(|t| !t.settings.is_empty());
    Some(same && preset_ok && toggled && sig_rejects && toggles_known)
}

/// Writes `{ appInfo, catalog, profile, presets }` for the front-end preview. Reads only `input`.
fn dump_fixture(input: &Path, output: &Path) -> i32 {
    let build = || -> Result<String, String> {
        let profile = ops::read_profile(input, Some("Steam"), false)?;
        let info = app::app_info(&Settings::default(), None);
        let fixture = serde_json::json!({
            "appInfo": info,
            "catalog": toggles::catalog(),
            "profile": profile,
            "presets": presets::built_ins(),
        });
        serde_json::to_string_pretty(&fixture).map_err(|e| e.to_string())
    };
    match build() {
        Ok(json) => i32::from(fs::write(output, json).is_err()),
        Err(_) => 1,
    }
}
