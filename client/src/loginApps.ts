// CLI-190, AUTH-56: the owner's independent Login with Dalan apps in My apps and the page for one client.
// Site clients keep their existing page. Both pages use the same policy editor and preview.
import { backButton, linkButton, smallButton } from "./buttons.ts";
import { api, ApiError, type AppDraft, type LoginClients, type OAuthApp } from "./api.ts";
import { errorText, type App, type Screen } from "./app.ts";
import { appsPath, appPath, codeBlock } from "./appPage.ts";
import { ask } from "./ask.ts";
import { builderStep } from "./builder.ts";
import { h } from "./dom.ts";
import { field } from "./field.ts";
import { glyph } from "./icon.ts";
import type { TextKey } from "./i18n.ts";
import { docsMenu } from "./listPage.ts";
import { discoveryUrl } from "./loginGuide.ts";
import { addressLines, appScopes, asLoginClient, chosenScopes, draftChanged, scopeTexts, wrongAddress } from "./oauthApps.ts";
import { choiceCard, connectBlock, loginRules } from "./oauthCard.ts";
import { loginDebug } from "./oauthDebug.ts";
import { builderView } from "./panels.ts";
import { toast } from "./toast.ts";

type T = (key: TextKey) => string;
type Kind = OAuthApp["client_type"];

// The same public URL is cached for five minutes. Keep a replacement fresh on the detail page and back in My apps.
const logoVersions = new Map<string, number>();

/** The app's logo from Dalan itself (rule 7), or the apps glyph on a tile. */
function appLogo(app: Pick<OAuthApp, "client_id" | "logo">): HTMLElement {
  const version = logoVersions.get(app.client_id);
  return app.logo
    ? h("img", { class: "app-logo", src: version ? `${app.logo}?v=${version}` : app.logo, alt: "" })
    : h("span", { class: "app-logo" }, glyph("apps"));
}

/** The type of an app in words, as a small badge. */
function kindBadge(t: T, kind: Kind): HTMLElement {
  return h("span", { class: "badge off kind" }, t(kind === "public" ? "kindPublic" : "kindConfidential"));
}

/** The secret, once, with Copy and Close (CLI-97). */
function secretView(t: T, secret: string, closed: () => void): HTMLElement {
  return h("div", { class: "column app-secret" }, h("p", { class: "note" }, t("secretOnce")), codeBlock(secret, t),
    h("div", { class: "row" }, smallButton(t("close"), closed)));
}

/**
 * AUTH-56: the fields of an app: name, description, return and logout addresses, scopes. A wrong address is named under
 * its box and nothing is sent (CLI-190 scenario "A wrong return address").
 */
