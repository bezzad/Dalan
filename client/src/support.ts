import { api, ApiError, type SupportChallenge, type SupportHistory, type SupportMessage, type SupportTopic } from "./api.ts";
import { linkButton } from "./buttons.ts";
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";
import type { Language, TextKey } from "./i18n.ts";
import { faqItems } from "./pages.ts";
import { supportFaq, supportGuides } from "./supportSearch.ts";
import { toast } from "./toast.ts";

type Context = { language: Language; loggedIn: boolean; email: string | null; go(path: string): void };
const pathFor = (id: number) => `/support/${id}`;
type Translate = (key: TextKey) => string;

function errorLabel(error: unknown): TextKey {
  if (error instanceof ApiError) {
    if (error.code === "bad_challenge") return "supportChallengeError";
    if (error.code === "bad_support_link") return "supportBadLink";
    if (error.status === 429) return "tooFast";
    if (error.status === 404) return "supportLinkMissing";
  }
  return "failed";
}

function field(label: string, input: HTMLElement): HTMLElement {
  return h("label", { class: "column support-field" }, h("span", {}, label), input);
}

function report(t: Translate, status: HTMLElement, error: unknown): void {
  status.textContent = t(errorLabel(error));
  toast(status.textContent, "error");
}

function challengeField(t: Translate, status: HTMLElement) {
  let challenge: SupportChallenge | null = null;
  const answer = h("input", { inputmode: "numeric", autocomplete: "off", dir: "ltr", required: true });
  const image = h("img", { alt: t("supportChallenge"), hidden: true });
  const audio = h("audio", { preload: "none" });
  const listen = h("button", { type: "button", class: "small", disabled: true, onclick: () => { void audio.play().catch(error => report(t, status, error)); } }, t("supportAudio"));
  const reload = h("button", { type: "button", class: "small", onclick: () => { void refresh(); } }, t("supportNewChallenge"));
  async function refresh(): Promise<void> {
    reload.disabled = listen.disabled = true;
    answer.value = "";
    challenge = null;
    image.hidden = true;
    try {
      challenge = await api.supportChallenge();
      image.src = challenge.image_url;
      image.hidden = false;
      audio.src = challenge.audio_url;
      listen.disabled = false;
    } catch (error) {
      status.textContent = t(errorLabel(error));
    } finally { reload.disabled = false; }
  }
  void refresh();
  return { element: h("div", { class: "column support-challenge" }, image,
    h("div", { class: "row wrap" }, listen, reload), field(t("supportChallenge"), answer)),
    answer, refresh, id: () => challenge?.id };
}

function resendForm(context: Context, id?: number, email?: string): HTMLElement {
  const t = context.language.t.bind(context.language);
  const number = h("input", { type: "number", min: "1", required: true, dir: "ltr", value: id === undefined ? "" : String(id) });
  const address = h("input", { type: "email", required: true, dir: "ltr", autocomplete: "email", value: email ?? "" });
  const status = h("p", { class: "note", role: "status" });
  const challenge = challengeField(t, status);
  const send = h("button", { type: "submit", class: "primary" }, t("supportResend"));
  return h("form", { class: "card column", onsubmit: event => {
    event.preventDefault();
    const key = challenge.id();
    if (!key) return;
    send.disabled = true;
    api.resendSupport(Number(number.value), address.value.trim(), key, challenge.answer.value)
      .then(() => { status.textContent = t("supportPending"); }, error => report(t, status, error))
      .finally(() => { send.disabled = false; void challenge.refresh(); });
  } }, field(t("supportReference"), number), field(t("email"), address), challenge.element, send, status);
}

