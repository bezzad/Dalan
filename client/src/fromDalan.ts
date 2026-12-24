// CLI-202: the showcase's part about Dalan's own product, the console: real pictures, the preview a visitor can operate
// (CLI-205) and one button to its page. It is framed and named apart, so it never reads as a customer's work.
import { linkButton } from "./buttons.ts";
import { consoleDemo } from "./consoleDemo.ts";
import { h } from "./dom.ts";
import type { Lang } from "./pages.ts";
import { deviceFrame } from "./shots.ts";
import { words } from "./story.ts";

const id = "from-dalan";

const text = {
  fa: { jump: "محصول خود دالان: کنسول را امتحان کنید", title: "از خود دالان", name: "کنسول دالان",
    line: "دستیارهای هوش مصنوعی و ترمینال کامپیوترتان را از مرورگر گوشی هدایت کنید.", more: "آشنایی با کنسول" },
  en: { jump: "From Dalan itself: try the console", title: "From Dalan", name: "Dalan Console",
    line: "Run your AI assistants and your computer's terminal from your phone's browser.", more: "About the console" },
} as const;

/** The button under the page's title, so the part is found above the customers' work. */
export function fromDalanJump(lang: Lang): HTMLElement {
  return h("div", { class: "row" }, h("button", { type: "button", class: "small jump", onclick: () => {
    const still = typeof matchMedia === "function" && matchMedia("(prefers-reduced-motion: reduce)").matches;
    const part = document.getElementById(id);
    // The focus goes along, so Tab and a screen reader continue in the part.
    part?.focus({ preventScroll: true });
    part?.scrollIntoView({ behavior: still ? "auto" : "smooth" });
  } }, text[lang].jump));
}

export function fromDalan(lang: Lang, n: (value: number) => string, go: (path: string) => void): HTMLElement {
  const t = text[lang];
  return h("section", { id, class: "from-dalan tone-amber", tabindex: "-1", "aria-labelledby": `${id}-title` },
    h("h2", { id: `${id}-title` }, t.title),
    h("h3", {}, ...words(lang, t.name)),
    h("p", {}, ...words(lang, t.line)),
    h("div", { class: "device-pair" }, deviceFrame("desktop-threads", lang), deviceFrame("threads", lang)),
    consoleDemo(lang, n),
    h("div", { class: "row" }, linkButton("/console", t.more, { go, variant: "primary" })));
}
