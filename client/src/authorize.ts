// AUTH-41, CLI-97: the consent screen of "Login with Dalan" at /oauth/authorize. The page posts the query as the site sent it;
// the server answers with the question, a missing step (AUTH-60), or the address back to the site. A visitor logs in first
// (main.ts, CLI-63).
import { ApiError, api, type AuthorizeAnswer, type AuthorizeStep, type Consent, type StepKind } from "./api.ts";
import { errorText, type App } from "./app.ts";
import { latinDigits, phoneNumber } from "./digits.ts";
import { h } from "./dom.ts";
import { field } from "./field.ts";
import { glyph } from "./icon.ts";
import type { TextKey } from "./i18n.ts";
import { authorizeQuery, consentItems, hostOf, stepParts, stepReason } from "./loginGuide.ts";
import { wayBack } from "./siteLanguage.ts";
import { solve } from "./pow.ts";
import { toast } from "./toast.ts";

/** The errors Dalan shows on its own page: nothing goes back to a site that is not sure. */
function refusal(failure: unknown): TextKey {
  if (failure instanceof ApiError && failure.code === "invalid_client") return "consentBadClient";
  if (failure instanceof ApiError && failure.code === "invalid_redirect_uri") return "consentBadReturn";
  // SITE-55, SITE-39: a passkey site of another user (a new device goes through this login).
  if (failure instanceof ApiError && failure.code === "owner_only") return "consentOwnerOnly";
  return errorText(failure);
}

/** AUTH-60: the errors of a step: a contact of another account is refused, never merged. */
function stepError(failure: unknown): TextKey {
  if (failure instanceof ApiError && failure.code === "contact_in_use") return "stepContactInUse";
  if (failure instanceof ApiError && failure.code === "wrong_code") return "stepWrongCode";
  return errorText(failure);
}

/** AUTH-77: on a refused address, show the safe values on Dalan, even for an unsigned guest. */
export function authorizationError(failure: unknown, t: (key: TextKey) => string, go: App["go"]): HTMLElement {
  const info = failure instanceof ApiError ? failure.login : undefined;
  const facts = h("dl", { class: "facts" });
  if (info?.client_id) facts.append(h("dt", {}, t("clientId")), h("dd", { dir: "ltr" }, info.client_id));
  if (info?.accepted) {
    facts.append(h("dt", {}, t("sentCallback")), h("dd", { dir: "ltr" }, info.redirect_uri || "—"),
      h("dt", {}, t("callbackUrls")), h("dd", { dir: "ltr" }, ...info.accepted.map(url => h("div", {}, url))));
  }
  return h("section", { class: "card column consent" },
    h("h1", {}, t("consentFailedTitle")),
    h("p", { role: "alert" }, t(refusal(failure))),
    ...(facts.childElementCount ? [facts] : []),
    ...(info?.accepted ? [h("p", { class: "note" }, t(info.site ? "callbackSiteNote" : "callbackAppNote")),
      h("p", { class: "note" }, t("callbackHiddenQuery"))] : []),
    h("div", { class: "row" }, h("button", { type: "button", onclick: () => go("/") }, t("home"))));
}

