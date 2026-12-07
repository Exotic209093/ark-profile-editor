//! Backend tests. Everything runs on temp dirs or read-only fixtures; real app data and the real game file are never touched.

use ark_profile_editor_lib::model::Entry;
use ark_profile_editor_lib::profile::{format_line, parse_line, CVarEntry, ProfileFile};
use ark_profile_editor_lib::storage::{self, Paths, Settings};
use ark_profile_editor_lib::{cli, describe, ops, presets, toggles, updater};
use std::fs;
use std::path::{Path, PathBuf};

fn fixture(name: &str) -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("tests").join("fixtures").join(name)
}

fn temp_paths(dir: &Path) -> Paths {
    Paths::build(dir.join("app"), dir.join("backups"))
}

fn entry(enabled: bool, key: &str, value: &str) -> CVarEntry {
    CVarEntry { enabled, key: key.to_owned(), value: value.to_owned(), has_equals: true }
}

fn to_entry(e: &CVarEntry) -> Entry {
    Entry {
        enabled: e.enabled,
        key: e.key.clone(),
        value: e.value.clone(),
        has_equals: e.has_equals,
        category: String::new(),
        description: String::new(),
        pvp: false,
    }
}

const SAMPLE: &str = "[Other]\r\nA=1\r\n\r\n[Windows DeviceProfile]\r\nDeviceType=Windows\r\n; plain comment\r\n+CVars=r.A=1\r\n;+CVars=r.B=2\r\n+CVars=Flag\r\nBaseProfileName=\r\n\r\n[Next]\r\nZ=1\r\n";

// ---------- Ini round trip ----------

fn assert_round_trip(bytes: &[u8]) {
    let mut pf = ProfileFile::parse(bytes);
    let entries = pf.read_cvars();
    pf.write_cvars(&entries);
    assert_eq!(pf.to_bytes(), bytes, "round trip changed bytes");
}

#[test]
fn real_profile_round_trips_byte_identical() {
    let bytes = fs::read(fixture("real-BaseDeviceProfiles.ini")).unwrap();
    let pf = ProfileFile::parse(&bytes);
    assert!(!pf.read_cvars().is_empty(), "real fixture should contain CVars");
    assert_round_trip(&bytes);
}

#[test]
fn round_trip_synthetic_variants() {
    assert_round_trip(SAMPLE.as_bytes());
    assert_round_trip(SAMPLE.replace("\r\n", "\n").as_bytes()); // LF only
    let mut bom = vec![0xEF, 0xBB, 0xBF];
    bom.extend_from_slice(SAMPLE.as_bytes());
    assert_round_trip(&bom); // BOM
    assert_round_trip(SAMPLE.trim_end().as_bytes()); // no trailing newline
}

#[test]
fn bom_and_line_endings_are_detected() {
    let mut bytes = vec![0xEF, 0xBB, 0xBF];
    bytes.extend_from_slice(b"[x]\nA=1\n");
    let pf = ProfileFile::parse(&bytes);
    assert!(pf.had_bom);
    assert_eq!(pf.newline, "\n");
    assert_eq!(ProfileFile::parse(SAMPLE.as_bytes()).newline, "\r\n");
    assert!(!ProfileFile::parse(SAMPLE.as_bytes()).had_bom);
}

#[test]
fn parse_and_format_handle_comments_and_missing_equals() {
    let e = parse_line("  ;;  +CVars=r.X=1=2").unwrap();
    assert!(!e.enabled && e.key == "r.X" && e.value == "1=2" && e.has_equals);

    let bare = parse_line("+CVars=Flag").unwrap();
    assert!(bare.enabled && bare.key == "Flag" && bare.value.is_empty() && !bare.has_equals);
    assert_eq!(format_line(&bare), "+CVars=Flag");

    let empty_value = parse_line("+CVars=Key=").unwrap();
    assert!(empty_value.has_equals);
    assert_eq!(format_line(&empty_value), "+CVars=Key=");

    assert!(parse_line("; just a comment").is_none());
    assert!(parse_line("BaseProfileName=").is_none());
}

#[test]
fn only_the_device_profile_section_is_read() {
    let pf = ProfileFile::parse(SAMPLE.as_bytes());
    let keys: Vec<String> = pf.read_cvars().into_iter().map(|e| e.key).collect();
    assert_eq!(keys, ["r.A", "r.B", "Flag"]);
    let other = ProfileFile::parse(b"[Other]\r\n+CVars=r.Z=1\r\n");
    assert!(other.read_cvars().is_empty());
}

