// One <dialog> reused for confirmations, choices and the "name this preset" prompt.
import { h, replaceChildren } from "./dom";

export type ModalButton = { label: string; value: string; primary?: boolean };

export type ModalOptions = {
  title: string;
  body?: string;
  buttons: ModalButton[];
  input?: { label: string; value: string; placeholder?: string };
};

export type ModalResult = { choice: string | null; text: string };

export function ask(options: ModalOptions): Promise<ModalResult> {
  const dialog = document.getElementById("modal") as HTMLDialogElement;
  return new Promise((resolve) => {
    let input: HTMLInputElement | null = null;
    const done = (choice: string | null) => {
      dialog.close();
      resolve({ choice, text: input ? input.value.trim() : "" });
    };
    const buttons = options.buttons.map((b) =>
      h("button", { class: b.primary ? "btn primary" : "btn", type: "button", onclick: () => done(b.value) }, b.label),
    );
    const form = h("form", {
      method: "dialog",
      onsubmit: (e: Event) => {
        e.preventDefault();
        const primary = options.buttons.find((b) => b.primary);
        done(primary ? primary.value : null);
      },
    });
    if (options.input) {
      input = h("input", { class: "text-input", type: "text", value: options.input.value, placeholder: options.input.placeholder ?? "", "aria-label": options.input.label });
      form.append(h("label", { class: "field" }, h("span", {}, options.input.label), input));
    }
    form.append(h("div", { class: "modal-actions" }, ...buttons));
    replaceChildren(
      dialog,
      h("h2", { class: "modal-title" }, options.title),
      options.body ? h("p", { class: "modal-body" }, options.body) : null,
      form,
    );
    dialog.oncancel = (e) => {
      e.preventDefault();
      done(null);
    };
    dialog.showModal();
    (input ?? (buttons.find((_, i) => options.buttons[i].primary) || buttons[0]))?.focus();
    input?.select();
  });
}

export async function confirm(title: string, body: string, yes: string, no = "Cancel"): Promise<boolean> {
  const r = await ask({ title, body, buttons: [{ label: no, value: "no" }, { label: yes, value: "yes", primary: true }] });
  return r.choice === "yes";
}

export async function inform(title: string, body: string): Promise<void> {
  await ask({ title, body, buttons: [{ label: "OK", value: "ok", primary: true }] });
}
