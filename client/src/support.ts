import { api, ApiError, type SupportChallenge, type SupportHistory, type SupportMessage, type SupportTopic } from "./api.ts";
import { backButton, linkButton } from "./buttons.ts";
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";
import type { Language, TextKey } from "./i18n.ts";
import { track } from "./overlays.ts";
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

export function supportForm(context: Context): HTMLElement {
  const t = context.language.t.bind(context.language);
  const email = h("input", { type: "email", required: true, dir: "ltr", autocomplete: "email",
    readonly: context.email !== null, value: context.email ?? "" });
  const subject = h("input", { dir: "auto", required: true });
  const message = h("textarea", { rows: "6", dir: "auto", required: true });
  const status = h("p", { class: "note", role: "status" });
  const challenge = context.loggedIn ? null : challengeField(t, status);
  const send = h("button", { type: "submit", class: "primary" }, t("send"));
  const hint = !context.email && context.loggedIn ? h("p", { class: "note" }, t("supportAccountEmail")) : null;
  const form = h("form", { class: "card column support-form", onsubmit: event => {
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
  return h("button", { type: "button", class: "round support-launch", "aria-haspopup": "dialog",
    "aria-label": t("supportTitle"), title: t("supportTitle"), onclick: open }, glyph("chats"));
}

/** Keep scroll and hit testing in the dialog even on mobile browsers that scroll a native backdrop. */
function supportOverlay(dialog: HTMLDialogElement, launcher: HTMLButtonElement): () => void {
  let cleanup: (() => void) | null = null;
  const release = () => { cleanup?.(); cleanup = null; };
  dialog.addEventListener("close", release);
  return () => {
    if (dialog.open) return;
    const { scrollX, scrollY, visualViewport } = window;
    const root = document.documentElement;
    const syncViewport = () => {
      if (!visualViewport) return;
      dialog.style.setProperty("--support-viewport-height", `${visualViewport.height}px`);
      dialog.style.setProperty("--support-viewport-top", `${visualViewport.offsetTop}px`);
    };
    root.style.setProperty("--support-page-top", `${-scrollY}px`);
    root.classList.add("support-page-locked");
    syncViewport();
    dialog.showModal();
    visualViewport?.addEventListener("resize", syncViewport);
    visualViewport?.addEventListener("scroll", syncViewport);
    const untrack = track(() => { dialog.close(); release(); });
    cleanup = () => {
      untrack();
      visualViewport?.removeEventListener("resize", syncViewport);
      visualViewport?.removeEventListener("scroll", syncViewport);
      root.classList.remove("support-page-locked");
      root.style.removeProperty("--support-page-top");
      window.scrollTo({ left: scrollX, top: scrollY, behavior: "instant" });
      launcher.focus({ preventScroll: true });
    };
  };
}

export function supportBubble(context: Context, path: string, install: () => { name?: string; error?: string } = () => ({})): HTMLElement {
  const t = context.language.t.bind(context.language);
  const dialog = h("dialog", { class: "support-dialog", "aria-label": t("supportTitle") });
  const scrim = h("div", {
    class: "support-scrim", "aria-hidden": "true",
    onpointerdown: event => event.preventDefault(),
  });
  scrim.addEventListener("touchmove", event => { if (event.touches.length === 1) event.preventDefault(); }, { passive: false });
  const view = h("div", { class: "support-panel-view" });
  const close = h("button", { type: "button", class: "round", title: t("close"), "aria-label": t("close"),
    autofocus: true, onclick: () => dialog.close() }, glyph("x"));
  const history = h("button", { type: "button", class: "round", title: t("supportMine"), "aria-label": t("supportMine"),
    onclick: () => showHistory() }, glyph("inbox"));
  const panel = h("section", { class: "support-panel" },
    h("header", { class: "row support-panel-head" }, glyph("chats"), h("h2", {}, t("supportTeam")), history, close), view);
  dialog.append(scrim, panel);
  let openPanel: () => void;
  let composer: HTMLElement | undefined;
  let faq: { question: string; answer: string }[] = [];
  let settings: ReturnType<typeof api.publicSettings> | undefined;
  const launcher = supportLauncher(t, () => {
    if (!view.firstChild) edit();
    openPanel();
  });
  openPanel = supportOverlay(dialog, launcher);

  function edit(): void {
    if (!composer) composer = compose();
    view.replaceChildren(composer);
  }

  function showPage(content: HTMLElement): void {
    view.replaceChildren(h("div", { class: "column support-panel-scroll" },
      backButton(t("supportNew"), edit), content));
  }

  const localContext = {
    ...context,
    go(path: string) {
      const id = /^\/support\/(\d+)$/.exec(path)?.[1];
      if (id) showPage(supportThread(localContext, Number(id)));
      else if (path === "/support") showHistory();
      else if (path === "/contact") edit();
      else context.go(path);
    },
  };

  function showHistory(): void {
    showPage(context.loggedIn ? supportList(localContext) : supportPage(localContext, "/support", ""));
  }

  function compose(): HTMLElement {
    const message = h("textarea", { dir: "auto", rows: "2", required: true, "aria-label": t("contactText"),
      placeholder: t("supportAsk") });
    const results = h("div", { class: "column support-suggestions" });
    const contact = h("div", { class: "column" });
    const status = h("p", { class: "note support-feedback", role: "status" });
    const installContext = h("p", { class: "note support-context", hidden: true });
    const scroll = h("div", { class: "column support-panel-scroll" }, results, contact);
    const send = h("button", { type: "submit", class: "primary", "aria-label": t("supportSend") }, t("send"));
    let email: HTMLInputElement | undefined;
    let challenge: ReturnType<typeof challengeField> | undefined;
    // The captured values are shown for review before any send.
    const { name, error } = install();
    const extras = [name ? `${t("supportApp")}: ${name}` : "",
      error ? `${t("supportInstallError")}: ${error}` : ""].filter(Boolean);
    installContext.hidden = extras.length === 0;
    installContext.textContent = extras.join(" · ");

    function answer(title: string, text: string, opened: Set<string>): HTMLElement {
      return h("details", { class: "support-answer", open: opened.has(title) }, h("summary", {}, h("span", {}, title), glyph("down")),
        h("p", { dir: "auto" }, text));
    }

    function suggest(): void {
      const query = message.value.trim();
      const opened = new Set(Array.from(results.querySelectorAll("details[open] summary"), summary => summary.textContent ?? ""));
      const examples = supportGuides(query, path).slice(0, query ? 2 : 1)
        .map(guide => answer(t(guide.title), t(guide.next), opened));
      const matches = supportFaq(query, faq).map(item => answer(item.question, item.answer, opened));
      const nearby = [...matches, ...examples].slice(0, 3);
      const label = nearby.length > 0 ? t("supportSuggested") : t(query ? "supportNoMatch" : "supportIntro");
      results.replaceChildren(h("p", { class: "note", role: "status" }, label), ...nearby);
    }

    function addContact(): void {
      email = h("input", { type: "email", dir: "ltr", autocomplete: "email", required: true });
      challenge = context.loggedIn ? undefined : challengeField(t, status);
      contact.replaceChildren(h("p", { class: "note" }, t("supportFinish")),
        field(t("email"), email), ...(challenge ? [challenge.element] : []));
      results.hidden = true;
      email.focus({ preventScroll: true });
      scroll.scrollTop = 0;
    }

    const form = h("form", { class: "support-compose", onsubmit: event => {
      event.preventDefault();
      const text = message.value.trim();
      if (!text || send.disabled) return;
      if (!context.email && !email) return addContact();
      if (challenge && !challenge.id()) return;
      const address = context.email ?? email!.value.trim();
      const body = [text, ...extras].join("\n");
      send.disabled = true;
      status.textContent = "";
      api.contact(address, "", body, challenge?.id(), challenge?.answer.value)
        .then(async result => {
          if (result.pending) {
            composer = undefined;
            const resend = h("button", { type: "button", class: "small",
              onclick: () => resend.replaceWith(resendForm(localContext, result.id, address)) }, t("supportResend"));
            showPage(h("section", { class: "column" }, h("p", { role: "status" }, t("supportPending")),
              h("p", { class: "note" }, `${t("supportReference")} `, h("bdi", {}, String(result.id))), resend));
            return;
          }
          if (!context.email) {
            await api.sendEmailLink(address).then(() => toast(t("supportEmailSent")), () => toast(t("supportAccountEmail"), "info"));
          }
          composer = undefined;
          localContext.go(pathFor(result.id));
        }, failure => {
          report(t, status, failure);
          if (challenge) void challenge.refresh();
        }).finally(() => { send.disabled = false; });
    } }, scroll, h("div", { class: "column support-compose-footer" }, installContext, status,
      h("div", { class: "support-compose-row" }, message, send)));
    message.addEventListener("input", () => { if (!results.hidden) suggest(); });
    suggest();
    settings ??= api.publicSettings();
    void settings.then(numbers => {
      if (numbers.contact_max_length) {
        const contextLength = extras.length ? extras.join("\n").length + 1 : 0;
        message.maxLength = Math.max(1, numbers.contact_max_length - contextLength);
      }
      faq = faqItems(context.language.current, numbers, value => context.language.number(value));
      if (!results.hidden) suggest();
    }, () => { settings = undefined; });
    return form;
  }

  return h("div", {}, launcher, dialog);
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
  const status = h("p", { class: "note", role: "status", hidden: true });
  const retry = h("button", { type: "button", class: "small", hidden: true, onclick: () => { void next(); } }, t("supportRetry"));
  const end = h("div", { class: "support-list-end", "aria-hidden": "true" });
  let cursor: number | undefined;
  const observer = new IntersectionObserver(([entry]) => {
    if (entry?.isIntersecting && rows.isConnected) void next();
  });
  const untrack = track(() => { observer.disconnect(); untrack(); });

  async function next(): Promise<void> {
    observer.disconnect();
    retry.hidden = true;
    status.hidden = false;
    status.textContent = t("loading");
    try {
      const topics = await api.supportList(admin, cursor);
      if (!rows.isConnected) return untrack();
      status.hidden = true;
      const nextCursor = topics.at(-1)?.id;
      if (nextCursor === undefined || nextCursor === cursor) {
        if (cursor === undefined) rows.append(h("p", { class: "note" }, t("noMessages")));
        end.remove();
        return untrack();
      }
      rows.append(...topics.map(topic => supportTopicRow(context, topic,
        admin ? `/dashboard/admin/messages/${topic.id}` : pathFor(topic.id), admin)));
      cursor = nextCursor;
      observer.observe(end);
    } catch (error) {
      if (!rows.isConnected) return untrack();
      report(t, status, error);
      retry.hidden = false;
    }
  }
  void next();
  return h("div", { class: "column" }, rows, status, retry, end);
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
  const retryLoad = h("button", { type: "button", class: "small", hidden: true, onclick: () => { void loadHistory(); } }, t("supportRetry"));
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

  panel.append(heading, status, retryLoad);
  void api.publicSettings().then(numbers => { if (numbers.contact_max_length) input.maxLength = numbers.contact_max_length; }, () => {});
  async function loadHistory(): Promise<void> {
    retryLoad.hidden = true;
    status.textContent = t("loading");
    try {
      const latest = await api.supportHistory(id, admin, guest);
      heading.textContent = latest.subject || t("supportTitle");
      const pages = [latest.messages];
      let before = latest.before;
      while (before != null && panel.isConnected) {
        const page = await api.supportHistory(id, admin, guest, before);
        pages.push(page.messages);
        before = page.before;
      }
      if (!panel.isConnected) return;
      for (const messages of pages.reverse()) list.append(...messages.map(messageRow));
      status.textContent = "";
      panel.replaceChildren(heading, ...(admin ? [adminActions(latest)] : []), list, composer, status);
      if (admin && !latest.read) void api.markMessage(id, true).catch(error => report(t, status, error));
    } catch (error) {
      if (!panel.isConnected) return;
      report(t, status, error);
      if (guest && error instanceof ApiError && error.status === 404) panel.append(resendForm(context, id));
      else retryLoad.hidden = false;
    }
  }
  void loadHistory();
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
