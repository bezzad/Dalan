// CLI-109: the dashboard's list pages (My bots, My apps, Access keys), like ngrok's: a "New …" button and a Documentation
// menu, and with nothing in the list one empty state with both. No install or run steps here: they live in the public guides.
import { h } from "./dom.ts";
import type { TextKey } from "./i18n.ts";
import { glyph, type GlyphName } from "./icon.ts";

export type DocsKind = "bots" | "apps" | "keys";

/** A link of the Documentation menu: a public guide page of this app, or a plain file such as /llms.txt. */
export interface DocLink { text: TextKey; href: string }

/** CLI-109: the public pages each list page points to. Pure, so tests run without a browser. */
export function docLinks(kind: DocsKind): DocLink[] {
  const llms: DocLink = { text: "docsLlms", href: "/llms.txt" };
  switch (kind) {
    case "bots": return [{ text: "guideTitle", href: "/guide/bot" }, llms];
    case "apps": return [{ text: "guideSiteTitle", href: "/guide/site" }, { text: "guideLoginLink", href: "/guide/login" }, llms];
    case "keys": return [llms, { text: "guideTitle", href: "/guide/bot" }, { text: "guideSiteTitle", href: "/guide/site" }];
  }
}

/** The primary "New …" button, with a plus. */
export function newButton(text: string, onclick: () => void): HTMLButtonElement {
  return h("button", { type: "button", class: "primary new", onclick }, glyph("plus"), h("span", {}, text));
}

/** The Documentation button: a small menu of public pages. A click outside or Escape closes it. */
export function docsMenu(kind: DocsKind, t: (key: TextKey) => string, go: (path: string) => void): HTMLElement {
  const menu = h("details", { class: "menu docs" });
  const close = () => { menu.open = false; };
  const away = (event: Event) => { if (!menu.contains(event.target as Node)) close(); };
  const escape = (event: KeyboardEvent) => { if (event.key === "Escape") close(); };
  menu.addEventListener("toggle", () => {
    if (menu.open) {
      document.addEventListener("pointerdown", away, true);
      document.addEventListener("keydown", escape);
    } else {
      document.removeEventListener("pointerdown", away, true);
      document.removeEventListener("keydown", escape);
    }
  });
  const links = docLinks(kind).map(link => {
    const file = /\.[a-z]+$/.test(link.href);
    return h("a", {
      class: "item",
      href: link.href,
      ...(file ? { target: "_blank", rel: "noopener" } : {}),
      onclick: (event: Event) => {
        close();
        if (file) return;
        event.preventDefault();
        go(link.href);
      },
    }, glyph("book"), h("span", {}, t(link.text)));
  });
  menu.append(h("summary", {}, glyph("book"), h("span", {}, t("documentation")), glyph("down")), h("div", { class: "panel" }, ...links));
  return menu;
}

/** CLI-109: an empty list: an icon on a soft square, a title, one short paragraph, then "New …" and Documentation. */
export function emptyState(icon: GlyphName, title: string, text: string, ...actions: HTMLElement[]): HTMLElement {
  return h("div", { class: "empty-state" },
    h("span", { class: "empty-icon" }, glyph(icon)),
    h("h2", {}, title),
    h("p", {}, text),
    h("div", { class: "row wrap" }, ...actions));
}
