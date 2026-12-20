// AUTH-76: read only on request. A test uses the saved rules and the owner's own session.
import { api } from "./api.ts";
import { errorText, type App } from "./app.ts";
import { ask } from "./ask.ts";
import { smallButton } from "./buttons.ts";
import { h } from "./dom.ts";
import { stepReason } from "./loginGuide.ts";
import { dataTable } from "./table.ts";
import { toast } from "./toast.ts";

export function loginDebug(app: App, client: string, scopes: string[], phoneAllowed: boolean): HTMLElement {
  const t = app.language.t.bind(app.language);
  const output = h("div", { class: "column", hidden: true, "aria-live": "polite" });
  const history = h("div", { hidden: true, "aria-live": "polite" });
  const email = h("input", { type: "checkbox", id: "test-email" });
  const phone = h("input", { type: "checkbox", id: "test-phone" });
  const fields: HTMLElement[] = [];
  if (scopes.includes("email") && app.user.email)
    fields.push(h("label", { class: "check", for: email.id }, email, h("span", {}, t("testEmail"))));
  if (scopes.includes("phone") && phoneAllowed && app.user.has_phone)
    fields.push(h("label", { class: "check", for: phone.id }, phone, h("span", {}, t("testPhone"))));
  const test = smallButton(t("testLogin"), async () => {
    if (!await ask(t, t("testLoginConfirm"), "consentAllow")) return;
    test.disabled = true;
    output.hidden = true;
    output.replaceChildren();
    try {
      const reply = await api.testLogin(client, email.checked, phone.checked);
      const note = reply.result === "ok" ? t("loginTestOk").replace("{alg}", reply.alg)
        : !reply.step.choices.length ? t("loginTestUnavailable")
        : t(stepReason(reply.step.reason, reply.step.choices)).replace("{site}", "⁨" + client + "⁩");
      const close = smallButton(t("close"), () => {
        output.replaceChildren();
        output.hidden = true;
        test.focus();
      });
      output.replaceChildren(h("p", {}, note), h("pre", { class: "code", dir: "ltr" }, JSON.stringify(reply.claims, null, 2)),
        h("div", { class: "row" }, close));
      output.hidden = false;
      toast(note, reply.result === "ok" ? "ok" : "info");
    } catch (failure) {
      toast(t(errorText(failure)), "error");
    } finally {
      test.disabled = false;
    }
  });
  test.classList.add("test-login");
  const recent = smallButton(t("recentLogins"), async () => {
    recent.disabled = true;
    try {
      const attempts = await api.recentSignIns(client);
      const cell = (value: string | null) => h("td", { dir: "ltr" }, value || "—");
      history.replaceChildren(attempts.length ? dataTable(t("recentLogins"),
        [t("trafficTime"), t("loginStage"), t("loginOutcome"), t("callbackUrls"), t("loginScopes"), t("loginAsked")],
        h("tbody", {}, ...attempts.map(attempt => h("tr", {},
          h("td", {}, app.language.dateTime(attempt.at)), cell(attempt.step), cell(attempt.result),
          cell(attempt.redirect_uri), cell(attempt.scopes), cell(attempt.asked)))))
        : h("p", { class: "note" }, t("noSignIns")));
      history.hidden = false;
      toast(t("recentLoaded"), "info");
    } catch (failure) {
      toast(t(errorText(failure)), "error");
    } finally {
      recent.disabled = false;
    }
  });
  recent.classList.add("recent-logins");
  return h("section", { class: "column oauth-debug" },
    h("h3", {}, t("debugLogin")), h("p", { class: "note" }, t("testLoginNote")),
    ...(fields.length ? [h("div", { class: "row wrap" }, ...fields)] : []),
    h("div", { class: "row wrap" }, test, recent), output, history);
}