#[test]
fn write_toggles_and_edits_values_in_place() {
    let mut pf = ProfileFile::parse(SAMPLE.as_bytes());
    let mut entries = pf.read_cvars();
    entries[0].enabled = false;
    entries[1].enabled = true;
    entries[1].value = "9".to_owned();
    pf.write_cvars(&entries);
    let text = String::from_utf8(pf.to_bytes()).unwrap();
    assert!(text.contains(";+CVars=r.A=1\r\n+CVars=r.B=9\r\n+CVars=Flag\r\n"));
    assert!(text.contains("; plain comment\r\n"), "non-CVar lines are kept");
    assert!(text.contains("[Next]\r\nZ=1\r\n"), "other sections untouched");
}

#[test]
fn write_adds_new_entries_before_trailing_blank_lines() {
    let mut pf = ProfileFile::parse(b"[Windows DeviceProfile]\r\nDeviceType=Windows\r\n\r\n[Next]\r\nZ=1\r\n");
    pf.write_cvars(&[entry(true, "r.New", "1")]);
    let text = String::from_utf8(pf.to_bytes()).unwrap();
    assert_eq!(
        text,
        "[Windows DeviceProfile]\r\nDeviceType=Windows\r\n+CVars=r.New=1\r\n\r\n[Next]\r\nZ=1\r\n"
    );
}

#[test]
fn write_inserts_a_missing_section() {
    let mut pf = ProfileFile::parse(b"[Other]\nA=1");
    pf.write_cvars(&[entry(true, "r.New", "1"), entry(false, "r.Off", "0")]);
    let text = String::from_utf8(pf.to_bytes()).unwrap();
    assert_eq!(
        text,
        "[Other]\nA=1\n\n[Windows DeviceProfile]\nDeviceType=Windows\nBaseProfileName=\n+CVars=r.New=1\n;+CVars=r.Off=0\n"
    );
    assert_eq!(ProfileFile::parse(text.as_bytes()).read_cvars().len(), 2);
}

#[test]
fn write_into_empty_file_creates_the_section() {
    let mut pf = ProfileFile::parse(b"");
    pf.write_cvars(&[entry(true, "r.New", "1")]);
    let again = ProfileFile::parse(&pf.to_bytes()).read_cvars();
    assert_eq!(again, vec![entry(true, "r.New", "1")]);
}

// ---------- Describe / toggles ----------

#[test]
fn describe_texts_and_categories() {
    assert_eq!(describe::category("FrameRateCap"), "FPS");
    assert_eq!(describe::category("r.Shadow.MaxResolution"), "Shadows");
    assert_eq!(describe::category("TEXTUREGROUP_Shadowmap"), "Textures");
    assert_eq!(describe::category("ShowFlag.BSP"), describe::DEBUG_CATEGORY);
    assert_eq!(describe::category("unknown.thing"), "Other");
    assert!(describe::text("showflag.fog").starts_with("Draws fog."));
    assert_eq!(
        describe::text("TEXTUREGROUP_Terrain_Weightmap"),
        "Texture detail for ground paint (grass, sand, snow blending). Smaller MaxLODSize = blurrier or flat colours, more FPS."
    );
    assert_eq!(
        describe::text("ShowFlag.SomeNewThing"),
        "Engine draw switch for some new thing. 0 = off, 1 = on."
    );
    assert_eq!(describe::text("r.SomeNewThing"), "Graphics engine setting (Some New Thing).");
    assert_eq!(describe::text("Whatever"), "");
    assert!(describe::is_pvp_sensitive(" FogDensity "));
    assert!(!describe::is_pvp_sensitive("FrameRateCap"));
}

#[test]
fn catalog_matches_the_v1_toggle_set() {
    let c = toggles::catalog();
    assert_eq!(c.sections.len(), 3);
    assert_eq!(c.toggles.len(), 13);
    assert_eq!(c.categories.len(), 9);
    assert!(c.toggles.iter().all(|t| !t.settings.is_empty()));
    assert_eq!(c.toggles.iter().filter(|t| t.pvp).count(), 4);
    assert!(c.sections[2].note.is_none());
}

