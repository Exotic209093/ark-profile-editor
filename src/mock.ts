// Dev-only stand-in for the Rust side, so the window can be previewed in a normal browser.
// Data comes from dev/fixture.json (made with `ark-profile-editor --dump-fixture <ini> dev/fixture.json`).
// URL switches: ?running=1 (ARK running), ?reset=1 (tweaks-reset banner), ?update=1 (update bar), ?tab=all.
import type { Backend } from "./api";
import type { AppInfo, Catalog, KeyInfo, Preset, Profile } from "./types";
import fixture from "../dev/fixture.json";

type Fixture = { appInfo: AppInfo; catalog: Catalog; profile: Profile; presets: Preset[] };

export function mockBackend(): Backend {
  const data = fixture as unknown as Fixture;
  const params = new URLSearchParams(location.search);
  let running = params.get("running") === "1";
  const userPresets: Preset[] = [];
  let profile: Profile = { ...data.profile, resetDetected: params.get("reset") === "1" };
  const listeners: ((r: boolean) => void)[] = [];
  const presets = () => [...data.presets, ...userPresets];

  const describe = (key: string): KeyInfo => {
    const e = data.profile.entries.find((x) => x.key.toLowerCase() === key.toLowerCase());
    return e ? { category: e.category, description: e.description, pvp: e.pvp } : { category: "Other", description: "", pvp: false };
  };

  const commands: Record<string, (a: Record<string, unknown>) => unknown> = {
    app_info: () => ({ ...data.appInfo, theme: (params.get("theme") as AppInfo["theme"]) ?? data.appInfo.theme }),
    catalog: () => data.catalog,
    describe_key: (a) => describe(String(a.key)),
    initial_profile: () => profile,
    find_profile: () => profile,
    load_profile: () => profile,
    pick_profile: () => null,
    save_profile: (a) => (profile = { ...profile, entries: a.entries as Profile["entries"], resetDetected: false }),
    set_read_only: () => null,
    check_reset: () => profile.resetDetected,
    restore_snapshot: () => (profile = { ...profile, resetDetected: false }),
    accept_current: () => (profile = { ...profile, resetDetected: false }),
    restore_backup: () => null,
    open_folder: () => null,
    launch_game: () => {
      running = true;
      listeners.forEach((l) => l(true));
      return null;
    },
    game_running: () => running,
    list_presets: () => presets(),
    save_preset: (a) => {
      const name = String(a.name);
      const i = userPresets.findIndex((p) => p.name.toLowerCase() === name.toLowerCase());
      if (i >= 0 && !a.overwrite) throw "EXISTS";
      const p: Preset = { name, kind: "user", description: "Your preset.", entries: a.entries as Preset["entries"] };
      if (i >= 0) userPresets[i] = p;
      else userPresets.push(p);
      return presets();
    },
    delete_preset: (a) => {
      const i = userPresets.findIndex((p) => p.name === a.name);
      if (i >= 0) userPresets.splice(i, 1);
      return presets();
    },
    pick_import: () => null,
    import_preset: () => null,
    export_preset: () => null,
    set_theme: () => null,
    set_auto_update: () => null,
    check_update: () => (params.get("update") === "1" ? { version: "9.9.9", pageUrl: "https://github.com/" } : null),
    install_update: () => {
      throw "Updates can't be installed in the browser preview.";
    },
    restart_after_update: () => null,
    open_url: () => null,
  };

  return {
    call: async <T>(command: string, args: Record<string, unknown> = {}) => {
      const fn = commands[command];
      if (!fn) throw `Mock has no command ${command}`;
      return fn(args) as T;
    },
    onGameState: async (handler) => {
      listeners.push(handler);
      handler(running);
    },
    window: {
      onCloseRequested: async () => {},
      destroy: async () => {},
      minimize: async () => {},
      setTheme: async () => {},
    },
  };
}