export function supportForm(context: Context, draft = "", compact = false): HTMLElement {
  const t = context.language.t.bind(context.language);
  const email = h("input", { type: "email", required: true, dir: "ltr", autocomplete: "email",
    readonly: context.email !== null, value: context.email ?? "" });
  const subject = h("input", { dir: "auto", required: true });
  const message = h("textarea", { rows: compact ? "4" : "6", dir: "auto", required: true }, draft);
  const status = h("p", { class: "note", role: "status" });
  const challenge = context.loggedIn ? null : challengeField(t, status);
  const send = h("button", { type: "submit", class: "primary" }, t("send"));
  const hint = !context.email && context.loggedIn ? h("p", { class: "note" }, t("supportAccountEmail")) : null;
  const form = h("form", { class: compact ? "column support-form" : "card column support-form", onsubmit: event => {
    event.preventDefault();
    if (challenge && !challenge.id()) return;
    status.textContent = "";
    send.disabled = true;
    api.contact(email.value.trim(), subject.value.trim(), message.value, challenge?.id(), challenge?.answer.value).then(async result => {
      if (!result.pending) {
        if (context.loggedIn && !context.email) {
          await api.sendEmailLink(email.value.trim()).then(() => toast(t("supportEmailSent")),
            () => toast(t("supportAccountEmail"), "info"));
        }
        toast(t("supportSent"));
        context.go(pathFor(result.id));
        return;
      }
      const resend = h("button", { type: "button", class: "small", onclick: () => {
        resend.replaceWith(resendForm(context, result.id, email.value.trim()));
      } }, t("supportResend"));
      form.replaceWith(h("section", { class: "card column" }, h("p", { role: "status" }, t("supportPending")),
        h("p", {}, `${t("supportReference")} `, h("bdi", {}, String(result.id))), resend));
    }, error => {
      report(t, status, error);
      if (challenge) void challenge.refresh();
    }).finally(() => { send.disabled = false; });
  } }, field(t("email"), email), field(t("supportSubject"), subject), field(t("contactText"), message),
  ...(hint ? [hint] : []), ...(challenge ? [challenge.element] : []), send, status);

  void api.publicSettings().then(numbers => {
    if (numbers.contact_max_length) message.maxLength = numbers.contact_max_length;
    if (numbers.support_subject_max_length) subject.maxLength = numbers.support_subject_max_length;
  }, () => {});
  return form;
}

export function supportLauncher(t: Translate, open: () => void): HTMLButtonElement {
  return h("button", { type: "button", class: "support-launch", "aria-haspopup": "dialog", onclick: open },
    glyph("chats"), t("supportTitle"));
}

export function supportBubble(context: Context, path: string, install: () => { name?: string; error?: string } = () => ({})): HTMLElement {
  const t = context.language.t.bind(context.language);
  const dialog = h("dialog", { class: "modal support-panel", "aria-label": t("supportTitle") });
  const launch = supportLauncher(t, () => {
    dialog.showModal();
    if (loadedFaq) return;
    loadedFaq = true;
    void api.publicSettings().then(numbers => {
      faq = faqItems(context.language.current, numbers, value => context.language.number(value));
      if (!started) suggestions();
    }, () => { loadedFaq = false; });
  });
  const area = h("div", { class: "column support-panel-body" });
  const question = h("input", { type: "search", placeholder: t("supportAsk"), "aria-label": t("supportAsk") });
  const results = h("div", { class: "column support-suggestions", "aria-live": "polite" });
  let faq: { question: string; answer: string }[] = [];
  let started = false;
  let loadedFaq = false;

  function suggestions(): void {
    results.replaceChildren(...supportGuides(question.value, path).map(guide => h("section", { class: "card column" },
      h("p", {}, t(guide.next)), linkButton(guide.path, t(guide.title), { go: context.go, glyph: "book" }))),
    ...supportFaq(question.value, faq).map(item => h("section", { class: "card column" }, h("strong", {}, item.question),
      h("p", {}, item.answer), linkButton("/faq", t("faq"), { go: context.go }))));
  }

  function start(): void {
    const { name, error } = install();
    const draft = [question.value.trim(), name ? `${t("supportApp")}: ${name}` : "",
      error ? `${t("supportInstallError")}: ${error}` : ""].filter(Boolean).join("\n");
    area.replaceChildren(supportForm(context, draft, true));
    started = true;
  }

  question.addEventListener("input", suggestions);
  area.append(h("p", { class: "support-intro" }, t("supportHello")), question, results,
    h("div", { class: "row wrap" },
      h("button", { type: "button", class: "primary", onclick: start }, t("supportWrite")),
      linkButton("/support", t("supportMine"), { go: context.go })));
  suggestions();
  dialog.append(h("div", { class: "row support-panel-head" }, glyph("chats"), h("h2", {}, t("supportTitle")),
    h("button", { type: "button", class: "round", title: t("close"), "aria-label": t("close"),
      onclick: () => dialog.close() }, glyph("x"))), area);
  return h("div", {}, launch, dialog);
}

