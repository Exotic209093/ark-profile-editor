//! Process-level facts: the exe path, `--updated-to`, and `AppInfo`.

use crate::model::AppInfo;
use crate::storage::{Paths, Settings};
use crate::updater;
use std::path::PathBuf;
use std::sync::OnceLock;

/// Resolved once at start: after an update swap, the running exe has been renamed to `.old`.
pub fn exe_path() -> PathBuf {
    static EXE: OnceLock<PathBuf> = OnceLock::new();
    EXE.get_or_init(|| std::env::current_exe().unwrap_or_else(|_| PathBuf::from("ARK-Profile-Editor.exe"))).clone()
}

/// The version passed by the previous exe as `--updated-to X.Y.Z`.
pub fn updated_to(args: &[String]) -> Option<String> {
    let i = args.iter().position(|a| a == "--updated-to")?;
    let v = updater::parse_version(args.get(i + 1)?)?;
    Some(updater::format_version(v))
}

pub fn app_info(settings: &Settings, updated_to: Option<String>) -> AppInfo {
    AppInfo {
        version: updater::format_version(updater::current_version()),
        monitor_hz: crate::locator::refresh_rate(),
        theme: settings.theme.clone(),
        auto_update: settings.auto_update,
        updated_to,
    }
}

pub fn current_app_info() -> AppInfo {
    let args: Vec<String> = std::env::args().skip(1).collect();
    app_info(&Settings::load(&Paths::from_env()), updated_to(&args))
}