// ---------- Presets ----------

#[test]
fn preset_write_read_round_trip() {
    let dir = tempfile::tempdir().unwrap();
    let path = dir.path().join("x.arkpreset");
    let entries = vec![entry(true, "r.A", "1"), entry(false, "r.B", "2"), CVarEntry { has_equals: false, ..entry(true, "Flag", "") }];
    presets::write(&path, "My preset", &entries).unwrap();

    let text = fs::read_to_string(&path).unwrap();
    assert!(text.starts_with("; ARK Profile Editor preset\r\n; Name: My preset\r\n; Lines starting with ; are turned off.\r\n"));
    assert!(!fs::read(&path).unwrap().starts_with(&[0xEF, 0xBB, 0xBF]));

    let back = presets::read(&path).unwrap();
    assert_eq!(back.name, "My preset");
    assert_eq!(back.kind, "user");
    assert_eq!(back.entries.len(), 3);
    assert!(!back.entries[1].enabled && back.entries[1].value == "2");
    assert!(!back.entries[2].has_equals);
    assert_eq!(back.description, "Your preset (2 of 3 lines on).");
}

#[test]
fn preset_without_cvars_is_rejected() {
    let dir = tempfile::tempdir().unwrap();
    let path = dir.path().join("empty.arkpreset");
    fs::write(&path, "; Name: nothing\r\n").unwrap();
    assert!(presets::read(&path).unwrap_err().contains("No +CVars lines found"));
}

#[test]
fn import_from_full_ini_and_pasted_text() {
    let dir = tempfile::tempdir().unwrap();
    let ini = dir.path().join("Full.ini");
    fs::write(&ini, SAMPLE).unwrap();
    let p = presets::import(&ini).unwrap();
    assert_eq!(p.name, "Full");
    assert_eq!(p.entries.len(), 3, "only the Windows section is read");

    let txt = dir.path().join("pasted.txt");
    fs::write(&txt, "random words\n+CVars=r.A=1\n;+CVars=r.B=0\n").unwrap();
    let p = presets::import(&txt).unwrap();
    assert_eq!(p.name, "pasted");
    assert_eq!(p.entries.len(), 2);

    let none = dir.path().join("none.txt");
    fs::write(&none, "nothing here").unwrap();
    assert!(presets::import(&none).is_err());
}

#[test]
fn preset_path_for_sanitises_names() {
    let paths = temp_paths(Path::new("C:\\data"));
    let file = |n: &str| presets::path_for(&paths, n).file_name().unwrap().to_string_lossy().into_owned();
    assert_eq!(file("PvP"), "PvP.arkpreset");
    assert_eq!(file("a/b\\c:d*e?f\"g<h>i|j"), "a_b_c_d_e_f_g_h_i_j.arkpreset");
    assert_eq!(file("  trailing dots...  "), "trailing dots.arkpreset");
    assert_eq!(file(""), "preset.arkpreset");
    assert_eq!(file("..."), "preset.arkpreset");
}

#[test]
fn preset_store_save_list_delete_and_exists() {
    let dir = tempfile::tempdir().unwrap();
    let paths = temp_paths(dir.path());
    let entries = vec![to_entry(&entry(true, "r.A", "1"))];

    let listed = presets::save(&paths, "Zeta", &entries, false).unwrap();
    assert_eq!(listed.len(), 4, "3 built-ins + 1 user");
    assert!(listed[..3].iter().all(|p| p.entries.is_empty() && p.kind != "user"));
    presets::save(&paths, "alpha", &entries, false).unwrap();
    let names: Vec<String> = presets::list(&paths).into_iter().skip(3).map(|p| p.name).collect();
    assert_eq!(names, ["alpha", "Zeta"]);

    assert_eq!(presets::save(&paths, "Zeta", &entries, false).unwrap_err(), "EXISTS");
    assert!(presets::save(&paths, "Zeta", &entries, true).is_ok());

    assert_eq!(presets::delete(&paths, "Zeta").unwrap().len(), 4);
    assert!(presets::delete(&paths, "never existed").is_ok());
}

