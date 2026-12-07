//! Self-update from GitHub releases. A download is installed only when its RSA-SHA256 signature verifies
//! against the embedded public key and its file version matches the release tag.
//! Sends only a generic User-Agent.

use base64::Engine;
use rsa::pkcs1v15::{Signature, VerifyingKey};
use rsa::sha2::Sha256;
use rsa::signature::Verifier;
use rsa::{BoxedUint, PublicKey};
use std::fs;
use std::io::{self, Read};
use std::path::Path;
use std::time::Duration;

const REPO: &str = "Exotic209093/ark-profile-editor";
const API: &str = "https://api.github.com/repos/Exotic209093/ark-profile-editor/releases/latest";
const DOWNLOAD_PREFIX: &str = "https://github.com/Exotic209093/ark-profile-editor/releases/download/";
pub const ASSET_NAME: &str = "ARK-Profile-Editor.exe";
const MAX_EXE_BYTES: u64 = 20 * 1024 * 1024;
const MAX_SIG_BYTES: u64 = 64 * 1024;
const MAX_API_BYTES: u64 = 1024 * 1024;
const PUBLIC_KEY_XML: &str = include_str!("update_key.xml");

/// Major, minor, build (the same three parts v1.x compares).
pub type Version = (u32, u32, u32);

#[derive(Debug, Clone)]
pub struct ReleaseInfo {
    pub version: Version,
    pub page_url: String,
    pub exe_url: Option<String>,
    pub sig_url: Option<String>,
}

pub fn format_version(v: Version) -> String {
    format!("{}.{}.{}", v.0, v.1, v.2)
}

/// Parses `X.Y[.Z[.W]]`; only the first three parts are kept.
pub fn parse_version(s: &str) -> Option<Version> {
    let parts: Vec<u32> = s.trim().split('.').map(|p| p.parse().ok()).collect::<Option<_>>()?;
    if !(2..=4).contains(&parts.len()) {
        return None;
    }
    Some((parts[0], parts[1], parts.get(2).copied().unwrap_or(0)))
}

pub fn current_version() -> Version {
    parse_version(env!("CARGO_PKG_VERSION")).unwrap_or((0, 0, 0))
}

// ---------- Signature ----------

fn xml_child(doc: &roxmltree::Document, name: &str) -> Option<Vec<u8>> {
    let text = doc.descendants().find(|n| n.has_tag_name(name))?.text()?;
    base64::engine::general_purpose::STANDARD.decode(text.trim()).ok()
}

fn public_key() -> Option<PublicKey> {
    let doc = roxmltree::Document::parse(PUBLIC_KEY_XML).ok()?;
    let n = xml_child(&doc, "Modulus")?;
    let e = xml_child(&doc, "Exponent")?;
    let to_uint = |b: &[u8]| BoxedUint::from_be_slice(b, (b.len() * 8) as u32).ok();
    PublicKey::new(to_uint(&n)?, to_uint(&e)?).ok()
}

/// `sig_file` holds the base64 text written by `tools/sign.ps1`.
pub fn verify_signature(data: &[u8], sig_file: &[u8]) -> bool {
    let check = || -> Option<()> {
        let text = std::str::from_utf8(sig_file).ok()?.trim();
        let raw = base64::engine::general_purpose::STANDARD.decode(text).ok()?;
        let signature = Signature::try_from(raw.as_slice()).ok()?;
        VerifyingKey::<Sha256>::new(public_key()?).verify(data, &signature).ok()
    };
    check().is_some()
}

// ---------- File version ----------

/// The exe's Windows FileVersion (major.minor.build) from its VS_FIXEDFILEINFO resource.
pub fn file_version_of(exe: &[u8]) -> Option<Version> {
    use pelite::pe64::{Pe, PeFile};
    let file = PeFile::from_bytes(exe).ok()?;
    let fixed = file.resources().ok()?.version_info().ok()?.fixed()?;
    let v = fixed.dwFileVersion;
    Some((u32::from(v.Major), u32::from(v.Minor), u32::from(v.Patch)))
}

// ---------- Install ----------

/// Verifies and swaps in `exe` at `target`: write `.new`, rename the running exe to `.old`, move `.new` in.
pub fn install(exe: &[u8], sig_file: &[u8], expected: Option<Version>, target: &Path) -> Result<(), String> {
    if !verify_signature(exe, sig_file) {
        return Err("The download's signature didn't match, so it wasn't installed.".to_owned());
    }
    let got = file_version_of(exe).ok_or("The download has no version information, so it wasn't installed.")?;
    if let Some(want) = expected.filter(|w| *w != got) {
        return Err(format!(
            "The download is version {}, not {}, so it wasn't installed.",
            format_version(got),
            format_version(want)
        ));
    }
    swap_in(exe, target).map_err(|e| format!("Could not install the update: {e}"))
}

