//! JSON types shared with the front end (camelCase).

use crate::describe;
use crate::profile::CVarEntry;
use serde::{Deserialize, Serialize};

fn yes() -> bool {
    true
}

/// An entry as the front end sees it. Only the first four fields are read back from the front end.
#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct Entry {
    pub enabled: bool,
    pub key: String,
    #[serde(default)]
    pub value: String,
    #[serde(default = "yes")]
    pub has_equals: bool,
    #[serde(default)]
    pub category: String,
    #[serde(default)]
    pub description: String,
    #[serde(default)]
    pub pvp: bool,
}

impl From<&CVarEntry> for Entry {
    fn from(e: &CVarEntry) -> Entry {
        Entry {
            enabled: e.enabled,
            key: e.key.clone(),
            value: e.value.clone(),
            has_equals: e.has_equals,
            category: describe::category(&e.key).to_owned(),
            description: describe::text(&e.key),
            pvp: describe::is_pvp_sensitive(&e.key),
        }
    }
}

impl Entry {
    /// Trims like the WinForms grid did; rows with an empty key are dropped by the caller.
    pub fn to_cvar(&self) -> CVarEntry {
        CVarEntry {
            enabled: self.enabled,
            key: self.key.trim().to_owned(),
            value: self.value.trim().to_owned(),
            has_equals: self.has_equals,
        }
    }
}

pub fn to_cvars(entries: &[Entry]) -> Vec<CVarEntry> {
    entries.iter().map(Entry::to_cvar).filter(|e| !e.key.is_empty()).collect()
}

pub fn to_entries(entries: &[CVarEntry]) -> Vec<Entry> {
    entries.iter().map(Entry::from).collect()
}

#[derive(Clone, Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Profile {
    pub path: String,
    pub display_path: String,
    pub entries: Vec<Entry>,
    pub read_only: bool,
    pub reset_detected: bool,
    pub found: Option<String>,
}

#[derive(Clone, Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Toggle {
    pub title: String,
    pub description: String,
    pub section: String,
    pub pvp: bool,
    pub settings: Vec<(String, String)>,
}

#[derive(Clone, Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Section {
    pub title: String,
    pub note: Option<String>,
    pub pvp: bool,
}

#[derive(Clone, Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Catalog {
    pub sections: Vec<Section>,
    pub toggles: Vec<Toggle>,
    pub categories: Vec<String>,
}

#[derive(Clone, Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Preset {
    pub name: String,
    pub kind: String,
    pub description: String,
    pub entries: Vec<Entry>,
}

#[derive(Clone, Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct AppInfo {
    pub version: String,
    pub monitor_hz: u32,
    pub theme: String,
    pub auto_update: bool,
    pub updated_to: Option<String>,
}

#[derive(Clone, Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Release {
    pub version: String,
    pub page_url: String,
}

#[derive(Clone, Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct KeyInfo {
    pub category: String,
    pub description: String,
    pub pvp: bool,
}
