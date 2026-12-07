import "@fontsource/barlow/latin-400.css";
import "@fontsource/barlow/latin-500.css";
import "@fontsource/barlow/latin-600.css";
import "@fontsource/barlow-condensed/latin-500.css";
import "@fontsource/barlow-condensed/latin-600.css";
import "@fontsource/barlow-condensed/latin-700.css";
import "./styles.css";
import { connect, errorText, isAccessDenied, isExists, type Backend } from "./api";
import { h, replaceChildren, switchVisual } from "./dom";
import { ask, confirm, inform } from "./modal";
import { applyFps, applyPreset, cloneEntries, fpsCap, setToggle, toggleState } from "./model";
import type { AppInfo, Catalog, Entry, KeyInfo, Preset, Profile, Release, ThemeMode, Toggle } from "./types";

const ALL = "All settings";
const OFF_ONLY = "Turned off only";
const PVP_ONLY = "PvP-sensitive only";
const AUTO_SAVE_DELAY_MS = 3000;

const state = {
  info: null as unknown as AppInfo,
  catalog: null as unknown as Catalog,
  profile: null as Profile | null,
  entries: [] as Entry[],
  dirty: false,
  pendingSave: false,
  gameRunning: false,
  presets: [] as Preset[],
  selectedPreset: 0,
  tab: "quick" as "quick" | "all",
  filter: ALL,
  search: "",
  selectedRow: -1,
  release: null as Release | null,
  updating: false,
};

let api: Backend;
let autoSaveTimer: number | undefined;

// ---------- Elements built once ----------

const el = {
  pill: h("span", { class: "pill", role: "status" }),
  note: h("p", { class: "topbar-note" }),
  launch: h("button", { class: "btn", type: "button", onclick: () => launchGame() }, "Launch ARK"),
  save: h("button", { class: "btn primary save", type: "button", onclick: () => save() }, "Save"),
  banners: h("div", { class: "banners" }),
  fpsInput: h("input", { class: "fps-input", type: "number", min: "30", max: "1000", step: "1", "aria-label": "FPS cap" }),
  matchMonitor: h("button", { class: "btn wide", type: "button", onclick: () => matchMonitor() }),
  fpsNote: h("p", { class: "side-note" }),
  presetList: h("ul", { class: "preset-list", role: "listbox", "aria-label": "Presets", tabIndex: 0 }),
  presetNote: h("p", { class: "side-note" }),
  presetDelete: h("button", { class: "btn", type: "button", onclick: () => deletePreset() }, "Delete"),
  path: h("p", { class: "path" }),
  restore: h("button", { class: "btn", type: "button", onclick: () => restoreBackup() }, "Restore backup..."),
  readOnly: switchButton("Keep the file read-only", (on) => setReadOnly(on)),
  autoUpdate: switchButton("Install updates automatically", (on) => setAutoUpdate(on)),
  theme: h("div", { class: "segmented", role: "radiogroup", "aria-label": "Theme" }),
  version: h("span", { class: "version" }),
  tabQuick: h("button", { class: "tab", type: "button", role: "tab", onclick: () => showTab("quick") }, "Quick toggles"),
  tabAll: h("button", { class: "tab", type: "button", role: "tab", onclick: () => showTab("all") }, "All settings"),
  quick: h("div", { class: "panel quick", role: "tabpanel" }),
  all: h("div", { class: "panel all", role: "tabpanel" }),
  status: h("p", { class: "statusline", "aria-live": "polite" }),
  filter: h("select", { class: "select", "aria-label": "Show" }),
  search: h("input", { class: "text-input", type: "search", placeholder: "Search settings", "aria-label": "Search" }),
  tableBody: h("tbody"),
  details: h("div", { class: "details" }),
};

function switchButton(label: string, onChange: (on: boolean) => void): HTMLButtonElement {
  const b = h("button", { class: "switch-button", type: "button", role: "switch", "aria-checked": "false" }, switchVisual("off", true), h("span", {}, label));
  b.addEventListener("click", () => {
    const on = b.getAttribute("aria-checked") !== "true";
    setSwitch(b, on);
    onChange(on);
  });
  return b;
}

function setSwitch(b: HTMLButtonElement, on: boolean): void {
  b.setAttribute("aria-checked", String(on));
  b.querySelector(".switch")?.setAttribute("data-state", on ? "on" : "off");
}

