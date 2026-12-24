// CLI-181: "My consoles" (/dashboard/consoles): each console of the user (a site in mode passkey, CLI-164) with its state,
// "Open console" and "Add a device" (the device page of SITE-61, where a device with the passkey shows the QR for a new one),
// and, while the console is not locked to its computer (SITE-62), the one command that locks it. The user menu shows the
// page only to a user who has a console; `knownConsole` keeps that answer for the menu.
import { backButton } from "./buttons.ts";
import { api, type MySites, type Site } from "./api.ts";
import { errorText, type App, type Screen } from "./app.ts";
import { builderStep } from "./builder.ts";
import { consoleSetupCommand } from "./appGuide.ts";
import { consoleGuidePath, consoleSitesOf } from "./consoleGuide.ts";
import { h } from "./dom.ts";
import { command } from "./flow.ts";
import { glyph } from "./icon.ts";
import { emptyState } from "./listPage.ts";
import { builderView, type BuilderState } from "./panels.ts";
import { consoleOpenUrl, devicePageUrl } from "./siteLanguage.ts";
import { toast } from "./toast.ts";

/** CLI-181: how often the list asks again, so "online" follows the agent (as My apps, CLI-39). */
const refreshMs = 10_000;

type MenuUser = { id: number; builder: BuilderState; admin: boolean; has_phone: boolean };

/** CLI-181: the last known answer per user: does the user have a console? */
const known = new Map<number, boolean>();

/** CLI-181: whether the user menu shows "My consoles"; false until the first answer. */
export function knownConsole(user: { id: number }): boolean {
  return known.get(user.id) ?? false;
}

/**
 * CLI-181: asks the server; `changed` runs only when the answer differs from the known one. A user who cannot build has none.
 * `again` false asks only when there is no answer yet (each screen draws the header anew).
 */
export function checkConsole(user: MenuUser, changed: () => void, again = true): void {
  if (builderView(user) !== "bots" || (!again && known.has(user.id))) return;
  // The caller drew with this answer; it draws again only when the server says otherwise.
  const drawn = knownConsole(user);
  api.mySites().then(mine => {
    const has = consoleSitesOf(mine).length > 0;
    known.set(user.id, has);
    if (has !== drawn) changed();
  }).catch(() => { /* the next menu opening asks again */ });
}

/** CLI-181: a button that opens another site's page in a new tab (docs/UI.md: a button, never a bare link). */
function openButton(label: string, url: string, primary: boolean, glyphName: "terminal" | "plus"): HTMLButtonElement {
  return h("button", { type: "button", class: primary ? "primary small" : "small", onclick: () => window.open(url, "_blank", "noopener") },
    glyph(glyphName), h("span", {}, label));
}

export function consolesScreen(app: App): Screen {
  const t = app.language.t.bind(app.language);
  const body = h("div", { class: "scroller" });
  const element = h("main", { class: "wide" },
    h("header", {}, backButton(t("back"), () => app.go("/")), h("h1", {}, t("myConsoles"))),
    body);

  if (builderView(app.user) !== "bots") {
    body.append(builderStep(app));
    return { element };
  }

  const install = () => h("button", { type: "button", class: "primary", onclick: () => app.go(consoleGuidePath) },
    glyph("terminal"), h("span", {}, t("installConsole")));

  const row = (site: Site) => h("li", { class: "console-row" },
    h("div", { class: "line" },
      h("div", { class: "who" },
        h("strong", { dir: "ltr" }, site.name),
        h("span", { class: "note", dir: "ltr" }, site.url)),
      // CLI-195: the state is the documented status badge (docs/UI.md "Settings").
      h("span", { class: site.online ? "badge ok" : "badge off" }, t(site.online ? "siteOnline" : "siteOffline"))),
    h("div", { class: "row wrap" },
      openButton(t("consoleOpen"), consoleOpenUrl(site.url, app.language.current), true, "terminal"),
      openButton(t("addDevice"), devicePageUrl(site.url, app.language.current), false, "plus")),
    // SITE-62: a console set up before the lock: one more setup on its computer locks it.
    // CLI-195: the sentence, then the command on its own full-width line (docs/UI.md "Note and status boxes").
    ...(site.locked === false ? [h("div", { class: "note-box console-lock", role: "status" },
      h("p", {}, t("consoleNotLocked")), command(consoleSetupCommand(site.name), t))] : []));

  function draw(mine: MySites): void {
    const consoles = consoleSitesOf(mine);
    known.set(app.user.id, consoles.length > 0);
    if (consoles.length === 0) {
      body.replaceChildren(emptyState("terminal", t("consolesEmptyTitle"), t("guideConsoleIntro"), install()));
      return;
    }
    // CLI-195: the "Add a device" help is said once for the page, not under every console.
    body.replaceChildren(h("section", { class: "card console-card-list" },
      h("p", { class: "note" }, t("addDeviceNote")),
      h("ul", { class: "rows console-list" }, ...consoles.map(row))));
  }

  api.mySites().then(draw).catch(failure => toast(t(errorText(failure)), "error"));
  // The list follows the agent while this screen is open; it stops when the screen is gone.
  const timer = setInterval(() => {
    if (!element.isConnected) {
      clearInterval(timer);
      return;
    }
    api.mySites().then(draw).catch(() => { /* the next round tries again */ });
  }, refreshMs);
  return { element };
}
