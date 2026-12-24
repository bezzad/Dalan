// CLI-131, CLI-132: the cookie pill and the privacy preferences page. Dalan keeps only what it needs to work (the audit is
// in openspec change m70), so the choice changes nothing today; it is kept so that a later optional item starts off.
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";
import type { Lang, LangStorage } from "./i18n.ts";
import { privacyPrefs } from "./pages.ts";
import { toast } from "./toast.ts";

/** `required`: Reject (only what is needed); `all`: Accept. */
export type ConsentChoice = "required" | "all";

export const consentKey = "dalan.consent";
export const preferencesPath = "/privacy-preferences";

/** CLI-131: the choice of this browser. A storage that fails (private mode) keeps it for this page load only. */
export class Consent {
  private readonly storage: LangStorage;
  choice: ConsentChoice | null;

  constructor(storage: LangStorage) {
    this.storage = storage;
    let kept: string | null = null;
    try {
      kept = storage.getItem(consentKey);
    } catch {
      // Nothing kept: the pill shows.
    }
    this.choice = kept === "required" || kept === "all" ? kept : null;
  }

  choose(choice: ConsentChoice): void {
    this.choice = choice;
    try {
      this.storage.setItem(consentKey, choice);
    } catch {
      // Kept for this page load only.
    }
  }
}

/** CLI-131: the pill shows until a choice is made, but never over a bot's chat or on the preferences page itself. */
export function showsNotice(path: string, choice: ConsentChoice | null): boolean {
  return choice === null && path !== preferencesPath && !path.startsWith("/@");
}

/** CLI-131: "We use cookies" with the gear, ✕ and ✓, at the bottom in the middle. */
export function cookieNotice(consent: Consent, lang: Lang, go: (path: string) => void): HTMLElement {
  const words = privacyPrefs[lang];
  const pill = h("div", { class: "cookie-notice", role: "region", "aria-label": words.settings });
  const pick = (choice: ConsentChoice) => () => {
    consent.choose(choice);
    pill.remove();
  };
  const round = (label: string, name: "x" | "tick", onclick: () => void) =>
    h("button", { type: "button", class: "round", title: label, "aria-label": label, onclick }, glyph(name));
  pill.append(
    h("span", {}, words.notice),
    h("a", { href: preferencesPath, class: "round", title: words.settings, "aria-label": words.settings, onclick: event => {
      event.preventDefault();
      go(preferencesPath);
    } }, glyph("cog")),
    round(words.reject, "x", pick("required")),
    round(words.accept, "tick", pick("all")));
  return pill;
}

/** CLI-132: a switch drawn from a checkbox (`role="switch"`). Both switches of the page are read-only today. */
function switchBox(label: string, checked: boolean): HTMLInputElement {
  return h("input", { type: "checkbox", role: "switch", class: "switch", "aria-label": label, checked, disabled: true });
}

/** CLI-132: the body of `/privacy-preferences`. `privacyLink` is the link to `/privacy`. */
export function privacyPreferences(consent: Consent, lang: Lang, privacyLink: (label: string) => HTMLElement): HTMLElement[] {
  const words = privacyPrefs[lang];
  const optional = switchBox(words.optional, consent.choice === "all");
  const choose = (choice: ConsentChoice) => () => {
    consent.choose(choice);
    optional.checked = choice === "all";
    toast(words.saved);
  };
  const item = (title: string, text: string, rows: HTMLElement[]) => h("details", { class: "prefs-item" },
    h("summary", {}, glyph("chevron"), h("span", {}, h("strong", {}, title), h("span", { class: "note" }, text))),
    h("dl", { class: "facts" }, ...rows));
  const required = words.items.map(entry => item(entry.title, entry.text, entry.keeps.flatMap(keep => [
    h("dt", {}, h("code", { dir: "ltr" }, keep.name), h("span", { class: "note" }, keep.cookie || /^__(Host|Secure)-/.test(keep.name) ? words.cookie : words.storage)),
    h("dd", {}, keep.what),
  ])));
  return [
    h("h2", { class: "title" }, words.title),
    h("p", { class: "prefs-lead" }, words.intro),
    h("div", { class: "row" }, privacyLink(words.privacyButton)),
    h("section", { class: "card prefs" },
      h("h2", {}, words.cardTitle),
      h("p", { class: "note" }, words.cardText),
      h("div", { class: "prefs-row choices" }, h("h3", {}, words.choices),
        h("div", { class: "actions" },
          h("button", { type: "button", class: "small", onclick: choose("required") }, words.rejectAll),
          h("button", { type: "button", class: "small", onclick: choose("all") }, words.acceptAll))),
      h("div", { class: "prefs-group" },
        h("div", { class: "prefs-row" }, h("h3", {}, words.required),
          h("label", { class: "always" }, h("span", {}, words.alwaysOn), switchBox(words.required, true))),
        ...required),
      h("div", { class: "prefs-group" },
        h("div", { class: "prefs-row" }, h("h3", {}, words.optional), optional),
        h("div", { class: "prefs-none" }, h("strong", {}, words.noneTitle), h("span", { class: "note" }, words.noneText)))),
  ];
}
