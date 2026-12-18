// CLI-190: inside the Login with Dalan card of an app's page (CLI-97), for its owner only: the client's rules as radio cards
// (AUTH-57 account requirements, AUTH-58 authentication for this login, the code age and the phone switch), a live summary
// and preview, how to connect (the endpoints) and the security notes. A choice this server cannot do (AUTH-67) is marked with
// its reason and never saved; the server refuses it too. The logic is in `oauthPolicy.ts`.
import { api, type LoginClient } from "./api.ts";
import { h } from "./dom.ts";
import { field } from "./field.ts";
import type { TextKey } from "./i18n.ts";
import {
  accountOf, accountPolicies, accountTexts, changed, maxAgeSeconds, methodOf, methodPolicies, methodProblem, methodTexts,
  minutesOf, previewClaims, previewData, previewSteps, summaryKeys, type PolicyValues, type ServerMethods,
} from "./oauthPolicy.ts";
import { settingRow } from "./settings/row.ts";
import { toast } from "./toast.ts";

export interface RulesContext {
  t: (key: TextKey) => string;
  /** Numbers in the page's digits. */
  n: (value: number) => string;
  site: string;
  /** Dalan's issuer (`site_url` of the public settings). */
  issuer: string;
  client: LoginClient;
  server: ServerMethods;
  /** The server's proof age in seconds (`Identity:OAuthFreshProofSeconds`). */
  freshSeconds: number;
  failed: (failure: unknown) => void;
}

/** The saved rules of a client as the form's values. */
export function valuesOf(client: LoginClient): PolicyValues {
  return {
    account: accountOf(client.account_policy),
    method: methodOf(client.method_policy),
    maxAge: client.max_auth_age ?? null,
    phone: client.phone_allowed ?? false,
  };
}

/** A radio card with its name and one plain line; a choice this server cannot do is off, with the reason under it. */
export function choiceCard(group: string, value: string, chosen: boolean, name: string, note: string, problem: string | null, pick: () => void): HTMLElement {
  const id = `${group}-${value.toLowerCase()}`;
  const radio = h("input", { id, type: "radio", name: group, value, checked: chosen, disabled: problem !== null && !chosen });
  radio.addEventListener("change", pick);
  return h("label", { class: ["radio-card", "choice", ...(chosen ? ["chosen"] : []), ...(problem ? ["off"] : [])].join(" "), for: id },
    radio,
    h("span", { class: "text" },
      h("span", { class: "name" }, name),
      h("span", { class: "note" }, note),
      ...(problem ? [h("span", { class: "reason" }, problem)] : [])));
}

