// Editing logic, ported from the v1.x window. Pure functions over the entry list.
import type { Catalog, Entry, KeyInfo, Preset, Toggle, ToggleState } from "./types";

function sameValue(a: string, b: string): boolean {
  const x = a.trim();
  const y = b.trim();
  if (x.toLowerCase() === y.toLowerCase()) return true;
  const nx = Number(x);
  const ny = Number(y);
  return x !== "" && y !== "" && Number.isFinite(nx) && Number.isFinite(ny) && Math.abs(nx - ny) < 1e-9;
}

export function findEntry(entries: Entry[], key: string): Entry | undefined {
  const k = key.trim().toLowerCase();
  return entries.find((e) => e.key.trim().toLowerCase() === k);
}

export function toggleState(entries: Entry[], toggle: Toggle): ToggleState {
  let matched = 0;
  for (const [key, value] of toggle.settings) {
    const e = findEntry(entries, key);
    if (e && e.enabled && sameValue(e.value, value)) matched++;
  }
  if (matched === toggle.settings.length) return "on";
  return matched === 0 ? "off" : "partial";
}

// Sets a line on (adding it if missing). describe() fills in category/description for new lines.
export function setLine(entries: Entry[], key: string, value: string, describe: (key: string) => KeyInfo): void {
  const e = findEntry(entries, key);
  if (e) {
    e.value = value;
    e.enabled = true;
    return;
  }
  entries.push({ enabled: true, key, value, hasEquals: true, ...describe(key) });
}

export function setToggle(entries: Entry[], toggle: Toggle, on: boolean, describe: (key: string) => KeyInfo): void {
  for (const [key, value] of toggle.settings) {
    if (on) setLine(entries, key, value, describe);
    else {
      const e = findEntry(entries, key);
      if (e) e.enabled = false;
    }
  }
}

export function applyPreset(entries: Entry[], preset: Preset, catalog: Catalog, describe: (key: string) => KeyInfo): Entry[] {
  if (preset.kind === "user") return preset.entries.map((e) => ({ ...e }));
  const next = entries.map((e) => ({ ...e }));
  if (preset.kind === "vanilla") {
    for (const e of next) if (e.category !== "FPS") e.enabled = false;
    return next;
  }
  for (const t of catalog.toggles) setToggle(next, t, preset.kind === "max" || !t.pvp, describe);
  if (preset.kind === "safe") for (const e of next) if (e.pvp) e.enabled = false;
  return next;
}

export function applyFps(entries: Entry[], fps: number, describe: (key: string) => KeyInfo): void {
  const v = String(fps);
  setLine(entries, "FrameRateCap", v, describe);
  setLine(entries, "FrameRateMinimum", v, describe);
  setLine(entries, "MaxSmoothedFrameRate", v, describe);
  const range = findEntry(entries, "SmoothedFrameRateRange");
  if (range) range.value = range.value.replace(/(UpperBound=\(Type="ERangeBoundTypes::\w+",Value=)\d+/, `$1${fps + 1}`);
}

export function fpsCap(entries: Entry[]): number | null {
  const e = findEntry(entries, "FrameRateCap");
  if (!e || !e.enabled) return null;
  const n = parseInt(e.value, 10);
  return Number.isFinite(n) ? n : null;
}

export function cloneEntries(entries: Entry[]): Entry[] {
  return entries.map((e) => ({ ...e }));
}