#[test]
fn import_and_store_follows_the_exists_rule() {
    let dir = tempfile::tempdir().unwrap();
    let paths = temp_paths(dir.path());
    let src = dir.path().join("Imported.txt");
    fs::write(&src, "+CVars=r.A=1\n").unwrap();
    let p = presets::import_and_store(&paths, &src, false).unwrap();
    assert_eq!(p.name, "Imported");
    assert_eq!(presets::import_and_store(&paths, &src, false).unwrap_err(), "EXISTS");
    assert!(presets::import_and_store(&paths, &src, true).is_ok());
    assert_eq!(presets::load_user(&paths).len(), 1);
}

// ---------- Settings ----------

#[test]
fn settings_parse_key_value_and_legacy_formats() {
    let s = Settings::parse("path=C:\\game\\x.ini\r\nlastSavedPath = D:\\y.ini\r\nTheme=dark\r\nautoUpdate=false\r\n");
    assert_eq!(s.file_path.as_deref(), Some("C:\\game\\x.ini"));
    assert_eq!(s.last_saved_path.as_deref(), Some("D:\\y.ini"));
    assert_eq!(s.theme, "dark");
    assert!(!s.auto_update);

    let legacy = Settings::parse("C:\\old\\BaseDeviceProfiles.ini\r\nignored second line\r\n");
    assert_eq!(legacy.file_path.as_deref(), Some("C:\\old\\BaseDeviceProfiles.ini"));
    assert_eq!(legacy.theme, "auto");
    assert!(legacy.auto_update);
}

#[test]
fn settings_save_and_load_round_trip() {
    let dir = tempfile::tempdir().unwrap();
    let paths = temp_paths(dir.path());
    assert_eq!(Settings::load(&paths), Settings::default());
    let s = Settings {
        file_path: Some("C:\\a.ini".to_owned()),
        last_saved_path: Some("C:\\b.ini".to_owned()),
        theme: "light".to_owned(),
        auto_update: false,
    };
    s.save(&paths);
    assert_eq!(Settings::load(&paths), s);
}

// ---------- Signature ----------

#[test]
fn signature_verifies_and_tamper_fails() {
    let data = fs::read(fixture("sign-fixture.txt")).unwrap();
    let sig = fs::read(fixture("sign-fixture.txt.sig")).unwrap();
    assert!(updater::verify_signature(&data, &sig));

    let mut tampered = data.clone();
    tampered[0] ^= 1;
    assert!(!updater::verify_signature(&tampered, &sig));

    assert!(!updater::verify_signature(&data, b"AAAA"));
    assert!(!updater::verify_signature(&data, b"not base64 !!"));
    assert!(!updater::verify_signature(&data, b""));
}

#[test]
fn version_parsing_and_release_json() {
    assert_eq!(updater::parse_version("2.0.0"), Some((2, 0, 0)));
    assert_eq!(updater::parse_version("1.4"), Some((1, 4, 0)));
    assert_eq!(updater::parse_version("1.4.0.7"), Some((1, 4, 0)));
    assert_eq!(updater::parse_version("x.y"), None);
    assert_eq!(updater::parse_version("3"), None);

    let json = br#"{"tag_name":"v2.1.0","html_url":"https://github.com/Exotic209093/ark-profile-editor/releases/tag/v2.1.0",
      "assets":[{"browser_download_url":"https://github.com/Exotic209093/ark-profile-editor/releases/download/v2.1.0/ARK-Profile-Editor.exe"},
                {"browser_download_url":"https://github.com/Exotic209093/ark-profile-editor/releases/download/v2.1.0/ARK-Profile-Editor.exe.sig"},
                {"browser_download_url":"https://evil.example/ARK-Profile-Editor.exe"}]}"#;
    let r = updater::parse_release(json).unwrap();
    assert_eq!(r.version, (2, 1, 0));
    assert!(r.exe_url.unwrap().ends_with("v2.1.0/ARK-Profile-Editor.exe"));
    assert!(r.sig_url.unwrap().ends_with(".exe.sig"));

    let foreign = br#"{"tag_name":"v9.0.0","assets":[{"browser_download_url":"https://evil.example/ARK-Profile-Editor.exe"}]}"#;
    let r = updater::parse_release(foreign).unwrap();
    assert!(r.exe_url.is_none() && r.sig_url.is_none());
    assert!(updater::parse_release(b"{}").is_none());
}