function buildLayout(): void {
  const app = document.getElementById("app")!;
  const topbar = h(
    "header",
    { class: "topbar" },
    h("h1", { class: "title" }, "ARK Profile Editor"),
    el.pill,
    el.note,
    h("div", { class: "topbar-actions" }, el.launch, el.save),
  );

  el.fpsInput.addEventListener("keydown", (e) => {
    if (e.key === "Enter") applyFpsInput();
  });
  el.presetList.addEventListener("keydown", (e) => {
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      selectPreset(Math.max(0, Math.min(state.presets.length - 1, state.selectedPreset + (e.key === "ArrowDown" ? 1 : -1))));
    } else if (e.key === "Enter") applySelectedPreset();
  });

  const sidebar = h(
    "aside",
    { class: "sidebar" },
    h(
      "div",
      { class: "side-scroll" },
      h(
        "section",
        { class: "side-group" },
        h("h2", { class: "side-heading" }, "Frame rate"),
        h("div", { class: "fps-line" }, el.fpsInput, h("span", { class: "muted" }, "FPS cap"), h("button", { class: "btn", type: "button", onclick: () => applyFpsInput() }, "Apply")),
        el.matchMonitor,
        el.fpsNote,
      ),
      h(
        "section",
        { class: "side-group" },
        h("h2", { class: "side-heading" }, "Presets"),
        el.presetList,
        el.presetNote,
        h(
          "div",
          { class: "button-wrap" },
          h("button", { class: "btn", type: "button", onclick: () => applySelectedPreset() }, "Apply"),
          h("button", { class: "btn", type: "button", onclick: () => savePresetAs() }, "Save current as..."),
          h("button", { class: "btn", type: "button", onclick: () => importPreset() }, "Import..."),
          h("button", { class: "btn", type: "button", onclick: () => exportPreset() }, "Export..."),
          el.presetDelete,
        ),
      ),
      h(
        "section",
        { class: "side-group" },
        h("h2", { class: "side-heading" }, "Game file"),
        el.path,
        h(
          "div",
          { class: "button-wrap" },
          h("button", { class: "btn", type: "button", onclick: () => findGame() }, "Find automatically"),
          h("button", { class: "btn", type: "button", onclick: () => browse() }, "Browse..."),
          h("button", { class: "btn", type: "button", onclick: () => state.profile && api.call("open_folder", { path: state.profile.path }) }, "Open folder"),
          h("button", { class: "btn", type: "button", onclick: () => reload() }, "Reload"),
          el.restore,
        ),
        el.readOnly,
      ),
    ),
    h("footer", { class: "side-foot" }, el.autoUpdate, h("div", { class: "foot-line" }, el.theme, el.version)),
  );

  buildAllPanel();
  const main = h(
    "main",
    { class: "main" },
    h("nav", { class: "tabs", role: "tablist", "aria-label": "View" }, el.tabQuick, el.tabAll),
    el.quick,
    el.all,
    el.status,
  );

  replaceChildren(app, topbar, el.banners, h("div", { class: "body" }, sidebar, main));
  app.removeAttribute("aria-busy");
}

// ---------- Rendering ----------

function renderHeader(): void {
  const running = state.gameRunning;
  let tone = "good";
  let text = "ARK is closed";
  let note = state.dirty ? "You have unsaved changes." : "Changes are written when you press Save.";
  if (!state.profile) {
    tone = "warn";
    text = "Game file not found";
    note = "Use Find automatically or Browse in the sidebar to pick BaseDeviceProfiles.ini.";
  } else if (running && state.pendingSave) {
    tone = "amber";
    text = "Waiting for ARK to close";
    note = "Keep this window open. Your changes are written a few seconds after the game closes.";
  } else if (running) {
    tone = "warn";
    text = "ARK is running";
    note = "You can still make changes. They're written when the game closes.";
  }
  el.pill.dataset.tone = tone;
  replaceChildren(el.pill, h("span", { class: "dot", "aria-hidden": "true" }), text);
  el.note.textContent = note;
  el.save.textContent = running ? (state.pendingSave ? "Saves when ARK closes" : "Save when ARK closes") : "Save";
  el.save.disabled = !state.profile || (running && state.pendingSave);
  el.save.classList.toggle("has-changes", state.dirty && !state.pendingSave);
  el.launch.disabled = !state.profile || running;
  el.restore.disabled = running;
}

