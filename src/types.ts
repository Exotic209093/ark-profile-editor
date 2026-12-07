// Shapes shared with the Rust side. See docs/ARCHITECTURE.md.

export type Entry = {
  enabled: boolean;
  key: string;
  value: string;
  hasEquals: boolean;
  category: string;
  description: string;
  pvp: boolean;
};

export type Profile = {
  path: string;
  displayPath: string;
  entries: Entry[];
  readOnly: boolean;
  resetDetected: boolean;
  found: string | null;
};

export type Toggle = {
  title: string;
  description: string;
  section: string;
  pvp: boolean;
  settings: [string, string][];
};

export type Section = { title: string; note: string | null; pvp: boolean };
export type Catalog = { sections: Section[]; toggles: Toggle[]; categories: string[] };
export type PresetKind = "vanilla" | "safe" | "max" | "user";
export type Preset = { name: string; kind: PresetKind; description: string; entries: Entry[] };
export type ThemeMode = "auto" | "light" | "dark";

export type AppInfo = {
  version: string;
  monitorHz: number;
  theme: ThemeMode;
  autoUpdate: boolean;
  updatedTo: string | null;
};

export type Release = { version: string; pageUrl: string };
export type KeyInfo = { category: string; description: string; pvp: boolean };
export type ToggleState = "on" | "off" | "partial";