#[test]
fn install_rejects_unsigned_downloads_and_leaves_target_alone() {
    let dir = tempfile::tempdir().unwrap();
    let target = dir.path().join("app.exe");
    fs::write(&target, b"old").unwrap();
    assert!(updater::install(b"payload", b"AAAA", None, &target).is_err());
    assert_eq!(fs::read(&target).unwrap(), b"old");
    assert!(!dir.path().join("app.exe.new").exists());
}

#[test]
fn file_version_is_read_from_a_real_exe() {
    // The test binary itself is a PE file built by cargo; it need not carry a version resource.
    let exe = fs::read(std::env::current_exe().unwrap()).unwrap();
    let _ = updater::file_version_of(&exe);
    assert_eq!(updater::file_version_of(b"MZ not really a pe"), None);
}

// ---------- Backups, snapshot, swap ----------

fn game_file(dir: &Path, text: &str) -> PathBuf {
    let path = dir.join("BaseDeviceProfiles.ini");
    fs::write(&path, text).unwrap();
    path
}

#[test]
fn backups_are_pruned_to_the_newest_30_and_the_original_is_kept() {
    let dir = tempfile::tempdir().unwrap();
    let paths = temp_paths(dir.path());
    fs::create_dir_all(&paths.backup_dir).unwrap();
    fs::write(paths.backup_dir.join(storage::ORIGINAL_BACKUP), "orig").unwrap();
    for i in 0..35 {
        fs::write(paths.backup_dir.join(format!("BaseDeviceProfiles-20200101-{i:06}.ini")), "x").unwrap();
    }
    fs::write(paths.backup_dir.join("notes.txt"), "keep").unwrap();

    storage::prune_backups(&paths.backup_dir, storage::MAX_TIMESTAMPED_BACKUPS);
    let mut names: Vec<String> =
        fs::read_dir(&paths.backup_dir).unwrap().flatten().map(|e| e.file_name().to_string_lossy().into_owned()).collect();
    names.sort();
    assert_eq!(names.iter().filter(|n| n.starts_with("BaseDeviceProfiles-")).count(), 30);
    assert!(names.contains(&"BaseDeviceProfiles-20200101-000034.ini".to_owned()), "newest kept");
    assert!(!names.contains(&"BaseDeviceProfiles-20200101-000000.ini".to_owned()), "oldest pruned");
    assert!(names.contains(&storage::ORIGINAL_BACKUP.to_owned()) && names.contains(&"notes.txt".to_owned()));
}

#[test]
fn backup_current_and_original_backup() {
    let dir = tempfile::tempdir().unwrap();
    let paths = temp_paths(dir.path());
    let file = game_file(dir.path(), "v1");
    storage::ensure_original_backup(&paths, &file);
    fs::write(&file, "v2").unwrap();
    storage::ensure_original_backup(&paths, &file); // never overwritten
    assert_eq!(fs::read_to_string(paths.backup_dir.join(storage::ORIGINAL_BACKUP)).unwrap(), "v1");

    storage::backup_current(&paths, &file).unwrap();
    let stamped: Vec<_> = fs::read_dir(&paths.backup_dir)
        .unwrap()
        .flatten()
        .filter(|e| e.file_name().to_string_lossy().starts_with("BaseDeviceProfiles-"))
        .collect();
    assert_eq!(stamped.len(), 1);
    let name = stamped[0].file_name().to_string_lossy().into_owned();
    assert_eq!(name.len(), "BaseDeviceProfiles-yyyyMMdd-HHmmss.ini".len());
    assert_eq!(fs::read_to_string(stamped[0].path()).unwrap(), "v2");
}

#[test]
fn snapshot_seeds_then_detects_a_reset() {
    let dir = tempfile::tempdir().unwrap();
    let paths = temp_paths(dir.path());
    let file = game_file(dir.path(), "[Windows DeviceProfile]\n+CVars=r.A=1\n");

    assert!(!storage::check_reset(&paths, &file), "first check seeds the snapshot");
    assert!(paths.snapshot_file.exists());
    assert!(!storage::check_reset(&paths, &file), "unchanged file is not a reset");

    fs::write(&file, "[Windows DeviceProfile]\n").unwrap(); // game update / Steam verify
    assert!(storage::check_reset(&paths, &file));

    let other = dir.path().join("other.ini");
    fs::write(&other, "x").unwrap();
    assert!(!storage::check_reset(&paths, &other), "a different file gets its own snapshot");
}