function renderBanners(): void {
  const items: HTMLElement[] = [];
  if (state.profile?.resetDetected) {
    items.push(
      h(
        "div",
        { class: "banner reset", role: "alert" },
        h("p", {}, h("strong", {}, "Your tweaks were reset. "), "The game file changed since you last saved here, usually from Steam's file check or a game update."),
        h(
          "div",
          { class: "banner-actions" },
          h("button", { class: "btn primary", type: "button", disabled: state.gameRunning, onclick: () => putTweaksBack() }, "Put my tweaks back"),
          h("button", { class: "btn", type: "button", onclick: () => keepCurrent() }, "Keep the current file"),
        ),
      ),
    );
  }
  if (state.release) {
    const r = state.release;
    items.push(
      h(
        "div",
        { class: "banner update" },
        h("p", { id: "update-text" }, state.updating ? `Downloading version ${r.version}...` : `Version ${r.version} is available. You have ${state.info.version}.`),
        h(
          "div",
          { class: "banner-actions" },
          h("button", { class: "btn primary", type: "button", disabled: state.updating, onclick: () => startUpdate(false) }, "Update now"),
          h("button", { class: "btn", type: "button", onclick: () => api.call("open_url", { url: r.pageUrl }) }, "What's new"),
        ),
      ),
    );
  }
  replaceChildren(el.banners, ...items);
}

function renderSidebar(): void {
  const cap = fpsCap(state.entries);
  el.fpsNote.textContent = cap !== null ? `Current cap: ${cap} FPS` : "No FPS cap set.";
  if (document.activeElement !== el.fpsInput) el.fpsInput.value = String(cap ?? 144);
  el.matchMonitor.hidden = state.info.monitorHz <= 0;
  el.matchMonitor.textContent = `Match my monitor (${state.info.monitorHz} Hz)`;

  replaceChildren(
    el.presetList,
    ...state.presets.map((p, i) =>
      h(
        "li",
        {
          role: "option",
          "aria-selected": String(i === state.selectedPreset),
          class: i === state.selectedPreset ? "preset selected" : "preset",
          onclick: () => selectPreset(i),
          ondblclick: () => applySelectedPreset(),
        },
        h("span", { class: "preset-name" }, p.name),
        p.kind !== "user" ? h("span", { class: "muted" }, "built-in") : null,
      ),
    ),
  );
  const sel = state.presets[state.selectedPreset];
  el.presetNote.textContent = sel ? sel.description : "";
  el.presetDelete.disabled = !sel || sel.kind !== "user";

  el.path.textContent = state.profile ? state.profile.displayPath : "No game file loaded.";
  el.path.title = state.profile ? state.profile.path : "";
  setSwitch(el.readOnly, !!state.profile?.readOnly);
  setSwitch(el.autoUpdate, state.info.autoUpdate);
  el.version.textContent = `Version ${state.info.version}`;

  replaceChildren(
    el.theme,
    ...(["auto", "light", "dark"] as ThemeMode[]).map((m) =>
      h("button", { type: "button", role: "radio", "aria-checked": String(state.info.theme === m), class: "segment", onclick: () => setTheme(m) }, m[0].toUpperCase() + m.slice(1)),
    ),
  );
}

function renderQuick(): void {
  const groups = state.catalog.sections.map((section) => {
    const rows = state.catalog.toggles
      .filter((t) => t.section === section.title)
      .map((t) => {
        const s = toggleState(state.entries, t);
        return h(
          "button",
          {
            class: "row",
            type: "button",
            role: "switch",
            "aria-checked": s === "on" ? "true" : s === "off" ? "false" : "mixed",
            disabled: !state.profile,
            onclick: () => flipToggle(t),
          },
          h("span", { class: "row-text" }, h("span", { class: "row-title" }, t.title), h("span", { class: "row-desc" }, t.description)),
          s === "partial" ? h("span", { class: "row-state" }, "Partly on") : null,
          switchVisual(s),
        );
      });
    return h(
      "section",
      { class: section.pvp ? "group pvp" : "group" },
      h("h2", { class: "group-title" }, section.title),
      section.note ? h("p", { class: "group-note" }, section.note) : null,
      h("div", { class: "rows" }, ...rows),
    );
  });
  replaceChildren(
    el.quick,
    h("p", { class: "hint" }, "Click a row to switch it, then press Save. Off means ARK's normal value. ARK ignores a few engine lines, so check in game."),
    ...groups,
  );
}