function appFields(t: T, idBase: string, app: OAuthApp | null, changed?: (scopes: boolean) => void) {
  const name = h("input", { id: `${idBase}-name`, type: "text", autocomplete: "off", value: app?.name ?? "" });
  const description = h("textarea", { id: `${idBase}-description`, rows: "2" });
  description.value = app?.description ?? "";
  const box = (id: string, values: string[]) => {
    const area = h("textarea", { id, rows: "3", dir: "ltr", autocapitalize: "none", autocomplete: "off", spellcheck: "false" });
    area.value = values.join("\n");
    return area;
  };
  const redirects = box(`${idBase}-redirects`, app?.redirect_uris ?? []);
  const logouts = box(`${idBase}-logouts`, app?.post_logout_redirect_uris ?? []);
  const chosen = new Set(app ? app.scopes : ["openid", "profile"]);
  const scopeBoxes = appScopes.map(scope => {
    const id = `${idBase}-scope-${scope}`;
    const input = h("input", { id, type: "checkbox", value: scope, checked: scope === "openid" || chosen.has(scope), disabled: scope === "openid" });
    if (changed) input.addEventListener("change", () => changed(true));
    return { input, element: h("label", { class: "check", for: id }, input, h("span", {}, t(scopeTexts[scope]))) };
  });
  function textRow(control: HTMLInputElement | HTMLTextAreaElement, label: TextKey, help: TextKey) {
    const note = h("p", { class: "note", id: `${control.id}-note` }, t(help));
    const error = h("p", { class: "error", role: "alert", id: `${control.id}-error`, hidden: true });
    control.setAttribute("aria-describedby", `${note.id} ${error.id}`);
    control.addEventListener("input", () => {
      error.hidden = true;
      error.textContent = "";
      control.removeAttribute("aria-invalid");
      changed?.(false);
    });
    return {
      element: h("div", { class: "column app-field" }, field(control.id, t(label), control), note, error),
      refuse(text: string): null {
        error.textContent = text;
        error.hidden = false;
        control.setAttribute("aria-invalid", "true");
        control.focus();
        return null;
      },
    };
  }
  const byCode = {
    invalid_name: textRow(name, "loginAppName", "appNameNote"),
    invalid_description: textRow(description, "appDescription", "appDescriptionNote"),
    invalid_redirect_uri: textRow(redirects, "returnAddresses", "returnAddressesNote"),
    invalid_post_logout_redirect_uri: textRow(logouts, "logoutAddresses", "logoutAddressesNote"),
  };
  const rows = [
    ...Object.values(byCode).map(row => row.element),
    group(t("appScopesTitle"), t("appScopesHelp"), h("div", { class: "scope-checks" }, ...scopeBoxes.map(entry => entry.element))),
  ];

  const draft = (): AppDraft => ({
    name: name.value.trim(), description: description.value.trim(),
    redirect_uris: addressLines(redirects.value), post_logout_redirect_uris: addressLines(logouts.value),
    scopes: chosenScopes(scopeBoxes.filter(entry => entry.input.checked).map(entry => entry.input.value)),
  });
  return {
    rows,
    draft,
    failed(failure: unknown): void {
      const text = t(errorText(failure));
      if (failure instanceof ApiError && Object.hasOwn(byCode, failure.code)) {
        byCode[failure.code as keyof typeof byCode].refuse(text);
      } else toast(text, "error");
    },
    /** The draft when the server would take its name and addresses; else null, the reason shown and the field focused. */
    checked(): AppDraft | null {
      const now = draft();
      if (now.name === "") return byCode.invalid_name.refuse(t("appNameBad"));
      if (now.redirect_uris.length === 0) return byCode.invalid_redirect_uri.refuse(t("returnAddressNeeded"));
      const badReturn = wrongAddress(now.redirect_uris);
      if (badReturn) return byCode.invalid_redirect_uri.refuse(t("addressBad").replace("{address}", () => `⁨${badReturn}⁩`));
      const badLogout = wrongAddress(now.post_logout_redirect_uris);
      if (badLogout) return byCode.invalid_post_logout_redirect_uri.refuse(t("addressBad").replace("{address}", () => `⁨${badLogout}⁩`));
      return now;
    },
    focus(): void { queueMicrotask(() => name.focus()); },
  };
}

/** A group of choices with its name and one grey line, as one fieldset. */
function group(title: string, help: string, choices: HTMLElement): HTMLElement {
  return h("fieldset", { class: "app-group" }, h("legend", {}, title), h("p", { class: "note" }, help), choices);
}

/** The type of a new app: two radio cards; it is fixed once the app is made. */
function kindChoice(t: T, idBase: string, picked: (kind: Kind) => void): HTMLElement {
  const cards = h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("appKindTitle") },
    choiceCard(`${idBase}-kind`, "confidential", true, t("kindConfidential"), t("kindConfidentialNote"), null, () => picked("confidential")),
    choiceCard(`${idBase}-kind`, "public", false, t("kindPublic"), t("kindPublicNote"), null, () => picked("public")));
  return group(t("appKindTitle"), t("appKindHelp"), cards);
}

/**
 * My apps: the Login with Dalan apps card (rows that open the app's page) and the "New login app" form. `apps` is the
 * owner's list; `changed` tells My apps when one is made, so it can draw again.
 */
