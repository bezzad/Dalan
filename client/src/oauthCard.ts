// CLI-190: inside the Login with Dalan card of an app's page (CLI-97), for its owner only: the client's rules as radio cards
// (AUTH-57 account requirements, AUTH-58 authentication for this login, the code age and the phone switch), a live summary
// and preview, how to connect (the endpoints) and the security notes. A choice this server cannot do (AUTH-67) is marked with
// its reason and never saved; the server refuses it too. The logic is in `oauthPolicy.ts`.
import { api, type LoginClient } from "./api.ts";
import { linkButton, smallButton } from "./buttons.ts";
import { h } from "./dom.ts";
import { readyView } from "./flow.ts";
import { field } from "./field.ts";
import type { TextKey } from "./i18n.ts";
import {
  accountOf, accountPolicies, accountTexts, algOf, changed, emailRecommendation, forPreview, idTokenAlgs, idTokenAlgTexts, maxAgeSeconds, methodOf,
  methodPolicies, methodProblem, methodTexts, minutesOf, policyClaimSample, previewClaims, previewData, previewSteps, summaryKeys,
  type PolicyValues,
  type ServerMethods,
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
  scopes: string[];
  /** The server's proof age in seconds (`Identity:OAuthFreshProofSeconds`). */
  freshSeconds: number;
  failed: (failure: unknown) => void;
}

/** The saved rules of a client as the form's values. */
export function valuesOf(client: LoginClient): PolicyValues | null {
  const account = accountOf(client.account_policy);
  const method = methodOf(client.method_policy);
  const alg = algOf(client.id_token_alg);
  if (!account || !method || !alg) return null;
  return {
    account, method,
    maxAge: client.max_auth_age ?? null,
    phone: client.phone_allowed ?? false,
    alg,
  };
}

/**
 * A radio card with its name and one plain line; a choice this server cannot do is off, with the reason under it. CLI-193:
 * `code` is the exact value the app sees (for example `VERIFIED_EMAIL`), shown after the name.
 */
export function choiceCard(group: string, value: string, chosen: boolean, name: string, note: string, problem: string | null, pick: () => void,
  code?: string): HTMLElement {
  const id = `${group}-${value.toLowerCase()}`;
  const radio = h("input", { id, type: "radio", name: group, value, checked: chosen, disabled: problem !== null });
  radio.addEventListener("change", () => {
    for (const card of radio.closest(".radio-cards")?.children ?? [])
      card.classList.toggle("chosen", card.querySelector("input")?.checked === true);
    pick();
  });
  return h("label", { class: ["radio-card", "choice", ...(chosen ? ["chosen"] : []), ...(problem ? ["off"] : [])].join(" "), for: id },
    radio,
    h("span", { class: "text" },
      h("span", { class: "name" }, name, ...(code ? [" — ", h("code", { dir: "ltr" }, code)] : [])),
      h("span", { class: "note" }, note),
      ...(problem ? [h("span", { class: "reason" }, problem)] : [])));
}