function buildAllPanel(): void {
  el.filter.addEventListener("change", () => {
    state.filter = el.filter.value;
    renderTable();
  });
  el.search.addEventListener("input", () => {
    state.search = el.search.value.trim().toLowerCase();
    renderTable();
  });
  const table = h(
    "table",
    { class: "table" },
    h(
      "thead",
      {},
      h(
        "tr",
        {},
        h("th", { class: "col-on" }, "On"),
        h("th", { class: "col-cat" }, "Category"),
        h("th", { class: "col-key" }, "Setting"),
        h("th", { class: "col-val" }, "Value"),
        h("th", { class: "col-pvp" }, "PvP"),
        h("th", {}, "What it does in ARK"),
        h("th", { class: "col-del" }, h("span", { class: "sr-only" }, "Remove")),
      ),
    ),
    el.tableBody,
  );
  replaceChildren(
    el.all,
    h(
      "div",
      { class: "filters" },
      h("label", { class: "inline-field" }, h("span", {}, "Show"), el.filter),
      el.search,
      h("button", { class: "btn", type: "button", onclick: () => setShown(true) }, "Turn on shown"),
      h("button", { class: "btn", type: "button", onclick: () => setShown(false) }, "Turn off shown"),
      h("button", { class: "btn", type: "button", onclick: () => addLine() }, "Add a line"),
    ),
    h("div", { class: "table-wrap" }, table),
    el.details,
  );
}

function renderFilterOptions(): void {
  const options = [ALL, ...state.catalog.categories, OFF_ONLY, PVP_ONLY];
  replaceChildren(el.filter, ...options.map((o) => h("option", { value: o, selected: o === state.filter }, o)));
}

function visible(e: Entry): boolean {
  const f = state.filter;
  const catOk = f === ALL || (f === OFF_ONLY ? !e.enabled : f === PVP_ONLY ? e.pvp : e.category === f);
  if (!catOk) return false;
  if (!state.search) return true;
  return `${e.key} ${e.value} ${e.description}`.toLowerCase().includes(state.search);
}

function renderTable(): void {
  const rows = state.entries.map((e, i) => (visible(e) ? tableRow(e, i) : null)).filter(Boolean) as HTMLTableRowElement[];
  replaceChildren(el.tableBody, ...rows);
  if (rows.length === 0) el.tableBody.append(h("tr", {}, h("td", { colSpan: 7, class: "empty" }, "No settings match. Clear the search or pick another filter.")));
  renderDetails();
}

function tableRow(e: Entry, index: number): HTMLTableRowElement {
  const onButton = h(
    "button",
    { class: "cell-switch", type: "button", role: "switch", "aria-checked": String(e.enabled), "aria-label": `${e.key || "New line"} on` },
    switchVisual(e.enabled ? "on" : "off", true),
  );
  const catCell = h("td", { class: "muted" }, e.category);
  const pvpCell = h("td", { class: "col-pvp pvp-mark" }, e.pvp ? "!" : "");
  const descCell = h("td", { class: "desc" }, e.description);
  const keyInput = h("input", { class: "cell-input", value: e.key, "aria-label": "Setting", spellcheck: false });
  const valueInput = h("input", { class: "cell-input", value: e.value, "aria-label": `${e.key} value`, spellcheck: false });
  const row = h(
    "tr",
    { class: [e.enabled ? "" : "off", index === state.selectedRow ? "selected" : ""].join(" ").trim(), onclick: () => selectRow(index, row) },
    h("td", { class: "col-on" }, onButton),
    catCell,
    h("td", {}, keyInput),
    h("td", {}, valueInput),
    pvpCell,
    descCell,
    h("td", { class: "col-del" }, h("button", { class: "icon-btn", type: "button", "aria-label": `Remove ${e.key || "line"}`, title: "Remove this line", onclick: (ev: Event) => removeLine(ev, index) }, "×")),
  );
  onButton.addEventListener("click", () => {
    e.enabled = !e.enabled;
    onButton.setAttribute("aria-checked", String(e.enabled));
    onButton.querySelector(".switch")!.setAttribute("data-state", e.enabled ? "on" : "off");
    row.classList.toggle("off", !e.enabled);
    markDirty();
    renderDetails();
  });
  keyInput.addEventListener("change", async () => {
    e.key = keyInput.value.trim();
    const info = await describe(e.key);
    Object.assign(e, info);
    catCell.textContent = info.category;
    pvpCell.textContent = info.pvp ? "!" : "";
    descCell.textContent = info.description;
    markDirty();
    renderDetails();
  });
  valueInput.addEventListener("input", () => {
    e.value = valueInput.value;
    markDirty();
  });
  return row;
}

function selectRow(index: number, row: HTMLTableRowElement): void {
  state.selectedRow = index;
  el.tableBody.querySelectorAll("tr.selected").forEach((r) => r.classList.remove("selected"));
  row.classList.add("selected");
  renderDetails();
}

function renderDetails(): void {
  const e = state.entries[state.selectedRow];
  if (!e) {
    replaceChildren(el.details, h("p", { class: "muted" }, "Select a line to see what it does in ARK."));
    return;
  }
  replaceChildren(
    el.details,
    h("p", { class: "details-key" }, h("code", {}, `${e.key} = ${e.value}`), e.enabled ? null : h("span", { class: "muted" }, " turned off")),
    h("p", {}, e.description || "No description for this line."),
    e.pvp ? h("p", { class: "pvp-text" }, "PvP: changes what you can see. Can count as an exploit on official servers.") : null,
  );
}