export function supportTopicRow(context: Context, topic: SupportTopic, path: string, admin = false): HTMLElement {
  const t = context.language.t.bind(context.language);
  const name = topic.subject || t("supportTitle");
  return h("article", { class: topic.unread ? "card unread column support-row" : "card column support-row" },
    h("div", { class: "row wrap" }, h("strong", { dir: "auto" }, name),
      h("span", { class: "badge" }, t(topic.resolved ? "supportClosed" : "supportOpen")),
      ...(topic.unread ? [h("span", { class: "note" }, t("supportUnread"))] : [])),
    ...(admin ? [h("p", { class: "note" }, topic.user_id ? `${t("supportUser")} #${topic.user_id} · ` : `${t("supportGuest")} · `,
      h("bdi", {}, topic.email ?? ""))] : []),
    h("p", { dir: "auto", class: "support-preview" }, topic.preview),
    h("div", { class: "row wrap" }, h("time", { class: "note", datetime: topic.updated_at }, context.language.dateTime(topic.updated_at)),
      linkButton(path, t("open"), { go: context.go, glyph: "chats" })));
}

export function supportList(context: Context, admin = false): HTMLElement {
  const t = context.language.t.bind(context.language);
  const rows = h("div", { class: "column" });
  const error = h("p", { class: "error", role: "status" });
  const more = h("button", { type: "button", hidden: true, onclick: () => { void next(); } }, t("olderRows"));
  let cursor: number | undefined;
  async function next(): Promise<void> {
    more.disabled = true;
    try {
      const topics = await api.supportList(admin, cursor);
      const content = topics.map(topic => supportTopicRow(context, topic,
        admin ? `/dashboard/admin/messages/${topic.id}` : pathFor(topic.id), admin));
      if (!cursor && content.length === 0) rows.append(h("p", { class: "note" }, t("noMessages")));
      rows.append(...content);
      cursor = topics.at(-1)?.id;
      more.hidden = content.length === 0;
    } catch (failure) { report(t, error, failure); }
    finally { more.disabled = false; }
  }
  void next();
  return h("div", { class: "column" }, rows, error, more);
}

