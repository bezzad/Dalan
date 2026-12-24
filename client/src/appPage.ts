// CLI-140: one app's own page (`/dashboard/apps/<name>`): the app with its start command, Login with Dalan for this app
// only (CLI-97, CLI-139), "My domain" (CLI-157), and Delete; "Run it" opens the site guide (CLI-150). My apps (CLI-39) is only the list of headers; a row opens this page.
import { backButton, linkButton, smallButton } from "./buttons.ts";
import { api, type LoginClient, type LoginClients, type Site } from "./api.ts";
import { errorText, type App, type Screen } from "./app.ts";
import { httpCommand } from "./appGuide.ts";
import { builderStep } from "./builder.ts";
import { ask } from "./ask.ts";
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";
import type { TextKey } from "./i18n.ts";
import { domainCard } from "./domains.ts";
import { trafficTable } from "./flow.ts";
import { docsMenu, runItCard } from "./listPage.ts";
import { discoveryUrl, loginSwitches, modeFor, passkeyCommands } from "./loginGuide.ts";
import { devicePageUrl, siteOpenUrl } from "./siteLanguage.ts";
import { builderView } from "./panels.ts";
import { guidePath } from "./setupFlow.ts";
import { connectBlock, loginRules } from "./oauthCard.ts";
import { loginDebug } from "./oauthDebug.ts";
import { siteCallbacks } from "./oauthPolicy.ts";
import { toast } from "./toast.ts";

/** CLI-39: My apps. */
export const appsPath = "/dashboard/apps";

/** CLI-140: the address of an app's page. */
export function appPath(name: string): string {
  return `${appsPath}/${name}`;
}

/** CLI-140: how often the page asks again, so "online" follows the agent (the same as the list, CLI-39). */
const refreshMs = 10_000;

/** CLI-156: the rows of one page of the requests card; the server gives no more than `Sites:TrafficPageSize` (SITE-45). */
const requestsPage = 20;

/** A command: monospace, dark in both themes, with Copy (docs/UI.md). */
export function codeBlock(code: string, t: (key: TextKey) => string): HTMLElement {
  return h("div", { class: "code" },
    h("pre", { dir: "ltr" }, h("code", {}, code)),
    h("button", {
      type: "button", class: "copy", onclick: async () => {
        await navigator.clipboard.writeText(code);
        toast(t("copied"));
      },
    }, t("copy")));
}