function renderTabs(): void {
  el.tabQuick.setAttribute("aria-selected", String(state.tab === "quick"));
  el.tabAll.setAttribute("aria-selected", String(state.tab === "all"));
  el.quick.hidden = state.tab !== "quick";
  el.all.hidden = state.tab !== "all";
}

function renderEverything(): void {
  renderHeader();
  renderBanners();
  renderSidebar();
  renderTabs();
  renderQuick();
  renderFilterOptions();
  renderTable();
}

function setStatus(text: string): void {
  el.status.textContent = text;
}

// ---------- Editing ----------

const describeCache = new Map<string, KeyInfo>();

async function describe(key: string): Promise<KeyInfo> {
  const k = key.toLowerCase();
  const cached = describeCache.get(k);
  if (cached) return cached;
  const info = await api.call<KeyInfo>("describe_key", { key });
  describeCache.set(k, info);
  return info;
}

// Model functions need a synchronous describer; lines added there get filled in right after.
const pending = (): KeyInfo => ({ category: "Other", description: "", pvp: false });

async function fillDescriptions(): Promise<void> {
  const missing = state.entries.filter((e) => e.key && !e.description);
  for (const e of missing) Object.assign(e, await describe(e.key));
  if (missing.length && state.tab === "all") renderTable();
}

function markDirty(message?: string): void {
  state.dirty = true;
  if (message) setStatus(message);
  else if (!state.pendingSave) setStatus("Unsaved changes.");
  renderHeader();
}

function flipToggle(t: Toggle): void {
  const on = toggleState(state.entries, t) !== "on";
  setToggle(state.entries, t, on, pending);
  void fillDescriptions();
  markDirty(`"${t.title}" turned ${on ? "on" : "off"}. Press Save to apply.`);
  renderQuick();
  renderSidebar();
}

function applyFpsInput(): void {
  const fps = Math.round(Number(el.fpsInput.value));
  if (!Number.isFinite(fps) || fps < 30 || fps > 1000) {
    setStatus("Pick an FPS cap between 30 and 1000.");
    return;
  }
  setFps(fps);
}

function matchMonitor(): void {
  el.fpsInput.value = String(state.info.monitorHz);
  setFps(state.info.monitorHz);
}

function setFps(fps: number): void {
  if (!state.profile) return;
  applyFps(state.entries, fps, pending);
  void fillDescriptions();
  markDirty(`FPS cap set to ${fps}. Press Save to apply.`);
  renderSidebar();
  if (state.tab === "all") renderTable();
}

function setShown(on: boolean): void {
  for (const e of state.entries) if (visible(e)) e.enabled = on;
  markDirty();
  renderTable();
}

function addLine(): void {
  state.entries.push({ enabled: true, key: "", value: "", hasEquals: true, category: "Other", description: "", pvp: false });
  state.filter = ALL;
  state.search = "";
  el.search.value = "";
  renderFilterOptions();
  renderTable();
  const inputs = el.tableBody.querySelectorAll<HTMLInputElement>("input.cell-input");
  inputs[inputs.length - 2]?.focus();
  inputs[inputs.length - 2]?.scrollIntoView({ block: "nearest" });
}

function removeLine(ev: Event, index: number): void {
  ev.stopPropagation();
  state.entries.splice(index, 1);
  state.selectedRow = -1;
  markDirty();
  renderTable();
}

function showTab(tab: "quick" | "all"): void {
  state.tab = tab;
  renderTabs();
  if (tab === "quick") renderQuick();
  else renderTable();
}

// ---------- Loading and saving ----------

function load(profile: Profile, message?: string): void {
  state.profile = profile;
  state.entries = cloneEntries(profile.entries);
  state.dirty = false;
  state.pendingSave = false;
  state.selectedRow = -1;
  for (const e of profile.entries) describeCache.set(e.key.toLowerCase(), { category: e.category, description: e.description, pvp: e.pvp });
  renderEverything();
  setStatus(message ?? `Loaded ${profile.entries.length} settings${profile.found ? `. Found ARK automatically (${profile.found})` : ""}.`);
}

async function guardUnsaved(): Promise<boolean> {
  if (!state.dirty) return true;
  return confirm("Discard your changes?", "You have unsaved changes. They'll be lost.", "Discard changes");
}