/** CLI-190: the rules, the live summary and preview, and Save (primary only while something changed, CLI-77). */
export function loginRules(context: RulesContext, saved?: (client: LoginClient) => void): {
  element: HTMLElement;
  setScopes?: (scopes: string[]) => void;
} {
  const { t, n } = context;
  let scopes = context.scopes;
  const initial = valuesOf(context.client);
  if (!initial) return { element: h("p", { class: "error", role: "alert" }, t("unknownRule")) };
  let stored: PolicyValues = initial;
  const now: PolicyValues = { ...stored };
  const inSeconds = stored.maxAge !== null && stored.maxAge % 60 !== 0;
  const duration = (seconds: number) => seconds % 60 === 0
    ? t("proofMinutes").replace("{n}", n(minutesOf(seconds))) : t("proofSeconds").replace("{n}", n(seconds));

  const accounts = h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("accountReqTitle") });
  const methods = h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("authReqTitle") });
  const algs = h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("idTokenAlgTitle") });
  const ageId = `max-age-${context.site}`;
  const age = h("input", {
    id: ageId, type: "text", inputmode: "numeric", dir: "ltr", autocomplete: "off",
    value: stored.maxAge === null ? "" : String(inSeconds ? stored.maxAge : minutesOf(stored.maxAge)),
    "aria-describedby": `${ageId}-note ${ageId}-error`,
  });
  const ageNote = h("p", { class: "note", id: `${ageId}-note` }, t("maxAgeNote").replace("{age}", duration(context.freshSeconds)));
  const ageError = h("p", { class: "error", role: "alert", id: `${ageId}-error`, hidden: true }, t("maxAgeBad"));
  const phoneId = `phone-allowed-${context.site}`;
  const phone = h("input", { id: phoneId, type: "checkbox", checked: stored.phone });
  const summary = h("p", { class: "policy-summary", role: "status", "aria-live": "polite" });
  // CLI-193: with the email scope, "Verified email" is recommended; its button picks it (Save stays the owner's step).
  const recommend = h("div", { class: "waiting recommend", role: "note" });
  const previewTitle = h("h3", {}, t("previewTitle"));
  const preview = h("dl", { class: "facts policy-preview" });
  const saveButton = h("button", { type: "submit" }, t("saveRules"));
  const warning = h("p", { class: "error", role: "alert", hidden: true }, t("savedRuleUnavailable"));

  function drawChoices(): void {
    accounts.replaceChildren(...accountPolicies.map(policy => {
      const [name, note] = accountTexts[policy];
      return choiceCard(`account-${context.site}`, policy, now.account === policy, t(name), t(note), null, () => {
        now.account = policy;
        update();
      }, policy);
    }));
    methods.replaceChildren(...methodPolicies.map(policy => {
      const [name, note] = methodTexts[policy];
      const problem = methodProblem(policy, context.server);
      return choiceCard(`method-${context.site}`, policy, now.method === policy, t(name), t(note), problem ? t(problem) : null, () => {
        now.method = policy;
        update();
      });
    }));
    // AUTH-73, CLI-193: how the ID token is signed; RS256 works with every library.
    algs.replaceChildren(...idTokenAlgs.map(alg => {
      const [name, note] = idTokenAlgTexts[alg];
      return choiceCard(`alg-${context.site}`, alg, now.alg === alg, t(name), t(note), null, () => {
        now.alg = alg;
        update();
      });
    }));
  }

  function update(): void {
    const seconds = maxAgeSeconds(age.value, inSeconds);
    ageError.hidden = seconds !== undefined;
    age.setAttribute("aria-invalid", String(seconds === undefined));
    if (seconds !== undefined) now.maxAge = seconds;
    now.phone = phone.checked;
    const effective = forPreview(now, context.server);
    const problem = methodProblem(now.method, context.server);
    const [who, how] = summaryKeys(effective);
    const rule = t(how).replace("{age}", duration(now.maxAge ?? context.freshSeconds));
    summary.replaceChildren(h("strong", {}, t("rulesSummary")), " ",
      seconds === undefined ? t("maxAgeBad") : problem ? t(problem) : `${t(who)}. ${rule}`);
    const better = emailRecommendation(now.account, scopes);
    recommend.hidden = better === null;
    recommend.replaceChildren(...(better === null ? [] : [readyView([t("recommendEmail")], smallButton(t(better === "VERIFIED_EMAIL_AND_PHONE" ? "recommendBothButton" : "recommendEmailButton"), () => {
      now.account = better;
      drawChoices();
      update();
    }))]));
    previewTitle.hidden = preview.hidden = problem !== null;
    preview.replaceChildren(
      h("dt", {}, t("previewWho")), h("dd", {}, t(who)),
      h("dt", {}, t("previewSteps")), h("dd", {}, h("ul", { class: "rule-list" }, ...previewSteps(effective).map(step => h("li", {}, t(step))))),
      h("dt", {}, t("previewScopes")), h("dd", { class: "oauth-scopes", dir: "ltr" },
        scopes.filter(scope => scope !== "phone" || now.phone).join(" ")),
      h("dt", {}, t("previewClaims")), h("dd", {}, h("ul", { class: "claim-list", dir: "ltr" },
        ...previewClaims(now, context.issuer, scopes).map(claim => h("li", {}, h("code", {}, claim))))),
      h("dt", {}, t("previewData")), h("dd", {}, h("ul", { class: "rule-list" }, ...previewData(now, scopes).map(item => h("li", {}, t(item))))),
      h("dt", {}, t("previewPolicySample")), h("dd", {}, h("pre", { class: "code", dir: "ltr" }, policyClaimSample(now, context.issuer))));
    warning.hidden = methodProblem(stored.method, context.server) === null;
    saveButton.classList.toggle("primary", seconds !== undefined && !problem && changed(stored, now));
  }

  async function save(): Promise<void> {
    if (saveButton.disabled) return;
    const seconds = maxAgeSeconds(age.value, inSeconds);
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
    if (!changed(stored, now)) return;
    saveButton.disabled = true;
    controls.inert = true;
    try {
      const client = await api.setLoginRules(context.site, now);
      const values = valuesOf(client);
      if (!values) {
        toast(t("unknownRule"), "error");
        return;
      }
      stored = values;
      saved?.(client);
      toast(t("rulesSaved"));
    } catch (failure) {
      context.failed(failure);
    } finally {
      saveButton.disabled = false;
      controls.inert = false;
      update();
    }
  }

  age.addEventListener("input", update);
  phone.addEventListener("change", update);
  drawChoices();
  update();
  const controls = h("div", { class: "rows" },
    settingRow(t("accountReqTitle"), t("accountReqHelp"), accounts, recommend, h("p", { class: "note" }, t("dalanAccountNote"))),
    settingRow(t("authReqTitle"), t("authReqHelp"), methods, field(ageId, t(inSeconds ? "maxAgeSecondsLabel" : "maxAgeLabel"), age), ageNote, ageError),
    settingRow(t("phoneAllowedLabel"), t("phoneAllowedNote"),
      h("label", { class: "check", for: phoneId }, phone, h("span", {}, t("phoneAllowedLabel")))),
    settingRow(t("idTokenAlgTitle"), t("idTokenAlgHelp"), algs));
  const element = h("form", { class: "oauth-rules", onsubmit: (event: Event) => { event.preventDefault(); void save(); } },
    h("h3", {}, t("oauthRulesTitle")),
    h("p", { class: "note" }, t("oauthRulesNote")),
    warning,
    controls,
    summary,
    previewTitle,
    preview,
    h("div", { class: "row" }, saveButton));
  // An app can edit allowed scopes independently. Preserve the draft rules and focused control.
  return { element, setScopes(next: string[]) { scopes = next; update(); } };
}

