// CLI-39: "My apps": the builder's sites (SITE-16), one row each (name, address, online), kept fresh while the screen is
// open, "New app" and Documentation (CLI-110). A row opens the app's own page (CLI-140, appPage.ts), where it is changed.
// The setup steps (install, log in, keep it online) are the public guide /guide/site, not here.
import { backButton } from "./buttons.ts";
import { api, type MySites, type OAuthApp, type Site } from "./api.ts";
import { errorText, type App, type Screen } from "./app.ts";
import { defaultSiteName, httpCommand } from "./appGuide.ts";
import { appPath, codeBlock } from "./appPage.ts";
import { h } from "./dom.ts";
import { aiButton, docsMenu, emptyState, newButton } from "./listPage.ts";
import { builderStep } from "./builder.ts";
import { consoleGuidePath } from "./consoleGuide.ts";
import { glyph } from "./icon.ts";
import { builderView } from "./panels.ts";
import { guidePath } from "./setupFlow.ts";
import { loginAppsPart } from "./loginApps.ts";
import { toast } from "./toast.ts";

/** CLI-39: how often the list asks again, so "online" follows the agent. */
const refreshMs = 10_000;

export function appsScreen(app: App): Screen {
  const t = app.language.t.bind(app.language);
  const failed = (failure: unknown) => toast(t(errorText(failure)), "error");
  const body = h("div", { class: "scroller" });
  const element = h("main", { class: "wide" });
  const title = (...actions: HTMLElement[]) => h("header", {},
    backButton(t("back"), () => app.go("/")),
    h("h1", {}, t("myApps")), ...actions);
  element.replaceChildren(title(), body);

  if (builderView(app.user) !== "bots") {
    body.append(builderStep(app));
    return { element };
  }

  // Keep the site list usable if the independent app request fails.
  Promise.all([api.mySites(), api.loginApps().catch(failure => {
    failed(failure);
    return [] as OAuthApp[];
  })]).then(([mine, apps]) => draw(mine, apps)).catch(failed);
  return { element };

  /** CLI-110: the sites with "New app" and Documentation, or the empty state. No setup steps: /guide/site has them. */
  function draw(mine: MySites, apps: OAuthApp[]): void {
    const list = h("ul", { class: "rows app-list" });
    let open = false;
    const creating = newAppForm(mine, site => {
      const wasEmpty = mine.sites.length === 0;
      mine.sites = [...mine.sites.filter(other => other.id !== site.id), site].sort((a, b) => a.name.localeCompare(b.name));
      if (wasEmpty) render();
      else drawList();
    }, () => {
      open = false;
      render();
    });
    const create = () => newButton(t("newApp"), () => {
      open = true;
      render();
      creating.focus();
    });
    // CLI-150: the site guide in its AI mode; the prompt is there, not here.
    const withAi = () => aiButton(t("withAi"), () => app.go(guidePath("site", { mode: "ai" })));
    const docs = () => docsMenu("apps", t, path => app.go(path));
    const login = loginAppsPart(app, apps, render);
    // CLI-162: the console of this PC, from its guide (one ready command).
    const consoleButton = () => h("button", { type: "button", class: "console-open", onclick: () => app.go(consoleGuidePath) },
      glyph("terminal"), h("span", {}, t("consoleButton")));

    function render(): void {
      const off = mine.domain === "" ? [h("p", { class: "note", role: "status" }, t("sitesOff"))] : [];
      if (!open) creating.reset();
      if (mine.sites.length === 0 && !open && !login.busy) {
        element.replaceChildren(title(), body);
        body.replaceChildren(...off, emptyState("apps", t("appsEmptyTitle"), t("appsEmptyText"), create(), withAi(), consoleButton(), login.button(), docs()));
        return;
      }
      element.replaceChildren(title(create(), withAi(), consoleButton(), ...(login.form ? [] : [login.button()]), docs()), body);
      body.replaceChildren(...off, ...(login.form ? [login.form] : []), ...(open ? [creating.element] : []),
        ...(mine.sites.length > 0 ? [h("section", { class: "card" }, list)] : []), ...login.parts());
    }
    // The list follows the agent while this screen is open; it stops when the screen is gone.
    const timer = setInterval(() => {
      if (!element.isConnected) {
        clearInterval(timer);
        return;
      }
      api.mySites().then(fresh => {
        const emptied = (mine.sites.length === 0) !== (fresh.sites.length === 0);
        mine.sites = fresh.sites;
        if (emptied) render();
        else drawList();
      }).catch(() => { /* the next round tries again */ });
    }, refreshMs);
    // CLI-39: only the header of each app; the whole row opens its page. The address is text: a link holds no other link.
    const row = (site: Site) => h("li", {}, h("a", {
      class: "line",
      href: appPath(site.name),
      onclick: event => {
        event.preventDefault();
        app.go(appPath(site.name));
      },
    },
    h("div", { class: "who" },
      h("strong", { dir: "ltr" }, site.name),
      h("span", { class: "note", dir: "ltr" }, site.url)),
    h("span", { class: site.online ? "site-state on" : "site-state note" }, t(site.online ? "siteOnline" : "siteOffline"))));
    const drawList = () => list.replaceChildren(...mine.sites.map(row));

    drawList();
    render();
  }

  /**
   * CLI-39, CLI-110: "New app" opens this form: the port and a name; Create reserves the name (SITE-24). Then the one
   * command that puts this app online, with Copy, like a new bot's token; Close ends it.
   */
  function newAppForm(mine: MySites, reserved: (site: Site) => void, closed: () => void) {
    const port = h("input", { id: "app-port", type: "number", min: "1", max: "65535", value: "3000", dir: "ltr" });
    const name = h("input", { id: "site-name", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "off", required: true });
    const nameNote = h("p", { class: "note" });
    const update = () => {
      nameNote.textContent = t("siteNameNote").replace("{url}", `${mine.scheme}://${name.value.trim().toLowerCase() || "mysite"}.${mine.domain || "…"}`);
    };
    name.addEventListener("input", update);
    const submit = h("button", { type: "submit", class: "primary" }, t("createApp"));
    const cancel = h("button", { type: "button", onclick: closed }, t("cancel"));
    const fields = h("div", { class: "column" },
      h("div", { class: "fields" },
        h("div", { class: "field" }, h("label", { for: "site-name" }, t("siteName")), name, nameNote),
        h("div", { class: "field" }, h("label", { for: "app-port" }, t("appPort")), port)),
      h("div", { class: "row" }, submit, cancel));
    const element = h("form", {
      class: "card create",
      onsubmit: async event => {
        event.preventDefault();
        submit.disabled = true;
        try {
          const site = await api.reserveSite(name.value.trim().toLowerCase());
          reserved(site);
          toast(t("nameReserved").replace("{name}", site.name));
          element.replaceChildren(h("h2", {}, site.name), h("p", {}, t("appMadeNote")),
            codeBlock(httpCommand([{ port: Number(port.value) || 3000, name: site.name }]), t),
            h("div", { class: "row" }, h("button", { type: "button", onclick: closed }, t("close"))));
        } catch (failure) {
          failed(failure);
        } finally {
          submit.disabled = false;
        }
      },
    });
    const form = {
      element,
      reset(): void {
        name.value = mine.sites.length === 0 ? defaultSiteName(app.user) : "";
        port.value = "3000";
        update();
        element.replaceChildren(fields);
      },
      focus(): void { queueMicrotask(() => name.focus()); },
    };
    form.reset();
    return form;
  }
}
