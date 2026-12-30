// CLI-143: Dalan's own question and message boxes. The browser's confirm() and alert() show "dalanet.ir says", in the
// browser's look, not Dalan's; they are never used. Both are a `dialog.modal` (docs/UI.md), in the page's language.
import { h } from "./dom.ts";
import type { TextKey } from "./i18n.ts";
import { track } from "./overlays.ts";

type Translate = (key: TextKey) => string;

/** Shows `dialog` and resolves with its `returnValue` once it closes; a new screen closes it with "". */
function show(dialog: HTMLDialogElement): Promise<string> {
  return new Promise(resolve => {
    const untrack = track(() => dialog.close());
    dialog.addEventListener("close", () => {
      untrack();
      dialog.remove();
      resolve(dialog.returnValue);
    });
    document.body.append(dialog);
    dialog.showModal();
  });
}

/**
 * Asks `text` before a step with no way back (docs/UI.md). The yes button says the step itself (`yes`, like "Delete"),
 * red when `danger`. Cancel, Esc, a press outside and a new screen all answer no.
 */
export async function ask(t: Translate, text: string, yes: TextKey, danger = false): Promise<boolean> {
  const cancel = h("button", { type: "submit", value: "no" }, t("cancel"));
  const ok = h("button", { type: "submit", value: "yes", class: danger ? "danger" : "primary" }, t(yes));
  const dialog = h("dialog", { class: "modal ask", role: "alertdialog", "aria-modal": "true", "aria-label": text },
    h("form", { method: "dialog" }, h("p", {}, text), h("div", { class: "row end wrap" }, cancel, ok)));
  outsideCloses(dialog);
  const answer = show(dialog);
  // The safe answer has the focus, so a stray Enter never deletes.
  cancel.focus();
  return await answer === "yes";
}

/** CLI-214: asks which one of `options` it is, each a button with its words. Cancel, Esc and a press outside answer null. */
export async function choose<K extends TextKey>(t: Translate, text: string, options: readonly K[]): Promise<K | null> {
  const cancel = h("button", { type: "submit", value: "" }, t("cancel"));
  const dialog = h("dialog", { class: "modal ask", role: "alertdialog", "aria-modal": "true", "aria-label": text },
    h("form", { method: "dialog" }, h("p", {}, text), h("div", { class: "row end wrap" }, cancel,
      ...options.map(option => h("button", { type: "submit", value: option }, t(option))))));
  outsideCloses(dialog);
  const answer = show(dialog);
  cancel.focus();
  const chosen = await answer;
  return options.find(option => option === chosen) ?? null;
}

/** Shows `text` with one Close button, as a bot's answer with show_alert (CLI-13). */
export async function tell(t: Translate, text: string): Promise<void> {
  const close = h("button", { type: "submit", class: "primary" }, t("close"));
  const dialog = h("dialog", { class: "modal ask", role: "alertdialog", "aria-modal": "true", "aria-label": text },
    h("form", { method: "dialog" }, h("p", { dir: "auto" }, text), h("div", { class: "row end" }, close)));
  outsideCloses(dialog);
  const shown = show(dialog);
  close.focus();
  await shown;
}

/** A press on the backdrop (outside the box) closes it, as no. */
function outsideCloses(dialog: HTMLDialogElement): void {
  dialog.addEventListener("click", event => {
    if (event.target !== dialog) return;
    const r = dialog.getBoundingClientRect();
    const inside = event.clientX >= r.left && event.clientX <= r.right && event.clientY >= r.top && event.clientY <= r.bottom;
    if (!inside) dialog.close("");
  });
}