async function save(): Promise<boolean> {
  if (!state.profile) return false;
  if (state.gameRunning) {
    if (state.dirty) {
      state.pendingSave = true;
      setStatus("ARK is running. Your changes will be written a few seconds after it closes.");
    }
    renderHeader();
    return false;
  }
  try {
    const entries = state.entries.filter((e) => e.key.trim() !== "");
    const saved = await api.call<Profile>("save_profile", { path: state.profile.path, entries, keepReadOnly: state.profile.readOnly });
    state.profile = saved;
    state.dirty = false;
    state.pendingSave = false;
    renderHeader();
    renderBanners();
    setStatus(`Saved at ${new Date().toLocaleTimeString()}. Start ARK to see the changes.`);
    return true;
  } catch (e) {
    if (isAccessDenied(e)) await inform("Windows blocked the save", "Right-click ARK Profile Editor and choose Run as administrator, then save again.");
    else await inform("Couldn't save", errorText(e));
    return false;
  }
}

function onGameState(running: boolean): void {
  const was = state.gameRunning;
  state.gameRunning = running;
  window.clearTimeout(autoSaveTimer);
  if (!running && state.pendingSave) {
    autoSaveTimer = window.setTimeout(async () => {
      if (state.gameRunning || !state.pendingSave) return;
      if (await save()) setStatus(`Saved automatically after ARK closed, at ${new Date().toLocaleTimeString()}.`);
      else state.pendingSave = false;
      renderHeader();
    }, AUTO_SAVE_DELAY_MS);
  }
  if (was !== running) {
    renderHeader();
    renderBanners();
  }
}

async function run<T>(action: () => Promise<T>, failTitle: string): Promise<T | null> {
  try {
    return await action();
  } catch (e) {
    await inform(failTitle, errorText(e));
    return null;
  }
}

async function findGame(): Promise<void> {
  if (!(await guardUnsaved())) return;
  const p = await run(() => api.call<Profile | null>("find_profile"), "Couldn't search for ARK");
  if (p) load(p, `Found ARK automatically (${p.found ?? "folder search"}).`);
  else if (p === null) await inform("ARK not found", "Couldn't find ARK: Survival Evolved. Use Browse and pick ARK\\Engine\\Config\\BaseDeviceProfiles.ini.");
}

async function browse(): Promise<void> {
  if (!(await guardUnsaved())) return;
  const p = await run(() => api.call<Profile | null>("pick_profile"), "Couldn't open that file");
  if (p) load(p);
}

async function reload(): Promise<void> {
  if (!state.profile || !(await guardUnsaved())) return;
  const path = state.profile.path;
  const p = await run(() => api.call<Profile>("load_profile", { path }), "Couldn't reload the file");
  if (p) load(p, "Reloaded from disk.");
}

async function restoreBackup(): Promise<void> {
  if (!state.profile) return;
  if (state.gameRunning) return inform("Close ARK first", "The backup can be restored once the game is closed.");
  if (!(await guardUnsaved())) return;
  const p = await run(() => api.call<Profile | null>("restore_backup", { path: state.profile!.path, keepReadOnly: state.profile!.readOnly }), "Couldn't restore the backup");
  if (p) load(p, "Backup restored. The previous file was backed up first.");
}

async function setReadOnly(on: boolean): Promise<void> {
  if (!state.profile) return;
  const ok = await run(() => api.call("set_read_only", { path: state.profile!.path, readOnly: on }), "Couldn't change read-only");
  if (ok !== null || on === state.profile.readOnly) state.profile.readOnly = on;
  setStatus(on ? "The game file is read-only, so ARK can't change it." : "The game file is no longer read-only.");
  renderSidebar();
}

async function putTweaksBack(): Promise<void> {
  if (!state.profile) return;
  if (state.gameRunning) return inform("Close ARK first", "Your tweaks can be put back once the game is closed.");
  if (!(await guardUnsaved())) return;
  const p = await run(() => api.call<Profile>("restore_snapshot", { path: state.profile!.path, keepReadOnly: state.profile!.readOnly }), "Couldn't put your tweaks back");
  if (p) load(p, "Your tweaks are back. The reset file was backed up first.");
}

async function keepCurrent(): Promise<void> {
  if (!state.profile) return;
  const p = await run(() => api.call<Profile>("accept_current", { path: state.profile!.path }), "Couldn't update");
  if (p) load(p, "Keeping the current file.");
}

