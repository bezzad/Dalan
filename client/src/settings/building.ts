// CLI-77: the Building group has only the Access keys section (the keys and the ready prompt), for an approved builder or
// an admin (CLI-30). There is no Builder section: My bots and My apps say what a user who cannot build yet must do (CLI-23).
import { agentsPart } from "../agents.ts";
import type { App } from "../app.ts";
import { h } from "../dom.ts";

export function keysSection(app: App): HTMLElement {
  return h("div", { class: "rows" }, agentsPart(app));
}