/** CLI-190: the rules, the live summary and preview, and Save (primary only while something changed, CLI-77). */
export function loginRules(context: RulesContext, saved: (client: LoginClient) => void): HTMLElement {
  const { t, n } = context;
  let stored = valuesOf(context.client);
  const now: PolicyValues = { ...stored };
  const minutes = (seconds: number | null) => n(minutesOf(seconds ?? context.freshSeconds));
  const fill = (key: TextKey, value: PolicyValues) => t(key).replace("{minutes}", minutes(value.maxAge));

  const accounts = h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("accountReqTitle") });
  const methods = h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("authReqTitle") });
  const ageId = `max-age-${context.site}`;
  const age = h("input", {
    id: ageId, type: "text", inputmode: "numeric", dir: "ltr", autocomplete: "off",
    value: stored.maxAge === null ? "" : String(minutesOf(stored.maxAge)), "aria-describedby": `${ageId}-note`,
  });
  const ageNote = h("p", { class: "note", id: `${ageId}-note` });
  const ageError = h("p", { class: "error", role: "alert", hidden: true }, t("maxAgeBad"));
  const phoneId = `phone-allowed-${context.site}`;
  const phone = h("input", { id: phoneId, type: "checkbox", checked: stored.phone });
  const summary = h("p", { class: "policy-summary", role: "status", "aria-live": "polite" });
  const preview = h("dl", { class: "facts policy-preview" });
  const saveButton = h("button", { type: "submit" }, t("saveRules"));
  const warning = h("p", { class: "error", role: "alert", hidden: true }, t("savedRuleUnavailable"));

  function drawChoices(): void {
    accounts.replaceChildren(...accountPolicies.map(policy => {
      const [name, note] = accountTexts[policy];
      return choiceCard(`account-${context.site}`, policy, now.account === policy, t(name), t(note), null, () => {
        now.account = policy;
        update();
      });
    }));
    methods.replaceChildren(...methodPolicies.map(policy => {
      const [name, note] = methodTexts[policy];
      const problem = methodProblem(policy, context.server);
      return choiceCard(`method-${context.site}`, policy, now.method === policy, t(name), t(note), problem ? t(problem) : null, () => {
        now.method = policy;
        update();
      });
    }));
  }

  function update(): void {
    const seconds = maxAgeSeconds(age.value);
    ageError.hidden = seconds !== undefined;
    age.setAttribute("aria-invalid", String(seconds === undefined));
    if (seconds !== undefined) now.maxAge = seconds;
    now.phone = phone.checked;
    ageNote.textContent = t("maxAgeNote").replace("{minutes}", n(minutesOf(context.freshSeconds)));
    // The cards stay (so the keyboard keeps its place in the group); only the chosen look follows the radios.
    for (const card of [...accounts.children, ...methods.children])
      card.classList.toggle("chosen", card.querySelector("input")?.checked === true);
    const [who, how] = summaryKeys(now);
    summary.replaceChildren(h("strong", {}, t("rulesSummary")), " ", `${t(who)}: ${fill(how, now)}`);
    preview.replaceChildren(
      h("dt", {}, t("previewWho")), h("dd", {}, t(who)),
      h("dt", {}, t("previewSteps")), h("dd", {}, h("ul", { class: "rule-list" }, ...previewSteps(now).map(step => h("li", {}, t(step))))),
      h("dt", {}, t("previewClaims")), h("dd", {}, h("ul", { class: "claim-list", dir: "ltr" },
        ...previewClaims(now, context.issuer).map(claim => h("li", {}, h("code", {}, claim))))),
      h("dt", {}, t("previewData")), h("dd", {}, h("ul", { class: "rule-list" }, ...previewData(now).map(item => h("li", {}, t(item))))));
    warning.hidden = methodProblem(stored.method, context.server) === null;
    saveButton.classList.toggle("primary", seconds !== undefined && changed(stored, now));
  }

  async function save(): Promise<void> {
    const seconds = maxAgeSeconds(age.value);
    if (seconds === undefined) {
      age.focus();
      toast(t("maxAgeBad"), "error");
      return;
    }
    const problem = methodProblem(now.method, context.server);
    if (problem) {
      toast(t(problem), "error");
      return;
    }
    saveButton.disabled = true;
    try {
      let client = context.client;
      if (now.account !== stored.account) client = await api.setAccountPolicy(context.site, now.account);
      if (now.method !== stored.method || now.maxAge !== stored.maxAge) client = await api.setMethodPolicy(context.site, now.method, now.maxAge);
      if (now.phone !== stored.phone) client = await api.setPhoneAllowed(context.site, now.phone);
      context.client = client;
      stored = valuesOf(client);
      Object.assign(now, stored);
      saved(client);
      toast(t("rulesSaved"));
    } catch (failure) {
      context.failed(failure);
    } finally {
      saveButton.disabled = false;
      drawChoices();
      update();
    }
  }

  age.addEventListener("input", update);
  phone.addEventListener("change", update);
  drawChoices();
  update();
  return h("form", { class: "oauth-rules", onsubmit: (event: Event) => { event.preventDefault(); void save(); } },
    h("h3", {}, t("oauthRulesTitle")),
    h("p", { class: "note" }, t("oauthRulesNote")),
    warning,
    h("div", { class: "rows" },
      settingRow(t("accountReqTitle"), t("accountReqHelp"), accounts),
      settingRow(t("authReqTitle"), t("authReqHelp"), methods, field(ageId, t("maxAgeLabel"), age), ageNote, ageError),
      settingRow(t("phoneAllowedLabel"), t("phoneAllowedNote"),
        h("label", { class: "check", for: phoneId }, phone, h("span", {}, t("phoneAllowedLabel"))))),
    summary,
    h("h3", {}, t("previewTitle")),
    preview,
    h("div", { class: "row" }, saveButton));
}

/** CLI-190: how to connect: every endpoint of this server, and the one short line of how. */
export function connectBlock(t: (key: TextKey) => string, issuer: string): HTMLElement {
  const base = issuer.replace(/\/+$/, "");
  const rows: [TextKey, string][] = [
    ["endpointAuthorize", `${base}/oauth/authorize`], ["endpointToken", `${base}/oauth/token`],
    ["endpointUserinfo", `${base}/oauth/userinfo`], ["endpointJwks", `${base}/oauth/jwks`],
    ["endpointRevoke", `${base}/oauth/revoke`], ["endpointLogout", `${base}/oauth/logout`],
  ];
  return h("div", { class: "oauth-connect" },
    h("h3", {}, t("connectTitle")),
    h("p", { class: "note" }, t("connectNote")),
    h("dl", { class: "facts" }, ...rows.flatMap(([name, url]) => [h("dt", {}, t(name)), h("dd", { dir: "ltr" }, url)])));
}