async function launchGame(): Promise<void> {
  if (!state.profile || state.gameRunning) return;
  if (state.dirty) {
    const r = await ask({
      title: "Save before starting ARK?",
      body: "ARK reads this file when it starts, so unsaved changes won't apply this session.",
      buttons: [
        { label: "Cancel", value: "cancel" },
        { label: "Start without saving", value: "skip" },
        { label: "Save and start", value: "save", primary: true },
      ],
    });
    if (r.choice === null || r.choice === "cancel") return;
    if (r.choice === "save" && !(await save())) return;
  }
  const ok = await run(() => api.call("launch_game", { path: state.profile!.path }), "Couldn't start ARK");
  if (ok !== null) setStatus("Starting ARK...");
}

// ---------- Presets ----------

function selectPreset(i: number): void {
  state.selectedPreset = i;
  renderSidebar();
}

async function refreshPresets(selectName?: string): Promise<void> {
  state.presets = await api.call<Preset[]>("list_presets");
  const i = selectName ? state.presets.findIndex((p) => p.kind === "user" && p.name.toLowerCase() === selectName.toLowerCase()) : -1;
  state.selectedPreset = i >= 0 ? i : Math.min(state.selectedPreset, state.presets.length - 1);
  renderSidebar();
}

function applySelectedPreset(): void {
  const p = state.presets[state.selectedPreset];
  if (!p || !state.profile) return;
  state.entries = applyPreset(state.entries, p, state.catalog, pending);
  void fillDescriptions();
  markDirty(`Preset "${p.name}" applied. Press Save to write it, or Reload to undo.`);
  renderQuick();
  renderSidebar();
  if (state.tab === "all") renderTable();
}

async function savePresetAs(): Promise<void> {
  if (!state.profile) return;
  const sel = state.presets[state.selectedPreset];
  const r = await ask({
    title: "Save these settings as a preset",
    input: { label: "Preset name", value: sel && sel.kind === "user" ? sel.name : "", placeholder: "For example PvP, Farming or Boss fights" },
    buttons: [
      { label: "Cancel", value: "cancel" },
      { label: "Save preset", value: "save", primary: true },
    ],
  });
  if (r.choice !== "save" || !r.text) return;
  const entries = state.entries.filter((e) => e.key.trim() !== "");
  try {
    await api.call("save_preset", { name: r.text, entries, overwrite: false });
  } catch (e) {
    if (!isExists(e)) return inform("Couldn't save the preset", errorText(e));
    if (!(await confirm("Replace this preset?", `A preset called "${r.text}" already exists.`, "Replace it"))) return;
    if ((await run(() => api.call("save_preset", { name: r.text, entries, overwrite: true }), "Couldn't save the preset")) === null) return;
  }
  await refreshPresets(r.text);
  setStatus(`Saved preset "${r.text}".`);
}

async function deletePreset(): Promise<void> {
  const p = state.presets[state.selectedPreset];
  if (!p || p.kind !== "user") return;
  if (!(await confirm("Delete this preset?", `"${p.name}" will be removed. Your game file isn't changed.`, "Delete preset"))) return;
  if ((await run(() => api.call("delete_preset", { name: p.name }), "Couldn't delete the preset")) === null) return;
  await refreshPresets();
  setStatus(`Deleted preset "${p.name}".`);
}

async function importPreset(): Promise<void> {
  const path = await run(() => api.call<string | null>("pick_import"), "Couldn't open that file");
  if (!path) return;
  let preset: Preset | null = null;
  try {
    preset = await api.call<Preset>("import_preset", { path, overwrite: false });
  } catch (e) {
    if (!isExists(e)) return inform("Couldn't import that file", errorText(e));
    if (!(await confirm("Replace this preset?", "A preset with the same name already exists.", "Replace it"))) return;
    preset = await run(() => api.call<Preset>("import_preset", { path, overwrite: true }), "Couldn't import that file");
  }
  if (!preset) return;
  await refreshPresets(preset.name);
  if (state.profile && (await confirm(`Imported "${preset.name}"`, `${preset.entries.length} lines. Apply them now? Nothing is written until you press Save.`, "Apply now", "Not now")))
    applySelectedPreset();
  else setStatus(`Imported preset "${preset.name}".`);
}

async function exportPreset(): Promise<void> {
  if (!state.profile) return;
  const sel = state.presets[state.selectedPreset];
  const entries = state.entries.filter((e) => e.key.trim() !== "");
  const name = await run(() => api.call<string | null>("export_preset", { defaultName: sel && sel.kind === "user" ? sel.name : "My ARK settings", entries }), "Couldn't export");
  if (name) setStatus(`Exported your current settings to ${name}.`);
}

// ---------- App options ----------

function resolvedTheme(mode: ThemeMode): "light" | "dark" {
  if (mode !== "auto") return mode;
  return matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
}

