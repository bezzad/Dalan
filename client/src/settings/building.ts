// CLI-77: the Building group. The Builder section, for every user (CLI-23): a verified phone builds with no request
// (AUTH-39), so it says they can build, the phone note with its button, or the refused note. No buttons to My bots,
// My apps or Admin: the side menu has them (owner, 2026-11-28).
// The Access keys section (the keys and the ready prompt) only for an approved builder or an admin (CLI-30).
import { agentsPart } from "../agents.ts";
import type { App } from "../app.ts";
import { h } from "../dom.ts";
import { builderView } from "../panels.ts";
import { settingRow } from "./row.ts";

export function builderSection(app: App): HTMLElement {
  const t = app.language.t.bind(app.language);
  const open = (label: string, path: string) => h("button", { type: "button", onclick: () => app.go(path) }, label);
  const view = builderView(app.user);
  const state = view === "bots" ? h("p", { class: "note" }, t("builderCan"))
    : view === "phone" ? h("div", {}, h("p", { class: "note" }, t("phoneRequired")), open(t("verifyPhone"), "/account/profile"))
    : view === "closed" ? h("p", { class: "note" }, t("builderClosed"))
    : h("p", { class: "note" }, t("builderRefused"));
  return h("div", { class: "rows" }, settingRow(t("builderState"), t("builderStateHelp"), state));
}

export function keysSection(app: App): HTMLElement {
  return h("div", { class: "rows" }, agentsPart(app));
}