export function authorizeScreen(app: App): HTMLElement {
  const t = app.language.t.bind(app.language);
  const query = authorizeQuery(location.search);
  const card = h("section", { class: "card column consent" }, h("p", { class: "note" }, t("loading")));
  const element = h("main", { class: "consent-page" }, card);

  const leave = (redirect: string) => location.assign(wayBack(redirect, app.language.chosen));
  const show = (result: AuthorizeAnswer) =>
    "redirect" in result ? leave(result.redirect) : "step" in result ? step(result.step) : ask(result.consent);
  const failed = (failure: unknown) => {
    if (failure instanceof ApiError && failure.status === 401) return app.logout();
    // AUTH-59: prompt=login or max_age: the app wants a new login first.
    if (failure instanceof ApiError && failure.code === "login_again") return loginAgain();
    card.replaceWith(authorizationError(failure, t, app.go));
  };
  const again = () => api.authorize(query, null, false).then(show).catch(failed);

  /** AUTH-69: Cancel goes back to the app with access_denied and the same state; nothing is saved for it. */
  const cancelButton = () => {
    const button = h("button", { type: "button" }, t("stepCancel"));
    button.onclick = () => {
      button.disabled = true;
      api.authorize(query, "deny", false).then(show).catch(failure => {
        button.disabled = false;
        toast(t(refusal(failure)), "error");
      });
    };
    return button;
  };

  function loginAgain(): void {
    card.replaceChildren(
      h("h1", {}, t("stepLoginTitle")),
      h("p", {}, t("stepLoginNote")),
      h("div", { class: "row" },
        h("button", { type: "button", class: "primary", onclick: () => app.logout() }, t("stepLoginAgain")),
        cancelButton()));
  }

  /** AUTH-60: only the missing step, with the app's address and the reason; after it the same request goes on by itself. */
  function step(need: AuthorizeStep, chosen: StepKind | null = null): void {
    const host = "⁨" + hostOf(need.url) + "⁩";
    const kind = chosen ?? (need.choices.length === 1 ? need.choices[0]! : null);
    const head = [
      h("h1", {}, t("stepTitle").replace("{site}", host)),
      h("p", {}, t(stepReason(need.reason, need.choices)).replace("{site}", host)),
    ];
    if (kind === null) {
      // Either will do: the person picks the way.
      card.replaceChildren(...head,
        h("div", { class: "row" }, ...need.choices.map(choice => h("button", { type: "button", onclick: () => step(need, choice) },
          glyph(stepParts(choice).channel === "email" ? "mail" : "phone"), t(stepParts(choice).channel === "email" ? "email" : "phone")))),
        h("div", { class: "row" }, cancelButton()));
      return;
    }

    const { channel, adds } = stepParts(kind);
    const own = channel === "email" ? need.email : need.phone;
    const contact = h("input", channel === "email"
      ? { id: "step-contact", type: "email", dir: "ltr", autocapitalize: "none", autocomplete: "email", placeholder: "sara@example.com" }
      : { id: "step-contact", type: "tel", inputmode: "tel", dir: "ltr", autocomplete: "tel", placeholder: "09121234567" });
    contact.value = own ?? "";
    const code = h("input", { id: "step-code", type: "text", inputmode: "numeric", dir: "ltr", autocomplete: "one-time-code" });
    const codeField = field("step-code", t("code"), code);
    codeField.hidden = true;
    let sentTo: string | null = null;
    const send = h("button", { type: "button", class: "primary" }, t("sendCode"));
    const confirm = h("button", { type: "button", class: "primary", hidden: true }, t("stepVerifyGoOn"));

    send.onclick = async () => {
      send.disabled = true;
      try {
        const to = channel === "email" ? contact.value.trim() : phoneNumber(contact.value);
        const { challenge, difficulty } = await api.challenge(channel === "email" ? { email: to } : { phone: to });
        const nonce = await solve(challenge, difficulty);
        await (channel === "email" ? api.sendEmailCode(to, challenge, nonce) : api.sendCode(to, challenge, nonce));
        sentTo = to;
        contact.disabled = true;
        codeField.hidden = false;
        send.hidden = true;
        confirm.hidden = false;
        toast(t(channel === "email" ? "emailCodeSent" : "codeSent"), "ok");
        code.focus();
      } catch (failure) {
        toast(t(stepError(failure)), "error");
      } finally {
        send.disabled = false;
      }
    };
    confirm.onclick = async () => {
      if (sentTo === null) return;
      confirm.disabled = true;
      const typed = latinDigits(code.value.trim());
      try {
        if (!adds) await api.proveContact(channel, typed);
        else if (channel === "email") app.user = await api.addEmail(sentTo, typed, true);
        else app.user = await api.addPhone(sentTo, typed, true);
        toast(t("stepVerified"), "ok");
        await again();
      } catch (failure) {
        toast(t(stepError(failure)), "error");
      } finally {
        confirm.disabled = false;
      }
    };

    // A step-up proof goes only to the account's own contact: its address is shown, not asked.
    const target = adds
      ? field("step-contact", t(channel === "email" ? "email" : "phone"), contact)
      : h("p", { class: "note" }, t(channel === "email" ? "stepCodeToEmail" : "stepCodeToPhone").replace("{to}", "⁨" + (own ?? "") + "⁩"));
    card.replaceChildren(...head, target, codeField,
      h("div", { class: "row" }, send, confirm, ...(need.choices.length > 1 ? [h("button", { type: "button", onclick: () => step(need) }, t("stepOtherWay"))] : []),
        cancelButton()));
  }

  function ask(consent: Consent): void {
    const host = hostOf(consent.url);
    const email = h("input", { id: "consent-email", type: "checkbox" });
    // AUTH-61: off at first; the phone goes only when the person ticks it.
    const phone = h("input", { id: "consent-phone", type: "checkbox" });
    const askPhone = consent.ask_phone === true && !!consent.phone;
    const buttons: HTMLButtonElement[] = [];
    const answer = (value: "allow" | "deny") => {
      buttons.forEach(button => { button.disabled = true; });
      api.authorize(query, value, email.checked, askPhone && phone.checked)
        .then(show)
        .catch(failure => {
          buttons.forEach(button => { button.disabled = false; });
          toast(t(refusal(failure)), "error");
        });
    };
    buttons.push(
      h("button", { type: "button", class: "primary", onclick: () => answer("allow") }, t("consentAllow")),
      h("button", { type: "button", onclick: () => answer("deny") }, t("consentDeny")));
    const items = consentItems(consent.scopes).map(key => h("li", {}, glyph(key === "consentName" ? "profile" : key === "consentOffline" ? "lock" : "key"),
      h("span", {}, key === "consentName" ? t(key).replace("{name}", consent.name) : t(key))));
    card.replaceChildren(
      ...(consent.app_name ? [h("div", { class: "app-identity" },
        ...(consent.app_logo ? [h("img", { class: "app-logo", src: consent.app_logo, alt: "" })] : []),
        h("div", { class: "who" }, h("strong", { dir: "auto" }, consent.app_name),
          ...(consent.app_description ? [h("p", { class: "note", dir: "auto" }, consent.app_description)] : [])))] : []),
      h("h1", {}, t("consentTitle").replace("{site}", "⁨" + host + "⁩")),
      h("p", { class: "note" }, t("consentAs").replace("{name}", consent.name),
        ...(consent.username ? [" ", h("bdi", { dir: "ltr" }, `@${consent.username}`)] : [])),
      h("p", {}, t("consentGets")),
      h("ul", { class: "ticks" }, ...items),
      ...(consent.ask_email && consent.email ? [h("label", { class: "check", for: "consent-email" }, email,
        h("span", {}, t("consentEmail").replace("{email}", "⁨" + consent.email + "⁩")))] : []),
      ...(askPhone ? [h("label", { class: "check", for: "consent-phone" }, phone,
        h("span", {}, t("consentPhone").replace("{phone}", "⁨" + consent.phone + "⁩")))] : []),
      h("p", { class: "note" }, t(askPhone ? "consentRemoveLater" : "consentNoPhone")),
      h("div", { class: "row" }, ...buttons));
  }

  void again();
  return element;
}