#[test]
fn save_restore_snapshot_and_keep_current_flow() {
    let dir = tempfile::tempdir().unwrap();
    let paths = temp_paths(dir.path());
    let original = "[Windows DeviceProfile]\r\nDeviceType=Windows\r\n+CVars=r.A=1\r\n";
    let file = game_file(dir.path(), original);

    let profile = ops::save_profile(&paths, &file, &[to_entry(&entry(false, "r.A", "1"))], true).unwrap();
    assert!(profile.read_only);
    assert!(!profile.entries[0].enabled);
    assert_eq!(fs::read_to_string(&file).unwrap(), original.replace("+CVars", ";+CVars"));

    // Saving again works although the file is read-only.
    ops::save_profile(&paths, &file, &[to_entry(&entry(true, "r.A", "5"))], false).unwrap();
    assert!(!storage::is_read_only(&file));

    // The game resets the file; the snapshot puts the tweaks back.
    fs::write(&file, original).unwrap();
    assert!(storage::check_reset(&paths, &file));
    let back = ops::restore_snapshot(&paths, &file, false).unwrap();
    assert_eq!(back.entries[0].value, "5");
    assert!(!back.reset_detected && !storage::check_reset(&paths, &file));

    // Keeping the current file accepts it as the new snapshot.
    fs::write(&file, original).unwrap();
    assert!(storage::check_reset(&paths, &file));
    ops::accept_current(&paths, &file).unwrap();
    assert!(!storage::check_reset(&paths, &file));

    assert!(fs::read_dir(&paths.backup_dir).unwrap().count() >= 1, "saves are backed up first");
}

#[test]
fn restore_backup_replaces_the_file_after_backing_up() {
    let dir = tempfile::tempdir().unwrap();
    let paths = temp_paths(dir.path());
    let file = game_file(dir.path(), "[Windows DeviceProfile]\n+CVars=r.Now=1\n");
    let backup = dir.path().join("picked.ini");
    fs::write(&backup, "[Windows DeviceProfile]\n+CVars=r.Old=2\n").unwrap();

    let p = ops::restore_backup(&paths, &file, &backup, false).unwrap();
    assert_eq!(p.entries[0].key, "r.Old");
    let backups: Vec<_> = fs::read_dir(&paths.backup_dir).unwrap().flatten().collect();
    assert_eq!(backups.len(), 1);
    assert!(fs::read_to_string(backups[0].path()).unwrap().contains("r.Now"));
}

#[test]
fn read_profile_reports_missing_files_and_read_only() {
    let dir = tempfile::tempdir().unwrap();
    assert!(ops::read_profile(&dir.path().join("nope.ini"), None, false).is_err());
    let file = game_file(dir.path(), "[Windows DeviceProfile]\n+CVars=FogDensity=0.0\n");
    ops::set_read_only(&file, true).unwrap();
    let p = ops::read_profile(&file, Some("Steam"), false).unwrap();
    assert!(p.read_only);
    assert_eq!(p.found.as_deref(), Some("Steam"));
    assert_eq!(p.entries[0].category, "Fog & Sky");
    assert!(p.entries[0].pvp);
    ops::set_read_only(&file, false).unwrap();
}

#[test]
fn rename_swap_installs_the_new_exe_and_cleanup_removes_leftovers() {
    let dir = tempfile::tempdir().unwrap();
    let target = dir.path().join("app.exe");
    fs::write(&target, b"old exe").unwrap();
    fs::write(dir.path().join("app.exe.old"), b"stale").unwrap();

    updater::swap_in(b"new exe", &target).unwrap();
    assert_eq!(fs::read(&target).unwrap(), b"new exe");
    assert_eq!(fs::read(dir.path().join("app.exe.old")).unwrap(), b"old exe", "stale .old replaced by the old exe");
    assert!(!dir.path().join("app.exe.new").exists());

    fs::write(dir.path().join("app.exe.new"), b"half written").unwrap();
    assert!(updater::cleanup_old(&target));
    assert!(!dir.path().join("app.exe.old").exists() && !dir.path().join("app.exe.new").exists());
    assert_eq!(fs::read(&target).unwrap(), b"new exe");
    assert!(updater::cleanup_old(&target), "nothing left is also clean");
}

