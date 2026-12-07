// Drives the real app window through WebView2's DevTools port: checks rendering, IPC commands and a save to a temp copy.
// Usage: node tools/smoke.mjs <port> <tempIni> <screenshot.png>
import { readFileSync, writeFileSync } from "node:fs";

const [port, tempIni, shotPath] = process.argv.slice(2);
const results = [];
const check = (name, ok, detail = "") => {
  const line = `${ok ? "PASS" : "FAIL"} ${name}${detail ? ` (${detail})` : ""}`;
  results.push(line);
  console.log(line);
};

async function target() {
  for (let i = 0; i < 60; i++) {
    try {
      const list = await (await fetch(`http://127.0.0.1:${port}/json`)).json();
      const page = list.find((t) => t.type === "page");
      if (page) return page;
    } catch {}
    await new Promise((r) => setTimeout(r, 500));
  }
  throw new Error("WebView2 DevTools port never came up");
}

const page = await target();
const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise((r) => ws.addEventListener("open", r, { once: true }));
ws.addEventListener("close", () => {
  console.log("FAIL connection to the window closed (the app exited or the page reloaded)");
  process.exit(1);
});
let id = 0;
const pending = new Map();
ws.addEventListener("message", (e) => {
  const msg = JSON.parse(e.data);
  if (msg.id && pending.has(msg.id)) {
    pending.get(msg.id)(msg);
    pending.delete(msg.id);
  }
});
const send = (method, params = {}) =>
  new Promise((resolve) => {
    const n = ++id;
    pending.set(n, resolve);
    ws.send(JSON.stringify({ id: n, method, params }));
  });
const evaluate = async (expression) => {
  const r = await send("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true });
  if (r.result?.exceptionDetails) throw new Error(JSON.stringify(r.result.exceptionDetails).slice(0, 400));
  return r.result?.result?.value;
};
const wait = (ms) => new Promise((r) => setTimeout(r, ms));

// Wait for the app to finish its first render.
let rows = 0;
for (let i = 0; i < 40 && rows === 0; i++) {
  rows = await evaluate("document.querySelectorAll('.row').length");
  if (!rows) await wait(250);
}
check("window renders 13 quick-toggle rows", rows === 13, `got ${rows}`);
check("display font loaded", await evaluate("document.fonts.check('600 20px \"Barlow Condensed\"')"));
const pill = await evaluate("document.querySelector('.pill').textContent");
check("status pill shows game state", /ARK is (running|closed)/.test(pill), pill);
check("game path shown", (await evaluate("document.querySelector('.path').textContent")).includes("..."));
check("presets listed", (await evaluate("document.querySelectorAll('.preset').length")) >= 3);

// Flip a row and check the UI responds.
const before = await evaluate("document.querySelectorAll('.row')[12].getAttribute('aria-checked')");
await evaluate("document.querySelectorAll('.row')[12].click()");
await wait(300);
const after = await evaluate("document.querySelectorAll('.row')[12].getAttribute('aria-checked')");
check("clicking a row flips it", before !== after, `${before} -> ${after}`);
check("save button shows unsaved changes", await evaluate("document.querySelector('.save').classList.contains('has-changes') || document.querySelector('.save').textContent.includes('ARK closes')"));

// All settings tab.
await evaluate("document.querySelectorAll('.tab')[1].click()");
await wait(400);
const tableRows = await evaluate("document.querySelectorAll('.table tbody tr').length");
check("all-settings table lists every line", tableRows >= 160, `got ${tableRows}`);

// IPC straight to the backend, against the temp copy only.
const inv = (cmd, args) => `window.__TAURI_INTERNALS__.invoke(${JSON.stringify(cmd)}, ${JSON.stringify(args ?? {})})`;
const info = await evaluate(inv("app_info"));
const expectedVersion = JSON.parse(readFileSync(new URL("../package.json", import.meta.url), "utf8")).version;
check("app_info over IPC", info && info.version === expectedVersion, info && info.version);
const desc = await evaluate(inv("describe_key", { key: "FogDensity" }));
check("describe_key over IPC", desc && desc.pvp === true && desc.category.length > 0);
const profile = await evaluate(inv("load_profile", { path: tempIni }));
check("load_profile over IPC", profile && profile.entries.length > 100, profile && `${profile.entries.length} lines`);
const original = readFileSync(tempIni, "utf8");
const edited = profile.entries.map((e) => (e.key === "FogDensity" ? { ...e, enabled: false } : e));
const saved = await evaluate(inv("save_profile", { path: tempIni, entries: edited, keepReadOnly: false }));
const after2 = readFileSync(tempIni, "utf8");
check("save_profile writes the temp copy", saved && after2 !== original && after2.includes(";+CVars=FogDensity=0.0"));
const presets = await evaluate(inv("save_preset", { name: "Smoke test", entries: edited, overwrite: true }));
check("save_preset over IPC", Array.isArray(presets) && presets.some((p) => p.name === "Smoke test"));
const update = await evaluate(`${inv("check_update")}.then(r => r === null ? "none" : r.version).catch(e => "error: " + e)`);
check("check_update reaches GitHub", !String(update).startsWith("error"), String(update));

// Screenshot from inside the webview (works while the window is off-screen).
await evaluate("document.querySelectorAll('.tab')[0].click()");
await wait(400);
const shot = await send("Page.captureScreenshot", { format: "png" });
if (shot.result?.data) writeFileSync(shotPath, Buffer.from(shot.result.data, "base64"));
check("screenshot captured", !!shot.result?.data);

ws.removeAllListeners?.("close");
process.exit(results.some((r) => r.startsWith("FAIL")) ? 1 : 0);