/**
 * CLI-190: how to connect: every endpoint of this server, and the one short line of how. AUTH-74: the issuer as discovery
 * gives it, and the callback URLs Dalan really takes, with the rule they follow.
 */
export function connectBlock(t: (key: TextKey) => string, issuer: string, callbacks: string[], callbackNote: TextKey,
  note: TextKey = "connectNote"): HTMLElement {
  const base = issuer.replace(/\/+$/, "");
  const rows: [TextKey, string][] = [
    ["endpointAuthorize", `${base}/oauth/authorize`], ["endpointToken", `${base}/oauth/token`],
    ["endpointUserinfo", `${base}/oauth/userinfo`], ["endpointJwks", `${base}/oauth/jwks`],
    ["endpointRevoke", `${base}/oauth/revoke`], ["endpointLogout", `${base}/oauth/logout`],
  ];
  return h("div", { class: "oauth-connect" },
    h("h3", {}, t("connectTitle")),
    h("p", { class: "note" }, t(note)),
    h("div", { class: "row" }, linkButton("/guide/login#quick-start", t("loginQuickStart"), { small: true })),
    h("dl", { class: "facts" },
      h("dt", {}, t("issuerLabel")), h("dd", { dir: "ltr" }, base),
      h("dt", {}, t("callbackUrls")), h("dd", {},
        ...callbacks.map(url => h("div", { dir: "ltr" }, h("code", {}, url))),
        h("p", { class: "note" }, t(callbackNote))),
      ...rows.flatMap(([name, url]) => [h("dt", {}, t(name)), h("dd", { dir: "ltr" }, url)])));
}