fn sibling(target: &Path, suffix: &str) -> std::path::PathBuf {
    let mut name = target.as_os_str().to_owned();
    name.push(suffix);
    name.into()
}

pub fn swap_in(exe: &[u8], target: &Path) -> io::Result<()> {
    let new_path = sibling(target, ".new");
    let old_path = sibling(target, ".old");
    fs::write(&new_path, exe)?;
    if old_path.exists() {
        fs::remove_file(&old_path)?;
    }
    fs::rename(target, &old_path)?; // a running exe can be renamed
    if let Err(e) = fs::rename(&new_path, target) {
        let _ = fs::rename(&old_path, target);
        return Err(e);
    }
    Ok(())
}

/// Removes leftovers of an update. Returns true when nothing is left.
pub fn cleanup_old(target: &Path) -> bool {
    [sibling(target, ".old"), sibling(target, ".new")].iter().fold(true, |clean, p| {
        let removed = !p.exists() || fs::remove_file(p).is_ok();
        clean && removed
    })
}

/// Retries for about 15 s: right after an update the previous process may still be exiting.
pub fn cleanup_old_with_retries(target: &Path) {
    for _ in 0..15 {
        if cleanup_old(target) {
            return;
        }
        std::thread::sleep(Duration::from_secs(1));
    }
}

// ---------- Network ----------

// native-tls (Windows SChannel) with the Windows certificate store. ureq's default provider is rustls, which isn't
// compiled in here: without this explicit config the first HTTPS request panics (and panic = abort kills the app).
fn agent() -> ureq::Agent {
    use ureq::tls::{RootCerts, TlsConfig, TlsProvider};
    ureq::Agent::config_builder()
        .user_agent("ark-profile-editor")
        .timeout_global(Some(Duration::from_secs(60)))
        .tls_config(TlsConfig::builder().provider(TlsProvider::NativeTls).root_certs(RootCerts::PlatformVerifier).build())
        .build()
        .into()
}

fn download(url: &str, max_bytes: u64, accept: Option<&str>) -> Result<Vec<u8>, String> {
    let mut req = agent().get(url);
    if let Some(a) = accept {
        req = req.header("Accept", a);
    }
    let mut resp = req.call().map_err(|e| format!("Could not reach GitHub: {e}"))?;
    let mut data = Vec::new();
    resp.body_mut()
        .as_reader()
        .take(max_bytes + 1)
        .read_to_end(&mut data)
        .map_err(|e| format!("Download failed: {e}"))?;
    if data.len() as u64 > max_bytes {
        return Err("Download is larger than expected.".to_owned());
    }
    Ok(data)
}

fn asset_url(json: &serde_json::Value, suffix: &str) -> Option<String> {
    let expected_name = format!("{ASSET_NAME}{suffix}");
    json["assets"].as_array()?.iter().find_map(|a| {
        let url = a["browser_download_url"].as_str()?;
        let rest = url.strip_prefix(DOWNLOAD_PREFIX)?;
        let (tag, file) = rest.split_once('/')?;
        (!tag.is_empty() && !tag.contains('/') && file == expected_name).then(|| url.to_owned())
    })
}

pub fn parse_release(body: &[u8]) -> Option<ReleaseInfo> {
    let json: serde_json::Value = serde_json::from_slice(body).ok()?;
    let tag = json["tag_name"].as_str()?;
    let version = parse_version(tag.strip_prefix('v').unwrap_or(tag).trim_end_matches('.'))?;
    let page_url = json["html_url"]
        .as_str()
        .filter(|u| u.starts_with("https://github.com/") && u.contains("/releases/tag/"))
        .map_or_else(|| format!("https://github.com/{REPO}/releases/latest"), str::to_owned);
    Some(ReleaseInfo { version, page_url, exe_url: asset_url(&json, ""), sig_url: asset_url(&json, ".sig") })
}

pub fn fetch_latest() -> Result<Option<ReleaseInfo>, String> {
    Ok(parse_release(&download(API, MAX_API_BYTES, Some("application/vnd.github+json"))?))
}

/// Downloads, verifies and installs a release at `target`.
pub fn download_and_install(release: &ReleaseInfo, target: &Path) -> Result<(), String> {
    let (Some(exe_url), Some(sig_url)) = (&release.exe_url, &release.sig_url) else {
        return Err("This release has no signed download, so it can't be installed automatically.".to_owned());
    };
    let exe = download(exe_url, MAX_EXE_BYTES, None)?;
    let sig = download(sig_url, MAX_SIG_BYTES, None)?;
    install(&exe, &sig, Some(release.version), target)
}
