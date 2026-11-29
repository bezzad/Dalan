// CLI-77: the Profile section: the username (AUTH-15), name and national id (CLI-120), the mobile number of a level 1 user
// (CLI-34, CLI-119: red while not verified), an email proven by a link (CLI-70, CLI-119) and Delete my account (AUTH-36).
// A number or an email that clashes with another account goes to the merge question on Login and security.
import { api } from "../api.ts";
import type { App } from "../app.ts";
import { latinDigits, phoneNumber } from "../digits.ts";
import { h } from "../dom.ts";
import { solve } from "../pow.ts";
import { deleteCard } from "./account.ts";
import { isMergeNeeded } from "./mergeCard.ts";
import { sectionPath } from "./model.ts";
import { badge, rowForm, settingRow } from "./row.ts";

export function profileSection(app: App): HTMLElement {
  const t = app.language.t.bind(app.language);
  const element = h("div", { class: "rows" });

  /** AUTH-31: the proof found another account; the merge question is on Login and security. */
  async function toMerge(): Promise<"mergeNeeded"> {
    app.go(`${sectionPath("security")}?merge=1`);
    return "mergeNeeded";
  }

  function username(): HTMLElement {
    const input = h("input", {
      id: "username", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "username", required: true, value: app.user.username ?? "" });
    return rowForm(app, {
      title: t("username"), help: t("usernameNote"), controls: [input], inputs: [input], label: t("save"),
      action: async () => {
        app.user = await api.setUsername(input.value.trim());
      },
    }).element;
  }

  /** CLI-120, AUTH-47: first name, last name and national id. */
  function person(): HTMLElement {
    const field = (id: string, value: string | null | undefined, options: Record<string, string | boolean> = {}) =>
      h("input", { id, type: "text", dir: "auto", value: value ?? "", ...options });
    const first = field("first-name", app.user.first_name, { autocomplete: "given-name" });
    const last = field("last-name", app.user.last_name, { autocomplete: "family-name" });
    const nationalId = field("national-id", app.user.national_id, { inputmode: "numeric", dir: "ltr", autocomplete: "off", maxlength: "10" });
    const label = (id: string, key: "firstName" | "lastName" | "nationalId") => h("label", { for: id }, t(key));
    return rowForm(app, {
      title: t("personTitle"), help: t("personNote"),
      controls: [label("first-name", "firstName"), first, label("last-name", "lastName"), last, label("national-id", "nationalId"), nationalId],
      inputs: [first, last, nationalId], label: t("save"),
      action: async () => {
        app.user = await api.saveProfile({
          first_name: first.value.trim(), last_name: last.value.trim(), national_id: latinDigits(nationalId.value.trim()) });
        nationalId.value = app.user.national_id ?? "";
      },
    }).element;
  }

  // CLI-34: a level 1 user verifies a mobile number with an SMS code (AUTH-26). Step 1 sends the code, step 2 checks it.
  // CLI-119: a number written but not verified (AUTH-48) is shown in red, ready to verify.
  function phone(): HTMLElement {
    if (app.user.has_phone) return settingRow(t("phone"), t("phoneSetNote"), badge(true, t));
    const unverified = app.user.unverified_phone ?? null;
    const input = h("input", {
      id: "phone", type: "tel", inputmode: "tel", dir: "ltr", autocomplete: "tel", placeholder: "09121234567", required: true,
      value: unverified ?? "", ...(unverified ? { class: "unverified", "aria-invalid": "true" } : {}) });
    const codeLabel = h("label", { for: "phone-code", hidden: true }, t("code"));
    const code = h("input", { id: "phone-code", type: "text", inputmode: "numeric", dir: "ltr", autocomplete: "one-time-code", hidden: true });
    let sentTo: string | null = null;
    const warning = unverified ? [h("span", { class: "badge off unverified" }, t("phoneNotVerified"))] : [];
    const row = rowForm(app, {
      title: t("phone"), help: t(unverified ? "phoneNotVerifiedNote" : "verifyPhoneNote"),
      controls: [...warning, input, codeLabel, code], inputs: [input, code], label: t(unverified ? "verify" : "sendCode"),
      action: async () => {
        if (sentTo === null) {
          const number = phoneNumber(input.value);
          const { challenge, difficulty } = await api.challenge({ phone: number });
          await api.sendCode(number, challenge, await solve(challenge, difficulty));
          sentTo = number;
          input.disabled = true;
          codeLabel.hidden = code.hidden = false;
          code.required = true;
          row.button.textContent = t("save");
          code.focus();
          return "codeSent";
        }
        try {
          app.user = await api.addPhone(sentTo, latinDigits(code.value));
        } catch (failure) {
          if (!isMergeNeeded(failure)) throw failure;
          return toMerge();
        }
        draw();
      },
    });
    return row.element;
  }

  // CLI-70, CLI-119: an email is proven only by the link Dalan sends to it (AUTH-49). Until then it is "not verified".
  function email(): HTMLElement {
    if (app.user.email !== null) return settingRow(t("email"), t("emailSetNote"), h("p", { dir: "ltr" }, app.user.email));
    const unverified = app.user.unverified_email ?? null;
    const input = h("input", {
      id: "email", type: "email", dir: "ltr", autocomplete: "email", placeholder: "sara@example.com", required: true, value: unverified ?? "" });
    const help = unverified ? t("emailNotVerifiedNote").replace("{email}", unverified) : t("addEmailNote");
    return rowForm(app, {
      title: t("email"), help, controls: [input], inputs: [input], label: t(unverified ? "sendLinkAgain" : "sendLink"),
      action: async () => {
        app.user = await api.sendEmailLink(input.value.trim());
        draw();
        return "linkSent";
      },
    }).element;
  }

  /** CLI-122, AUTH-53: after a new GitHub account, the rest of the sign-up on top: username, password, phone (unproven, AUTH-52). */
  function signupCard(): HTMLElement {
    const user = h("input", { id: "signup-username", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "username",
      value: app.user.username ?? "", required: true });
    const secret = h("input", { id: "signup-password", type: "password", dir: "ltr", autocomplete: "new-password", required: !app.user.has_password });
    const number = h("input", { id: "signup-phone", type: "tel", inputmode: "tel", dir: "ltr", autocomplete: "tel", placeholder: "09121234567",
      value: app.user.unverified_phone ?? "", required: !app.user.has_phone });
    const label = (id: string, key: "username" | "password" | "phone") => h("label", { for: id }, t(key));
    return rowForm(app, {
      title: t("signupTitle"), help: t("signupCardNote"),
      controls: [label("signup-username", "username"), user, label("signup-password", "password"), secret, label("signup-phone", "phone"), number],
      inputs: [user, secret, number], label: t("save"),
      action: async () => {
        app.user = await api.setUsername(user.value.trim());
        if (secret.value) await api.setPassword(secret.value);
        if (!app.user.has_phone && number.value.trim()) app.user = await api.keepPhone(phoneNumber(number.value));
        signup = false;
        draw();
        return "signupSaved";
      },
    }).element;
  }

  let signup = new URLSearchParams(location.search).get("signup") === "1";

  function draw(): void {
    // AUTH-36: an admin comes from the server's environment and cannot delete the account here.
    element.replaceChildren(...(signup ? [signupCard()] : []), username(), person(), phone(), email(), ...(app.user.admin ? [] : [deleteCard(app)]));
  }
  draw();
  return element;
}
