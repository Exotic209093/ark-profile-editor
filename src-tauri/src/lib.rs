pub mod app;
pub mod cli;
mod commands;
pub mod describe;
pub mod game;
pub mod locator;
pub mod model;
pub mod ops;
pub mod presets;
pub mod profile;
pub mod storage;
pub mod toggles;
pub mod updater;

use std::time::Duration;
use tauri::Emitter;

/// Emits `game-state` once at start and whenever ARK starts or stops.
fn spawn_game_watcher(handle: tauri::AppHandle) {
    std::thread::spawn(move || {
        let mut last: Option<bool> = None;
        loop {
            let running = game::is_running();
            if last != Some(running) {
                last = Some(running);
                let _ = handle.emit("game-state", serde_json::json!({ "running": running }));
            }
            std::thread::sleep(Duration::from_secs(1));
        }
    });
}

pub fn run() {
    let result = tauri::Builder::default()
        .plugin(tauri_plugin_dialog::init())
        .invoke_handler(tauri::generate_handler![
            commands::app_info,
            commands::catalog,
            commands::describe_key,
            commands::initial_profile,
            commands::find_profile,
            commands::load_profile,
            commands::pick_profile,
            commands::save_profile,
            commands::set_read_only,
            commands::check_reset,
            commands::restore_snapshot,
            commands::accept_current,
            commands::restore_backup,
            commands::open_folder,
            commands::launch_game,
            commands::game_running,
            commands::list_presets,
            commands::save_preset,
            commands::delete_preset,
            commands::pick_import,
            commands::import_preset,
            commands::export_preset,
            commands::set_theme,
            commands::set_auto_update,
            commands::check_update,
            commands::install_update,
            commands::restart_after_update,
            commands::open_url,
        ])
        .setup(|tauri_app| {
            let exe = app::exe_path();
            std::thread::spawn(move || updater::cleanup_old_with_retries(&exe));
            spawn_game_watcher(tauri_app.handle().clone());
            Ok(())
        })
        .run(tauri::generate_context!());
    if let Err(e) = result {
        eprintln!("ARK Profile Editor failed to start: {e}");
        std::process::exit(1);
    }
}
