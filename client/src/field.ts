import { h } from "./dom.ts";

/** A labelled control. The label action, when present, stays alongside the label. */
export function field(id: string, label: string, input: Node, action: Node | null = null): HTMLElement {
  const name = h("label", { for: id }, label);
  return h("div", { class: "field" }, action ? h("div", { class: "field-head" }, name, action) : name, input);
}