export function supportThread(context: Context, id: number, admin = false): HTMLElement {
  const t = context.language.t.bind(context.language);
  const guest = !context.loggedIn;
  const status = h("p", { class: "note", role: "status" });
  const panel = h("section", { class: "card column support-thread" });
  const heading = h("h2", { dir: "auto" }, t("supportTitle"));
  const list = h("ol", { class: "messages" });
  const input = h("textarea", { rows: "3", dir: "auto", required: true });
  const send = h("button", { type: "submit", class: "primary" }, t("send"));
  let cursor: number | undefined;
  const older = h("button", { type: "button", class: "small", hidden: true, onclick: () => {
    if (!cursor) return;
    older.disabled = true;
    api.supportHistory(id, admin, guest, cursor).then(page => {
      list.prepend(...page.messages.map(messageRow));
      cursor = page.before ?? undefined;
      older.hidden = cursor === undefined;
    }, error => report(t, status, error)).finally(() => { older.disabled = false; });
  } }, t("supportOlder"));
  let retry: { id: string; text: string } | null = null;

  function messageRow(message: SupportMessage): HTMLElement {
    const mine = admin ? message.from_support : !message.from_support;
    return h("li", { class: mine ? "user" : "" }, h("strong", { class: "note" },
      t(message.from_support ? "supportTeam" : admin ? "supportUser" : "supportYou")),
      h("p", { dir: "auto" }, message.text), h("time", { datetime: message.at }, context.language.dateTime(message.at)));
  }

  const composer = h("form", { class: "column support-form", onsubmit: event => {
    event.preventDefault();
    const text = input.value.trim();
    if (!text || send.disabled) return;
    if (retry?.text !== text) retry = { id: crypto.randomUUID(), text };
    send.disabled = true;
    api.supportReply(id, admin, guest, text, retry.id).then(reply => {
      list.append(messageRow(reply));
      input.value = "";
      retry = null;
      status.textContent = t(admin ? "saved" : "supportSent");
      toast(status.textContent);
    }, error => report(t, status, error)).finally(() => { send.disabled = false; });
  } }, field(t("contactText"), input), send);

  function adminActions(page: SupportHistory): HTMLElement {
    let resolved = page.resolved;
    const toggle = h("button", { type: "button", class: "small", onclick: () => {
      toggle.disabled = true;
      api.supportResolve(id, !resolved).then(result => {
        resolved = result.resolved;
        toggle.textContent = t(resolved ? "supportReopen" : "supportResolve");
        toast(t("saved"));
      }, error => report(t, status, error)).finally(() => { toggle.disabled = false; });
    } }, t(resolved ? "supportReopen" : "supportResolve"));
    const sender = page.sender;
    return h("div", { class: "row wrap" },
      ...(sender?.user_id
        ? [linkButton(`/dashboard/admin/users/${sender.user_id}`, `${t("userWord")} #${sender.user_id}`, { go: context.go, small: true, glyph: "profile" })]
        : [h("span", { class: "badge" }, t("supportGuest"))]),
      ...(sender ? [h("bdi", {}, sender.email)] : []), toggle);
  }

  panel.append(heading, status);
  void api.publicSettings().then(numbers => { if (numbers.contact_max_length) input.maxLength = numbers.contact_max_length; }, () => {});
  void api.supportHistory(id, admin, guest).then(page => {
    heading.textContent = page.subject || t("supportTitle");
    cursor = page.before ?? undefined;
    older.hidden = cursor === undefined;
    list.append(...page.messages.map(messageRow));
    panel.replaceChildren(heading, ...(admin ? [adminActions(page)] : []), older, list, composer, status);
    if (admin && !page.read) void api.markMessage(id, true).catch(error => report(t, status, error));
  }, error => {
    report(t, status, error);
    if (guest) panel.append(resendForm(context, id));
  });
  return panel;
}

export function supportPage(context: Context, path: string, token: string): HTMLElement {
  const t = context.language.t.bind(context.language);
  if (path === "/support/verify") {
    const status = h("p", { class: "note", role: "status" }, token ? "" : t("supportBadLink"));
    const open = h("button", { type: "button", class: "primary", disabled: !token, onclick: () => {
      open.disabled = true;
      api.verifySupport(token).then(result => context.go(pathFor(result.id)), error => {
        report(t, status, error);
        open.disabled = false;
      });
    } }, t("supportVerify"));
    return h("section", { class: "card column" }, h("h2", {}, t("supportTitle")), open, status,
      linkButton("/support", t("supportResend"), { go: context.go }));
  }

  const id = /^\/support\/([1-9][0-9]*)$/.exec(path)?.[1];
  if (id) return h("div", { class: "column" }, linkButton("/support", t("supportMine"), { go: context.go }), supportThread(context, Number(id)));
  if (!context.loggedIn) return h("div", { class: "column" }, h("p", {}, t("supportLinkMissing")),
    linkButton("/?next=%2Fsupport", t("login"), { go: context.go }), resendForm(context));
  return h("div", { class: "column" }, h("h2", { class: "title" }, t("supportMine")),
    linkButton("/contact", t("supportNew"), { go: context.go, variant: "primary" }), supportList(context));
}