export function loginAppsPart(app: App, apps: OAuthApp[], changed: () => void) {
  const t = app.language.t.bind(app.language);
  let open: HTMLElement | null = null;

  const row = (entry: OAuthApp) => h("li", {}, h("a", {
    class: "line",
    href: appPath(entry.client_id),
    onclick: (event: Event) => {
      event.preventDefault();
      app.go(appPath(entry.client_id));
    },
  },
  appLogo(entry),
  h("div", { class: "who" },
    h("strong", { dir: "auto" }, entry.name ?? entry.client_id),
    h("span", { class: "note", dir: "ltr" }, entry.client_id)),
  kindBadge(t, entry.client_type)));

  function form(): HTMLElement {
    let kind: Kind = "confidential";
    const fields = appFields(t, "new-login-app", null);
    const logo = h("input", { id: "new-login-app-logo", type: "file", accept: "image/png,image/jpeg,image/webp" });
    const submit = h("button", { type: "submit", class: "primary" }, t("registerApp"));
    const cancel = h("button", { type: "button", onclick: close }, t("cancel"));
    const element: HTMLFormElement = h("form", {
      class: "card column create login-app-form",
      onsubmit: async (event: Event) => {
        event.preventDefault();
        if (submit.disabled) return;
        const draft = fields.checked();
        if (!draft) return;
        submit.disabled = true;
        element.inert = true;
        try {
          const made = await api.createLoginApp(kind, draft);
          const { secret, ...saved } = made;
          // Show the one-time secret immediately, even when the separate logo request stalls.
          const image = logo.files?.[0];
          const tile = appLogo(saved);
          const logoError = h("p", { class: "error", role: "alert", hidden: true });
          apps.push(saved);
          toast(t(secret ? "loginAppMadeSecret" : "loginAppMade"));
          element.replaceChildren(
            h("div", { class: "card-head" }, tile, h("h2", { dir: "auto" }, saved.name ?? saved.client_id)),
            h("dl", { class: "facts" }, h("dt", {}, t("clientId")), h("dd", { dir: "ltr" }, saved.client_id),
              h("dt", {}, t("clientType")), h("dd", {}, t(saved.client_type === "public" ? "kindPublic" : "kindConfidential"))),
            logoError,
            ...(secret ? [h("p", { class: "note" }, t("secretOnce")), codeBlock(secret, t)] : [h("p", { class: "note" }, t("kindPublicNoSecret"))]),
            h("div", { class: "row" },
              linkButton(appPath(saved.client_id), t("openLoginApp"), { variant: "primary", go: path => app.go(path) }),
              h("button", { type: "button", onclick: close }, t("close"))));
          changed();
          element.inert = false;
          element.querySelector<HTMLElement>("button.copy, a.primary")?.focus({ preventScroll: true });
          element.scrollIntoView({ block: "start" });
          if (image) {
            try {
              saved.logo = (await api.setLoginAppLogo(saved.client_id, image)).logo;
              tile.replaceWith(appLogo(saved));
              changed();
            } catch (failure) {
              const message = t("logoRetry") + " " + t(errorText(failure));
              if (!element.isConnected) toast(message, "error");
              else {
                logoError.textContent = message;
                logoError.hidden = false;
              }
            }
          }
        } catch (failure) {
          element.inert = false;
          submit.disabled = false;
          fields.failed(failure);
        }
      },
    },
    h("h2", {}, t("newLoginApp")),
    h("p", { class: "note" }, t("loginAppsNote")),
    h("div", { class: "column app-form" }, kindChoice(t, "new-login-app", picked => { kind = picked; }), ...fields.rows,
      field(logo.id, t("appLogo"), logo), h("p", { class: "note" }, t("appLogoNote"))),
    h("div", { class: "row" }, submit, cancel));
    fields.focus();
    return element;
  }

  function close(): void {
    open = null;
    changed();
  }

  return {
    get form() { return open; },
    button: () => h("button", {
      type: "button", class: "login-app-new", onclick: () => {
        open ??= form();
        changed();
      },
    },
      glyph("key"), h("span", {}, t("newLoginApp"))),
    get busy() { return open !== null || apps.length > 0; },
    parts(): HTMLElement[] {
      if (!apps.length) return [];
      const sorted = [...apps].sort((a, b) => (a.name ?? "").localeCompare(b.name ?? ""));
      return [h("section", { class: "card column login-apps" },
        h("h2", {}, t("loginAppsTitle")),
        h("p", { class: "note" }, t("loginAppsNote")),
        h("ul", { class: "rows app-list login-app-list" }, ...sorted.map(row)))];
    },
  };
}