export function appPageScreen(app: App, name: string): Screen {
  const t = app.language.t.bind(app.language);
  const failed = (failure: unknown) => toast(t(errorText(failure)), "error");
  const body = h("div", { class: "scroller" });
  const title = h("h1", { dir: "ltr" }, name);
  const element = h("main", { class: "wide" },
    h("header", {}, backButton(t("back"), () => app.go(appsPath)), title,
      docsMenu("apps", t, path => app.go(path))), body);

  if (builderView(app.user) !== "bots") {
    body.append(builderStep(app));
    return { element };
  }

  Promise.all([api.mySites(), api.publicSettings(), api.loginClients().catch(() => null)])
    .then(([mine, settings, clients]) => {
      const site = mine.sites.find(entry => entry.name === name);
      if (!site) {
        body.replaceChildren(h("section", { class: "card" }, h("p", {}, t("appMissing")),
          h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: () => app.go(appsPath) }, t("backToApps")))));
        return;
      }
      // CLI-150: "Run it" opens the site guide with this app chosen.
      body.replaceChildren(headCard(site), requestsCard(site), runItCard(t, mode => app.go(guidePath("site", { name: site.name, mode }))),
        // CLI-157: the app on the builder's own domain.
        domainCard(t, site, app.go), clients?.methods && Array.isArray(clients.scopes) ? loginCard(site, settings.site_url, clients) :
          h("section", { class: "card column" }, h("h2", {}, t("loginWithDalan")),
            h("p", { class: "error", role: "alert" }, t("rulesLoadFailed"))), deleteCard(site));
    }, failure => {
      failed(failure);
      body.replaceChildren(h("p", { class: "error" }, t(errorText(failure))));
    });
  return { element };

  /** The app: its address, online or offline (kept fresh while the page is open), and the command that puts it online. */
  function headCard(site: Site): HTMLElement {
    const state = h("span", {});
    const show = (online: boolean) => {
      state.className = online ? "site-state on" : "site-state note";
      state.textContent = t(online ? "siteOnline" : "siteOffline");
    };
    show(site.online);
    const timer = setInterval(() => {
      if (!element.isConnected) {
        clearInterval(timer);
        return;
      }
      api.mySites().then(fresh => {
        const now = fresh.sites.find(entry => entry.id === site.id);
        if (now) show(now.online);
      }).catch(() => { /* the next round tries again */ });
    }, refreshMs);
    return h("section", { class: "card column" },
      h("div", { class: "line" },
        h("div", { class: "who" },
          h("strong", { dir: "ltr" }, site.name),
          linkButton(siteOpenUrl(site, app.language.current), site.url, { external: true, small: true })),
        state),
      h("p", { class: "note" }, t("appStartCommand")),
      codeBlock(httpCommand([{ port: 3000, name: site.name }]), t));
  }

  /** CLI-156: the app's requests, a page at a time; the newest page is live (SITE-27, SITE-45). */
  function requestsCard(site: Site): HTMLElement {
    const n = (value: number) => app.language.number(value);
    return h("section", { class: "card column", id: "requests" },
      h("h2", {}, t("trafficTitle")),
      h("p", { class: "note" }, t("trafficKeptNote")),
      trafficTable(t, date => app.language.time(date), n, query => api.siteRequests(site.id, query), requestsPage, true));
  }

  /**
   * CLI-97, CLI-139: Login with Dalan for this app: the switch (AUTH-40), the client id, New secret (shown once, with Copy),
   * the discovery address, the rules with their preview and how to connect (CLI-190), "Visitors log in with Dalan first"
   * (SITE-26) and "Only me, with my passkey" (SITE-29).
   */
  function loginCard(site: Site, siteUrl: string, clients: LoginClients): HTMLElement {
    // CLI-190: the client's rules come with it; a client just turned on has the defaults until the server answers.
    let client: LoginClient | undefined = clients.clients.find(each => each.client_id === site.name);
    let on = client !== undefined;
    let rules: HTMLElement | undefined;
    const diagnostics = h("div");
    const drawDiagnostics = () => diagnostics.replaceChildren(loginDebug(app, site.name, clients.scopes, !!client?.phone_allowed));
    const secretBox = h("div", { class: "column", hidden: true });
    function showSecret(secret?: string): void {
      secretBox.replaceChildren();
      secretBox.hidden = !secret;
      if (secret) secretBox.append(h("p", { class: "note" }, t("secretOnce")), codeBlock(secret, t),
        h("div", { class: "row" }, smallButton(t("close"), () => showSecret())));
    }
    /** The person pressed Cancel: the switch goes back, with no error. */
    const kept = new Error("kept");
    const inner = h("div", { class: "login-site" });
    const element = h("section", { class: "card column" },
      h("h2", {}, t("loginWithDalan")),
      h("p", { class: "note" }, t("loginWithDalanNote")),
      inner);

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

    function draw(): void {
      const newSecret = smallButton(t("newSecret"), async () => {
        if (!await ask(t, t("newSecretConfirm").replace("{name}", site.name), "newSecret")) return;
        newSecret.disabled = true;
        try {
          const made = await api.newLoginSecret(site.name);
          if (!on) return;
          showSecret(made.secret);
          toast(t("secretMade"));
        } catch (failure) {
          failed(failure);
        } finally {
          newSecret.disabled = false;
        }
      });
      newSecret.classList.add("rotate-secret");
      if (on) drawDiagnostics(); else diagnostics.replaceChildren();
      inner.replaceChildren(
        switchRow(`oidc-${site.id}`, t("loginOidcSwitch"), on, async value => {
          if (value) {
            const { secret, ...made } = await api.turnOnLogin(site.name);
            on = true;
            client = made;
            showSecret(secret);
            toast(t(secret ? "loginOnCopySecret" : "loginOn"));
          } else {
            if (!await ask(t, t("loginOffConfirm").replace("{name}", site.name), "goOn", true)) throw kept;
            await api.turnOffLogin(site.name);
            on = false;
            client = undefined;
            rules = undefined;
            showSecret();
            toast(t("loginOff"));
          }
          draw();
        }),
        ...(on ? [
          h("dl", { class: "facts" },
            h("dt", {}, t("clientId")), h("dd", { dir: "ltr" }, site.name),
            h("dt", {}, t("clientType")), h("dd", {}, t("confidentialSite")),
            h("dt", {}, t("discovery")), h("dd", { dir: "ltr" }, discoveryUrl(siteUrl))),
          secretBox,
          // CLI-190: security: New secret (asks first) and what it and the switch end.
          h("h3", {}, t("securityTitle")),
          h("p", { class: "note" }, t("securityNote")),
          h("div", { class: "row" }, newSecret),
          ...(client ? [rules ??= loginRules({
            t, n: value => app.language.number(value), site: site.name, issuer: siteUrl, client,
            server: clients.methods, freshSeconds: clients.fresh_proof_seconds, scopes: clients.scopes, failed,
          }, fresh => { client = fresh; drawDiagnostics(); }).element] : []),
          connectBlock(t, siteUrl, siteCallbacks(client?.return_origins ?? [site.url]), "callbackSiteNote"),
          diagnostics,
          h("div", { class: "row" }, linkButton("/guide/login", t("guide"), { go: app.go, glyph: "book" })),
        ] : []),
        switchRow(`proxy-${site.id}`, t("proxyLoginSwitch"), loginSwitches(site.login_mode).dalan, async value => {
          const saved = await api.setLoginMode(site.id, modeFor("dalan", value));
          site.login = saved.login;
          site.login_mode = saved.login_mode;
          toast(t(value ? "proxyLoginOn" : "proxyLoginOff"));
          draw();
        }),
        h("p", { class: "note" }, t("proxyLoginNote")),
        // CLI-139: only the owner, with a passkey (SITE-29); it and the Dalan login turn each other off.
        switchRow(`passkey-${site.id}`, t("passkeySwitch"), loginSwitches(site.login_mode).passkey, async value => {
          const saved = await api.setLoginMode(site.id, modeFor("passkey", value));
          site.login = saved.login;
          site.login_mode = saved.login_mode;
          toast(t(value ? "passkeyOn" : "passkeyOff"));
          draw();
        }),
        h("p", { class: "note" }, t("passkeyNote")),
        // CLI-142: a new device comes from the device page (SITE-61): a browser with the passkey shows the QR there; another logs in first.
        ...(loginSwitches(site.login_mode).passkey ? [
          h("div", { class: "row" }, h("button", {
            type: "button", class: "primary", onclick: () => window.open(devicePageUrl(site.url, app.language.current), "_blank", "noopener"),
          }, glyph("plus"), h("span", {}, t("addDevice")))),
          h("p", { class: "note" }, t("addDeviceNote")),
          codeBlock(passkeyCommands(site.name), t)] : []));
    }

    draw();
    return element;
  }

  /** Delete: the name is free again, so ask first; then My apps. */
  function deleteCard(site: Site): HTMLElement {
    const remove = async () => {
      if (!await ask(t, t("deleteSiteConfirm").replace("{name}", site.name), "delete", true)) return;
      try {
        await api.deleteSite(site.id);
        toast(t("siteDeleted"));
        app.go(appsPath);
      } catch (failure) {
        failed(failure);
      }
    };
    return h("section", { class: "card column danger" },
      h("h2", {}, t("deleteApp")),
      h("p", { class: "note" }, t("deleteAppNote")),
      h("div", { class: "row" }, h("button", { type: "button", class: "danger", onclick: () => void remove() }, t("delete"))));
  }
}