function applyTheme(): void {
  document.documentElement.dataset.theme = resolvedTheme(state.info.theme);
  void api.window.setTheme(state.info.theme === "auto" ? null : state.info.theme).catch(() => {});
}

async function setTheme(mode: ThemeMode): Promise<void> {
  state.info.theme = mode;
  applyTheme();
  renderSidebar();
  await api.call("set_theme", { theme: mode }).catch(() => {});
}

async function setAutoUpdate(on: boolean): Promise<void> {
  state.info.autoUpdate = on;
  await api.call("set_auto_update", { on }).catch(() => {});
}

async function checkUpdate(): Promise<void> {
  const r = await api.call<Release | null>("check_update").catch(() => null);
  if (!r) return;
  state.release = r;
  renderBanners();
  if (state.info.autoUpdate) await startUpdate(true);
}

async function startUpdate(automatic: boolean): Promise<void> {
  const r = state.release;
  if (!r || state.updating) return;
  if (state.dirty || state.pendingSave) {
    if (!automatic) await inform("Save first", "Save or reload your changes, then update.");
    else setStatus(`Version ${r.version} is ready. Press Update now after you save.`);
    return;
  }
  state.updating = true;
  renderBanners();
  try {
    const version = await api.call<string>("install_update");
    setStatus(`Updated to ${version}. Restarting...`);
    if (state.dirty || state.pendingSave) {
      state.updating = false;
      setStatus(`Version ${version} is installed. It starts next time you open the app.`);
      return;
    }
    await api.call("restart_after_update", { version });
  } catch (e) {
    state.updating = false;
    renderBanners();
    const text = document.getElementById("update-text");
    if (isAccessDenied(e)) {
      if (text) text.textContent = `Version ${r.version} is available, but Windows won't let the app update itself in this folder.`;
      if (!automatic && (await confirm("Can't update here", "Windows won't let the app replace itself in this folder. Open the download page instead?", "Open download page")))
        await api.call("open_url", { url: r.pageUrl });
    } else if (text) text.textContent = `Update to ${r.version} failed: ${errorText(e)}`;
  }
}

async function onCloseRequested(prevent: () => void): Promise<void> {
  if (!state.dirty || state.updating) return;
  prevent();
  if (state.gameRunning) {
    const r = await ask({
      title: "ARK is still running",
      body: "Your changes haven't been written yet, because the game is open.",
      buttons: [
        { label: "Cancel", value: "cancel" },
        { label: "Close without saving", value: "close" },
        { label: "Save when ARK closes", value: "wait", primary: true },
      ],
    });
    if (r.choice === "close") return api.window.destroy();
    if (r.choice === "wait") {
      state.pendingSave = true;
      renderHeader();
      setStatus("ARK is running. Your changes will be written a few seconds after it closes.");
      await api.window.minimize();
    }
    return;
  }
  const r = await ask({
    title: "Save your changes?",
    body: "You have changes that haven't been written to the game file.",
    buttons: [
      { label: "Cancel", value: "cancel" },
      { label: "Don't save", value: "discard" },
      { label: "Save", value: "save", primary: true },
    ],
  });
  if (r.choice === "discard") return api.window.destroy();
  if (r.choice === "save" && (await save())) return api.window.destroy();
}

// ---------- Start ----------

async function start(): Promise<void> {
  api = await connect();
  const [info, catalog] = await Promise.all([api.call<AppInfo>("app_info"), api.call<Catalog>("catalog")]);
  state.info = info;
  state.catalog = catalog;
  applyTheme();
  matchMedia("(prefers-color-scheme: dark)").addEventListener("change", () => applyTheme());
  buildLayout();
  state.presets = await api.call<Preset[]>("list_presets");
  const profile = await api.call<Profile | null>("initial_profile").catch(() => null);
  if (profile) load(profile);
  else renderEverything();
  if (new URLSearchParams(location.search).get("tab") === "all") showTab("all");
  if (info.updatedTo) setStatus(`Updated to version ${info.updatedTo}.`);
  state.gameRunning = await api.call<boolean>("game_running").catch(() => false);
  renderHeader();
  await api.onGameState(onGameState);
  await api.window.onCloseRequested(onCloseRequested);
  window.addEventListener("focus", async () => {
    if (!state.profile || state.dirty) return;
    const reset = await api.call<boolean>("check_reset", { path: state.profile.path }).catch(() => false);
    if (reset !== state.profile.resetDetected) {
      state.profile.resetDetected = reset;
      renderBanners();
    }
  });
  void checkUpdate();
}

start().catch((e) => {
  document.getElementById("app")!.textContent = `ARK Profile Editor couldn't start: ${errorText(e)}`;
});
