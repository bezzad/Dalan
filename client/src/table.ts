import { h } from "./dom.ts";

/** Data table with scoped column headers and a named, keyboard-scrollable viewport. */
export function dataTable(label: string, columns: string[], rows: HTMLTableSectionElement,
  kind: "admin" | "traffic" = "admin"): HTMLElement {
  return h("div", {
    class: kind === "traffic" ? "table-wrap traffic" : "table-wrap",
    role: "region", "aria-label": label, tabindex: "0",
  }, h("table", { class: kind === "admin" ? "admin-table" : "" },
    h("thead", {}, h("tr", {}, ...columns.map(text => h("th", { scope: "col" }, text)))), rows));
}
