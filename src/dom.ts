// Tiny element builder: h("button", { class: "x", onclick: fn, "aria-label": "..." }, "text", child).
type Child = Node | string | number | null | undefined | false;
type Props = Record<string, unknown>;

export function h<K extends keyof HTMLElementTagNameMap>(tag: K, props: Props = {}, ...children: Child[]): HTMLElementTagNameMap[K] {
  const el = document.createElement(tag);
  for (const [name, value] of Object.entries(props)) {
    if (value === undefined || value === null || value === false) continue;
    if (name.startsWith("on") && typeof value === "function") {
      el.addEventListener(name.slice(2), value as EventListener);
    } else if (name === "class") {
      el.className = String(value);
    } else if (name === "dataset") {
      Object.assign(el.dataset, value as Record<string, string>);
    } else if (name in el && !name.includes("-")) {
      (el as unknown as Record<string, unknown>)[name] = value;
    } else {
      el.setAttribute(name, value === true ? "" : String(value));
    }
  }
  append(el, children);
  return el;
}

export function append(el: Element, children: Child[]): void {
  for (const c of children) {
    if (c === null || c === undefined || c === false) continue;
    el.append(typeof c === "number" ? String(c) : c);
  }
}

export function replaceChildren(el: Element, ...children: Child[]): void {
  el.replaceChildren();
  append(el, children);
}

// The app's switch, purely visual. Rows and buttons around it carry the role and state.
export function switchVisual(state: "on" | "off" | "partial", small = false): HTMLSpanElement {
  return h("span", { class: small ? "switch small" : "switch", "data-state": state, "aria-hidden": "true" }, h("span", { class: "knob" }));
}