/** CLI-190 part 2: one Login with Dalan app's own page (`/dashboard/apps/<client id>`). */
export function loginAppScreen(app: App, clientId: string): Screen {
  const t = app.language.t.bind(app.language);
  const failed = (failure: unknown) => toast(t(errorText(failure)), "error");
  const body = h("div", { class: "scroller" });
  const title = h("h1", { dir: "auto" }, clientId);
  const element = h("main", { class: "wide" },
    h("header", {}, backButton(t("back"), () => app.go(appsPath)), title, docsMenu("apps", t, path => app.go(path))), body);

  if (builderView(app.user) !== "bots") {
    body.append(builderStep(app));
    return { element };
  }

  Promise.all([api.loginApp(clientId), api.publicSettings(), api.loginClients().catch(() => null)])
    .then(([mine, settings, clients]) => draw(mine, settings.site_url, clients), failure => {
      if (failure instanceof ApiError && failure.code === "app_not_found") {
        body.replaceChildren(h("section", { class: "card" }, h("p", {}, t("appMissing")),
          h("div", { class: "row" }, linkButton(appsPath, t("backToApps"), { variant: "primary", go: path => app.go(path) }))));
        return;
      }
      failed(failure);
      body.replaceChildren(h("p", { class: "error" }, t(errorText(failure))));
    });
  return { element };

  function draw(mine: OAuthApp, issuer: string, clients: LoginClients | null): void {
    let current = mine;
    title.textContent = current.name ?? current.client_id;
    const head = h("section", { class: "card column app-head" });
    const connect = h("div", {});
    const diagnostics = h("div");
    const drawDiagnostics = () => diagnostics.replaceChildren(loginDebug(app, current.client_id, current.scopes, current.phone_allowed));
    const drawConnect = () => connect.replaceChildren(connectBlock(t, issuer, current.redirect_uris, "callbackAppNote",
      current.client_type === "public" ? "connectPublic" : "connectConfidential"));
    let setScopes: ((scopes: string[]) => void) | undefined;

    function drawHead(): void {
      const file = h("input", { type: "file", accept: "image/png,image/jpeg,image/webp", hidden: true, "aria-label": t("uploadLogo") });
      const upload = smallButton(t("uploadLogo"), () => file.click());
      file.addEventListener("change", async () => {
        const picked = file.files?.[0];
        if (!picked) return;
        head.inert = true;
        try {
          current.logo = (await api.setLoginAppLogo(current.client_id, picked)).logo;
          toast(t("logoSaved"));
          logoVersions.set(current.client_id, Date.now());
          drawHead();
        } catch (failure) {
          failed(failure);
        } finally {
          file.value = "";
          head.inert = false;
        }
      });
      const remove = smallButton(t("removeLogo"), async () => {
        if (!await ask(t, t("removeLogoConfirm").replace("{name}", () => `⁨${current.name ?? current.client_id}⁩`), "delete", true)) return;
        try {
          head.inert = true;
          current.logo = (await api.removeLoginAppLogo(current.client_id)).logo;
          logoVersions.delete(current.client_id);
          toast(t("logoRemoved"));
          drawHead();
        } catch (failure) {
          failed(failure);
        } finally {
          head.inert = false;
        }
      }, "danger");
      head.replaceChildren(
        h("div", { class: "app-identity" },
          appLogo(current),
          h("div", { class: "who" },
            h("strong", { dir: "auto" }, current.name ?? current.client_id),
            ...(current.description ? [h("span", { class: "note", dir: "auto" }, current.description)] : []))),
        h("dl", { class: "facts" },
          h("dt", {}, t("clientId")), h("dd", { dir: "ltr" }, current.client_id),
          h("dt", {}, t("clientType")), h("dd", {}, t(current.client_type === "public" ? "kindPublic" : "kindConfidential")),
          h("dt", {}, t("discovery")), h("dd", { dir: "ltr" }, discoveryUrl(issuer))),
        h("p", { class: "note" }, t("appLogoNote")),
        h("div", { class: "row" }, upload, ...(current.logo ? [remove] : []), file));
    }

    /** The details: name, description, addresses and scopes; Save is primary only while something changed (CLI-77). */
    function detailsCard(): HTMLElement {
      const save = h("button", { type: "submit" }, t("save"));
      const fields = appFields(t, `app-${current.client_id}`, current, scopesChanged => {
        const draft = fields.draft();
        save.classList.toggle("primary", draftChanged(current, draft));
        if (scopesChanged) setScopes?.(draft.scopes);
      });
      const form: HTMLFormElement = h("form", {
        class: "card column app-details",
        onsubmit: async (event: Event) => {
          event.preventDefault();
          const draft = fields.checked();
          if (!draft || save.disabled) return;
          if (!draftChanged(current, draft)) return;
          save.disabled = true;
          form.inert = true;
          try {
            const fresh = await api.editLoginApp(current.client_id, draft);
            current = { ...fresh, logo: current.logo };
            setScopes?.(chosenScopes(fresh.scopes));
            drawDiagnostics();
            title.textContent = current.name ?? current.client_id;
            save.classList.remove("primary");
            toast(t("loginAppSaved"));
            drawHead();
            drawConnect();
          } catch (failure) {
            form.inert = false;
            fields.failed(failure);
          } finally {
            save.disabled = false;
            form.inert = false;
          }
        },
      },
      h("h2", {}, t("appDetailsTitle")),
      h("div", { class: "column app-form" }, ...fields.rows),
      h("div", { class: "row" }, save));
      return form;
    }

    /** The secret: New secret asks first and shows it once; a public app has none (PKCE only). */
    function secretCard(): HTMLElement {
      const card = h("section", { class: "card column app-security" }, h("h2", {}, t("securityTitle")));
      if (current.client_type === "public") {
        card.append(h("p", { class: "note" }, t("kindPublicNoSecret")));
        return card;
      }
      const shown = h("div", { class: "column", hidden: true });
      const rotate = smallButton(t("newSecret"), async () => {
        if (!await ask(t, t("newSecretConfirm").replace("{name}", () => `⁨${current.name ?? current.client_id}⁩`), "newSecret")) return;
        rotate.disabled = true;
        try {
          const { secret } = await api.newLoginAppSecret(current.client_id);
          if (secret) {
            shown.hidden = false;
            shown.replaceChildren(secretView(t, secret, () => {
              shown.hidden = true;
              shown.replaceChildren();
            }));
          }
          toast(t("secretMade"));
        } catch (failure) {
          failed(failure);
        } finally {
          rotate.disabled = false;
        }
      });
      rotate.classList.add("rotate-secret");
      card.append(h("p", { class: "note" }, t("appSecretNote")), shown, h("div", { class: "row" }, rotate));
      return card;
    }

    /** CLI-190: the rules with their preview (the same card as a site client's), then how to connect. */
    function rulesCard(): HTMLElement {
      const card = h("section", { class: "card column app-rules" }, h("h2", {}, t("loginWithDalan")));
      const content = h("div", { class: "login-site" }, connect);
      card.append(content);
      if (!clients?.methods) {
        content.prepend(h("p", { class: "error", role: "alert" }, t("rulesLoadFailed")));
        return card;
      }
      const rules = loginRules({
        t, n: value => app.language.number(value), site: current.client_id, issuer, client: asLoginClient(current),
        server: clients.methods, freshSeconds: clients.fresh_proof_seconds, scopes: chosenScopes(current.scopes), failed,
      }, fresh => {
        current.phone_allowed = !!fresh.phone_allowed;
        drawDiagnostics();
      });
      setScopes = rules.setScopes;
      content.prepend(rules.element);
      drawDiagnostics();
      content.append(diagnostics);
      return card;
    }

    /** Delete: its logins stop and its tokens end, so ask first; then My apps. */
    function deleteCard(): HTMLElement {
      const remove = async () => {
        if (!await ask(t, t("deleteLoginAppConfirm").replace("{name}", () => `⁨${current.name ?? current.client_id}⁩`), "delete", true)) return;
        try {
          await api.deleteLoginApp(current.client_id);
          logoVersions.delete(current.client_id);
          toast(t("loginAppDeleted"));
          app.go(appsPath);
        } catch (failure) {
          failed(failure);
        }
      };
      return h("section", { class: "card column danger" },
        h("h2", {}, t("deleteLoginApp")),
        h("p", { class: "note" }, t("deleteLoginAppNote")),
        h("div", { class: "row" }, h("button", { type: "button", class: "danger", onclick: () => void remove() }, t("delete"))));
    }

    drawHead();
    drawConnect();
    body.replaceChildren(head, detailsCard(), secretCard(), rulesCard(), deleteCard());
  }
}
