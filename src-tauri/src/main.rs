#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

fn main() {
    let args: Vec<String> = std::env::args().skip(1).collect();
    if let Some(code) = ark_profile_editor_lib::cli::run(&args) {
        std::process::exit(code);
    }
    ark_profile_editor_lib::run();
}