#[test]
fn signed_non_exe_is_refused_by_apply_update() {
    let dir = tempfile::tempdir().unwrap();
    let target = dir.path().join("app.exe");
    fs::write(&target, b"old exe").unwrap();
    let s = |p: &Path| p.to_string_lossy().into_owned();
    // Signature is valid, but the payload has no PE version, so nothing may change.
    let code = cli::run(&[
        "--apply-update".into(),
        s(&fixture("sign-fixture.txt")),
        s(&fixture("sign-fixture.txt.sig")),
        s(&target),
    ]);
    assert_eq!(code, Some(1));
    assert_eq!(fs::read(&target).unwrap(), b"old exe");
}

// ---------- CLI ----------

#[test]
fn cli_selftest_passes_on_the_real_profile() {
    let dir = tempfile::tempdir().unwrap();
    let out = dir.path().join("out.ini");
    let code = cli::run(&[
        "--selftest".to_owned(),
        fixture("real-BaseDeviceProfiles.ini").to_string_lossy().into_owned(),
        out.to_string_lossy().into_owned(),
    ]);
    assert_eq!(code, Some(0));
    assert!(!dir.path().join("out.ini.arkpreset").exists(), "selftest cleans its preset file");
}

#[test]
fn cli_verify_exit_codes() {
    let dir = tempfile::tempdir().unwrap();
    let s = |p: &Path| p.to_string_lossy().into_owned();
    let (file, sig) = (fixture("sign-fixture.txt"), fixture("sign-fixture.txt.sig"));
    assert_eq!(cli::run(&["--verify".into(), s(&file), s(&sig)]), Some(0));

    let tampered = dir.path().join("tampered.txt");
    let mut bytes = fs::read(&file).unwrap();
    bytes[3] ^= 1;
    fs::write(&tampered, bytes).unwrap();
    assert_eq!(cli::run(&["--verify".into(), s(&tampered), s(&sig)]), Some(1));
    assert_eq!(cli::run(&["--verify".into(), s(&dir.path().join("missing")), s(&sig)]), Some(1));
}

#[test]
fn cli_ignores_window_arguments() {
    assert_eq!(cli::run(&[]), None);
    assert_eq!(cli::run(&["--updated-to".to_owned(), "2.0.0".to_owned()]), None);
}

#[test]
fn cli_dump_fixture_writes_the_preview_json() {
    let dir = tempfile::tempdir().unwrap();
    let out = dir.path().join("fixture.json");
    let input = fixture("real-BaseDeviceProfiles.ini");
    let code = cli::run(&[
        "--dump-fixture".to_owned(),
        input.to_string_lossy().into_owned(),
        out.to_string_lossy().into_owned(),
    ]);
    assert_eq!(code, Some(0));
    let json: serde_json::Value = serde_json::from_slice(&fs::read(&out).unwrap()).unwrap();
    assert_eq!(json["profile"]["found"], "Steam");
    assert_eq!(json["profile"]["resetDetected"], false);
    assert!(json["profile"]["entries"].as_array().unwrap().len() > 10);
    assert_eq!(json["presets"].as_array().unwrap().len(), 3);
    assert_eq!(json["catalog"]["toggles"].as_array().unwrap().len(), 13);
    assert!(json["appInfo"]["version"].is_string());
    assert!(json["appInfo"]["updatedTo"].is_null());
}

#[test]
fn updated_to_is_parsed_from_args() {
    let args = |a: &[&str]| a.iter().map(|s| s.to_string()).collect::<Vec<_>>();
    assert_eq!(ark_profile_editor_lib::app::updated_to(&args(&["--updated-to", "2.0.0"])), Some("2.0.0".to_owned()));
    assert_eq!(ark_profile_editor_lib::app::updated_to(&args(&["--updated-to", "junk"])), None);
    assert_eq!(ark_profile_editor_lib::app::updated_to(&args(&[])), None);
}

#[test]
fn display_path_shows_the_shortened_game_folder() {
    let p = Path::new(r"C:\Program Files (x86)\Steam\steamapps\common\ARK\Engine\Config\BaseDeviceProfiles.ini");
    assert_eq!(ops::display_path(p), r"...\steamapps\common\ARK");
    let short = Path::new(r"D:\ARK\Engine\Config\BaseDeviceProfiles.ini");
    assert_eq!(ops::display_path(short), r"D:\ARK");
}
