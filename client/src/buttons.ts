// CLI-170: the one look of every link and action on the site (docs/UI.md "Buttons and links"). A link to another page is
// an `a.button`, never bare underlined text; Back is a small button with an arrow. Only these helpers make them.
import { h } from "./dom.ts";
import { glyph, type GlyphName } from "./icon.ts";

/** primary: the one main action of a card or row (green); plain: every other action and page link; danger: removes. */
export type Variant = "primary" | "plain" | "danger";

export interface LinkOptions {
  /** Opens a path of this app without a page load. Left out: the browser opens it (a file, or another site). */
  go?: (path: string) => void;
  variant?: Variant;
  small?: boolean;
  /** A glyph before the words. */
  glyph?: GlyphName;
  /** Another site: a new tab, no referrer, and the ↗ mark after the words; its address reads left to right. */
  external?: boolean;
  /** Runs before `go`, for example to close a menu. */
  before?: () => void;
}

/** The class list of a button or a link button. */
export function buttonClass(variant: Variant = "plain", small = false, ...more: string[]): string {
  return ["button", ...(variant === "plain" ? [] : [variant]), ...(small ? ["small"] : []), ...more].join(" ");
}

/** CLI-170: a link that looks and works like a button: in-app paths keep the app's own navigation. */
export function linkButton(href: string, label: string | Node, options: LinkOptions = {}): HTMLAnchorElement {
  const { go, variant = "plain", small = false, external = false, before } = options;
  return h("a", {
    class: buttonClass(variant, small, ...(external ? ["out"] : [])),
    href,
    ...(external ? { target: "_blank", rel: "noopener noreferrer", dir: "ltr" } : {}),
    onclick: (event: Event) => {
      before?.();
      if (!go || external) return;
      event.preventDefault();
      go(href);
    },
  }, ...(options.glyph ? [glyph(options.glyph)] : []), typeof label === "string" ? h("span", {}, label) : label,
  ...(external ? [glyph("out")] : []));
}

/** CLI-170: Back: a small plain button with an arrow that points to the start side. */
export function backButton(label: string, onclick: () => void, small = true, more = ""): HTMLButtonElement {
  return h("button", { type: "button", class: ["back", ...(small ? ["small"] : []), ...(more ? [more] : [])].join(" "), onclick },
    glyph("back"), h("span", {}, label));
}

/** CLI-170: a small action beside a row's text (Mark read, End, Change); `danger` when it removes something. */
export function smallButton(label: string, onclick: () => void, variant: Variant = "plain"): HTMLButtonElement {
  return h("button", { type: "button", class: variant === "plain" ? "small" : `small ${variant}`, onclick }, label);
}
