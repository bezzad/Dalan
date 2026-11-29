// CLI-39: "My apps": the builder's sites (SITE-16), kept fresh while the screen is open, "New app" and Documentation
// (CLI-110). The setup steps (install, log in, keep it online) are the public guide /guide/site, not here.
import { api, type LoginClient, type MySites, type Site } from "./api.ts";
import { errorText, type App, type Screen } from "./app.ts";
import { defaultSiteName, httpCommand } from "./appGuide.ts";
import { h } from "./dom.ts";
import { docsMenu, emptyState, newButton } from "./listPage.ts";
import { discoveryUrl, loginSwitches, modeFor, passkeyCommands } from "./loginGuide.ts";
import { builderStep } from "./builder.ts";
import { builderView } from "./panels.ts";
import { toast } from "./toast.ts";

/** CLI-39: how often the list asks again, so "online" follows the agent. */
const refreshMs = 10_000;

export function appsScreen(app: App): Screen {
  const t = app.language.t.bind(app.language);
  const failed = (failure: unknown) => toast(t(errorText(failure)), "error");
  const body = h("div", { class: "scroller" });
  const element = h("main", { class: "wide" });
  const title = (...actions: HTMLElement[]) => h("header", {},
    h("button", { type: "button", class: "link", onclick: () => app.go("/") }, t("back")),
    h("h1", {}, t("myApps")), ...actions);
  element.replaceChildren(title(), body);

  if (builderView(app.user) !== "bots") {
    body.append(builderStep(app));
    return { element };
  }

  Promise.all([api.mySites(), api.publicSettings(), api.loginClients().catch(() => [] as LoginClient[])])
    .then(([mine, settings, clients]) => draw(mine, settings.site_url, clients))
    .catch(failed);
  return { element };

  /** CLI-110: the sites with "New app" and Documentation, or the empty state. No setup steps: /guide/site has them. */
  function draw(mine: MySites, siteUrl: string, clients: LoginClient[]): void {
    const logins = loginCard(mine, siteUrl, clients);
    const list = h("ul", { class: "rows" });
    let open = false;
    const creating = newAppForm(mine, site => {
      const wasEmpty = mine.sites.length === 0;
      mine.sites = [...mine.sites.filter(other => other.id !== site.id), site].sort((a, b) => a.name.localeCompare(b.name));
      logins.draw();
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
    const docs = () => docsMenu("apps", t, path => app.go(path));

    function render(): void {
      const off = mine.domain === "" ? [h("p", { class: "note", role: "status" }, t("sitesOff"))] : [];
      if (!open) creating.reset();
      if (mine.sites.length === 0 && !open) {
        element.replaceChildren(title(), body);
        body.replaceChildren(...off, emptyState("apps", t("appsEmptyTitle"), t("appsEmptyText"), create(), docs()));
        return;
      }
      element.replaceChildren(title(create(), docs()), body);
      body.replaceChildren(...off, ...(open ? [creating.element] : []),
        ...(mine.sites.length > 0 ? [h("section", { class: "card" }, list), logins.element] : []));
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
    const drawList = () => list.replaceChildren(...mine.sites.map(site => h("li", {},
      h("div", { class: "line" },
        h("div", { class: "who" },
          h("strong", { dir: "ltr" }, site.name),
          h("a", { class: "note", dir: "ltr", href: site.url, target: "_blank", rel: "noopener" }, site.url)),
        h("span", { class: site.online ? "site-state on" : "site-state note" }, t(site.online ? "siteOnline" : "siteOffline")),
        h("button", { type: "button", class: "small danger", onclick: () => void remove(site) }, t("delete"))))));

    async function remove(site: Site): Promise<void> {
      if (!confirm(t("deleteSiteConfirm").replace("{name}", site.name))) return;
      try {
        await api.deleteSite(site.id);
        mine.sites = mine.sites.filter(other => other.id !== site.id);
        logins.draw();
        if (mine.sites.length === 0) render();
        else drawList();
        toast(t("siteDeleted"));
      } catch (failure) {
        failed(failure);
      }
    }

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
            codeBlock(httpCommand([{ port: Number(port.value) || 3000, name: site.name }])),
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

  /**
   * CLI-97: Login with Dalan for each site: the switch (AUTH-40), the client id, New secret (shown once, with Copy), the discovery
   * address, "Require login on the proxy" (SITE-26) and "Only me, with my passkey" (CLI-139). Drawn again only when the sites change, so a secret on screen stays.
   */
  function loginCard(mine: MySites, siteUrl: string, clients: LoginClient[]): { element: HTMLElement; draw: () => void } {
    const on = new Set(clients.map(client => client.client_id));
    const secrets = new Map<string, string>();
    /** The person pressed Cancel: the switch goes back, with no error. */
    const kept = new Error("kept");
    const list = h("div", {});
    const element = h("section", { class: "card column" },
      h("h2", {}, t("loginWithDalan")),
      h("p", { class: "note" }, t("loginWithDalanNote")),
      list);

    function switchRow(id: string, label: string, checked: boolean, change: (value: boolean) => Promise<void>): HTMLElement {
      const box = h("input", { id, type: "checkbox", checked });
      box.addEventListener("change", () => {
        box.disabled = true;
        change(box.checked).catch(failure => {
          box.checked = !box.checked;
          if (failure !== kept) failed(failure);
        }).finally(() => { box.disabled = false; });
      });
      return h("label", { class: "check", for: id }, box, h("span", {}, label));
    }

    function site(entry: Site): HTMLElement {
      const secret = secrets.get(entry.name);
      const newSecret = h("button", { type: "button", class: "small", onclick: async () => {
        if (!confirm(t("newSecretConfirm").replace("{name}", entry.name))) return;
        try {
          const made = await api.newLoginSecret(entry.name);
          secrets.set(entry.name, made.secret ?? "");
          draw();
          toast(t("secretMade"));
        } catch (failure) {
          failed(failure);
        }
      } }, t("newSecret"));
      return h("div", { class: "login-site" },
        h("strong", { dir: "ltr" }, entry.name),
        switchRow(`oidc-${entry.id}`, t("loginOidcSwitch"), on.has(entry.name), async value => {
          if (value) {
            const made = await api.turnOnLogin(entry.name);
            on.add(entry.name);
            if (made.secret) secrets.set(entry.name, made.secret);
            toast(t(made.secret ? "loginOnCopySecret" : "loginOn"));
          } else {
            if (!confirm(t("loginOffConfirm").replace("{name}", entry.name))) throw kept;
            await api.turnOffLogin(entry.name);
            on.delete(entry.name);
            secrets.delete(entry.name);
            toast(t("loginOff"));
          }
          draw();
        }),
        ...(on.has(entry.name) ? [
          h("dl", { class: "facts" },
            h("dt", {}, t("clientId")), h("dd", { dir: "ltr" }, entry.name),
            h("dt", {}, t("discovery")), h("dd", { dir: "ltr" }, discoveryUrl(siteUrl))),
          ...(secret ? [h("p", { class: "note" }, t("secretOnce")), codeBlock(secret)] : []),
          h("div", { class: "row" }, newSecret),
        ] : []),
        switchRow(`proxy-${entry.id}`, t("proxyLoginSwitch"), loginSwitches(entry.login_mode).dalan, async value => {
          const saved = await api.setLoginMode(entry.id, modeFor("dalan", value));
          entry.login = saved.login;
          entry.login_mode = saved.login_mode;
          toast(t(value ? "proxyLoginOn" : "proxyLoginOff"));
          draw();
        }),
        h("p", { class: "note" }, t("proxyLoginNote")),
        // CLI-139: only the owner, with a passkey (SITE-29); it and the Dalan login turn each other off.
        switchRow(`passkey-${entry.id}`, t("passkeySwitch"), loginSwitches(entry.login_mode).passkey, async value => {
          const saved = await api.setLoginMode(entry.id, modeFor("passkey", value));
          entry.login = saved.login;
          entry.login_mode = saved.login_mode;
          toast(t(value ? "passkeyOn" : "passkeyOff"));
          draw();
        }),
        h("p", { class: "note" }, t("passkeyNote")),
        ...(loginSwitches(entry.login_mode).passkey ? [codeBlock(passkeyCommands(entry.name))] : []));
    }

    function draw(): void {
      list.replaceChildren(...mine.sites.map(site));
    }

    draw();
    return { element, draw };
  }

  /** A command: monospace, dark in both themes, with Copy (docs/UI.md). */
  function codeBlock(code: string): HTMLElement {
    return h("div", { class: "code" },
      h("pre", { dir: "ltr" }, h("code", {}, code)),
      h("button", {
        type: "button", class: "copy", onclick: async () => {
          await navigator.clipboard.writeText(code);
          toast(t("copied"));
        },
      }, t("copy")));
  }
}
