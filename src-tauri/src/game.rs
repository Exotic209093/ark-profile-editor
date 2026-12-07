//! Game process detection, launching, and Explorer/URL helpers.

use std::os::windows::process::CommandExt;
use std::process::Command;
use windows_sys::Win32::Foundation::{CloseHandle, INVALID_HANDLE_VALUE};
use windows_sys::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Process32FirstW, Process32NextW, PROCESSENTRY32W, TH32CS_SNAPPROCESS,
};

const GAME_PROCESSES: [&str; 3] = ["shootergame", "shootergame_be", "arkascended"];

fn exe_stem(wide: &[u16]) -> String {
    let len = wide.iter().position(|&c| c == 0).unwrap_or(wide.len());
    let name = String::from_utf16_lossy(&wide[..len]).to_lowercase();
    name.strip_suffix(".exe").map(str::to_owned).unwrap_or(name)
}

/// True when any ARK process (`ShooterGame`, `ShooterGame_BE`, `ArkAscended`) exists.
pub fn is_running() -> bool {
    // SAFETY: standard Toolhelp snapshot walk; the handle is closed before returning.
    unsafe {
        let snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if snap == INVALID_HANDLE_VALUE {
            return false;
        }
        let mut entry: PROCESSENTRY32W = std::mem::zeroed();
        entry.dwSize = std::mem::size_of::<PROCESSENTRY32W>() as u32;
        let mut found = false;
        let mut ok = Process32FirstW(snap, &mut entry) != 0;
        while ok && !found {
            found = GAME_PROCESSES.contains(&exe_stem(&entry.szExeFile).as_str());
            ok = Process32NextW(snap, &mut entry) != 0;
        }
        CloseHandle(snap);
        found
    }
}

/// Starts a `steam://` / Epic link through Explorer, or runs the game exe directly.
pub fn launch(target: &str) -> Result<(), String> {
    let result = if target.contains("://") {
        Command::new("explorer").arg(target).spawn()
    } else {
        Command::new(target).spawn()
    };
    result.map(|_| ()).map_err(|e| format!("Could not start ARK: {e}"))
}

/// Opens Explorer with the file selected.
pub fn select_in_explorer(path: &str) -> Result<(), String> {
    Command::new("explorer")
        .raw_arg(format!("/select,\"{path}\""))
        .spawn()
        .map(|_| ())
        .map_err(|e| format!("Could not open the folder: {e}"))
}

/// Only GitHub links are opened.
pub fn open_url(url: &str) -> Result<(), String> {
    if !url.starts_with("https://github.com/") || url.chars().any(|c| c.is_control() || c == '"' || c == ' ') {
        return Err("Only https://github.com/ links can be opened.".to_owned());
    }
    Command::new("explorer").arg(url).spawn().map(|_| ()).map_err(|e| format!("Could not open the link: {e}"))
}
