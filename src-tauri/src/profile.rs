//! Byte-faithful reader/writer for the `+CVars` lines of `[Windows DeviceProfile]`.

use regex::Regex;
use std::sync::OnceLock;

pub const SECTION_NAME: &str = "[Windows DeviceProfile]";

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct CVarEntry {
    pub enabled: bool,
    pub key: String,
    pub value: String,
    pub has_equals: bool,
}

#[derive(Clone, Debug)]
pub struct ProfileFile {
    pub lines: Vec<String>,
    pub newline: &'static str,
    pub had_bom: bool,
}

fn cvar_re() -> &'static Regex {
    static RE: OnceLock<Regex> = OnceLock::new();
    RE.get_or_init(|| Regex::new(r"^\s*(;+\s*)?\+CVars=(.*)$").expect("static regex"))
}

impl ProfileFile {
    pub fn parse(bytes: &[u8]) -> ProfileFile {
        let had_bom = bytes.starts_with(&[0xEF, 0xBB, 0xBF]);
        let body = if had_bom { &bytes[3..] } else { bytes };
        let text = String::from_utf8_lossy(body);
        let newline = if text.contains("\r\n") { "\r\n" } else { "\n" };
        let lines = text.replace("\r\n", "\n").split('\n').map(str::to_owned).collect();
        ProfileFile { lines, newline, had_bom }
    }

    pub fn load(path: &std::path::Path) -> std::io::Result<ProfileFile> {
        Ok(Self::parse(&std::fs::read(path)?))
    }

    pub fn to_bytes(&self) -> Vec<u8> {
        let mut out = Vec::new();
        if self.had_bom {
            out.extend_from_slice(&[0xEF, 0xBB, 0xBF]);
        }
        out.extend_from_slice(self.lines.join(self.newline).as_bytes());
        out
    }

    pub fn save(&self, path: &std::path::Path) -> std::io::Result<()> {
        std::fs::write(path, self.to_bytes())
    }

    /// (header index or None, exclusive end of the section)
    fn find_section(&self) -> (Option<usize>, usize) {
        let mut start = None;
        for (i, line) in self.lines.iter().enumerate() {
            let t = line.trim();
            match start {
                None if t.eq_ignore_ascii_case(SECTION_NAME) => start = Some(i),
                Some(_) if t.starts_with('[') => return (start, i),
                _ => {}
            }
        }
        (start, self.lines.len())
    }

    pub fn read_cvars(&self) -> Vec<CVarEntry> {
        let (start, end) = self.find_section();
        match start {
            Some(s) => self.lines[s + 1..end].iter().filter_map(|l| parse_line(l)).collect(),
            None => Vec::new(),
        }
    }

    pub fn write_cvars(&mut self, entries: &[CVarEntry]) {
        let (mut start, mut end) = self.find_section();
        if start.is_none() {
            self.append_empty_section();
            (start, end) = self.find_section();
        }
        let Some(s) = start else { return };

        let mut kept: Vec<String> = Vec::new();
        let mut insert_at: Option<usize> = None;
        for line in &self.lines[s + 1..end] {
            if cvar_re().is_match(line) {
                insert_at.get_or_insert(kept.len());
            } else {
                kept.push(line.clone());
            }
        }
        let at = insert_at.unwrap_or_else(|| {
            let mut i = kept.len();
            while i > 0 && kept[i - 1].trim().is_empty() {
                i -= 1;
            }
            i
        });
        kept.splice(at..at, entries.iter().map(format_line));
        self.lines.splice(s + 1..end, kept);
    }

    fn append_empty_section(&mut self) {
        if self.lines.last().is_some_and(|l| !l.trim().is_empty()) {
            self.lines.push(String::new());
        }
        self.lines.push(SECTION_NAME.to_owned());
        self.lines.push("DeviceType=Windows".to_owned());
        self.lines.push("BaseProfileName=".to_owned());
        self.lines.push(String::new());
    }
}

/// Parses `+CVars=Key=Value` or `;+CVars=Key=Value` (turned off). `None` for any other line.
pub fn parse_line(line: &str) -> Option<CVarEntry> {
    let caps = cvar_re().captures(line)?;
    let body = caps.get(2).map_or("", |m| m.as_str());
    let enabled = caps.get(1).is_none();
    Some(match body.split_once('=') {
        Some((k, v)) => CVarEntry { enabled, key: k.to_owned(), value: v.to_owned(), has_equals: true },
        None => CVarEntry { enabled, key: body.to_owned(), value: String::new(), has_equals: false },
    })
}

pub fn format_line(x: &CVarEntry) -> String {
    let mut line = format!("{}+CVars={}", if x.enabled { "" } else { ";" }, x.key);
    if x.has_equals || !x.value.is_empty() {
        line.push('=');
        line.push_str(&x.value);
    }
    line
}
