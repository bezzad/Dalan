// CLI-127: the inbox page. Every notice, newest first, with "More": unread ones bold, read ones grey. Each one has "Mark read"
// or "Mark unread" and "Delete"; the page has "Mark all read" and "Clear all" (asks first). The bell (CLI-96) shows only unread ones.
import { smallButton } from "../buttons.ts";
import { api, type Notice } from "../api.ts";
import { errorText, type App } from "../app.ts";
import { ask } from "../ask.ts";
import { h } from "../dom.ts";
import { glyph } from "../icon.ts";
import { inboxChanged, nextBefore, noticeLink } from "../inbox.ts";
import { toast } from "../toast.ts";

/** The newest notice shown: "Mark all read" and "Clear all" reach up to it, so one that came later stays. Null when none. */
export function newestId(notices: readonly Notice[]): number | null {
  return notices.length ? Math.max(...notices.map(notice => notice.id)) : null;
}

export function inboxSection(app: App): HTMLElement {
  const t = app.language.t.bind(app.language);
  let notices: Notice[] = [];
  let hasMore = false;
  let loaded = false;
  const list = h("ul", { class: "rows notices" });
  const more = h("button", { type: "button", class: "small", hidden: true }, t("more"));
  const markAll = h("button", { type: "button" }, t("markAllRead"));
  const clear = h("button", { type: "button" }, t("clearInbox"));
  const actions = h("div", { class: "row wrap list-actions" }, markAll, clear);
  const element = h("section", { class: "card inbox" }, actions, list, more);

  /** Runs a change; the bells read their count again. */
  const change = async (work: () => Promise<unknown>) => {
    try {
      await work();
      document.dispatchEvent(new Event(inboxChanged));
    } catch (failure) {
      toast(t(errorText(failure)), "error");
    }
    draw();
  };

  const setRead = (notice: Notice, read: boolean) => change(async () => {
    await api.markNotices([notice.id], read);
    notice.read = read;
  });

  const remove = (notice: Notice) => change(async () => {
    await api.deleteNotice(notice.id);
    notices = notices.filter(other => other.id !== notice.id);
  });

  const row = (notice: Notice) => {
    const link = noticeLink(notice.link);
    const title = h("strong", { class: "title", dir: "auto" }, notice.title);
    // CLI-170: a notice with a page has Open, a button like the others in its row.
    const open = link ? [smallButton(t("open"), () => void (async () => {
      if (!notice.read) await setRead(notice, true);
      app.go(link);
    })())] : [];
    return h("li", { class: notice.read ? "notice" : "notice unread" },
      h("div", { class: "line" },
        h("div", { class: "who" }, title,
          ...(notice.text ? [h("span", { class: "note", dir: "auto" }, notice.text)] : []),
          h("span", { class: "note when" }, app.language.dateTime(notice.at))),
        ...open,
        h("button", { type: "button", class: "small", onclick: () => void setRead(notice, !notice.read) },
          t(notice.read ? "markUnread" : "markRead")),
        h("button", { type: "button", class: "small", onclick: () => void remove(notice) }, t("delete"))));
  };

  function draw(): void {
    const none = notices.length === 0;
    list.replaceChildren(...(none && !loaded ? [] : none
      ? [h("li", { class: "empty" }, glyph("inbox"), h("strong", {}, t("inboxEmpty")), h("span", { class: "note" }, t("inboxEmptyNote")))]
      : notices.map(row)));
    more.hidden = !hasMore;
    actions.hidden = none;
    markAll.disabled = !notices.some(notice => !notice.read);
  }

  const load = async (before?: number) => {
    try {
      const page = await api.inbox(before);
      notices = before ? [...notices, ...page.notices] : page.notices;
      hasMore = page.more;
      loaded = true;
      draw();
    } catch {
      toast(t("inboxFailed"), "error");
    }
  };

  markAll.addEventListener("click", () => {
    const upTo = newestId(notices);
    if (upTo === null) return;
    void change(async () => {
      await api.readInbox(upTo);
      for (const notice of notices) notice.read = true;
    });
  });

  clear.addEventListener("click", async () => {
    const upTo = newestId(notices);
    if (upTo === null || !await ask(t, t("clearInboxConfirm"), "clearInbox", true)) return;
    void change(async () => {
      await api.clearInbox(upTo);
      notices = [];
      hasMore = false;
    });
  });

  more.addEventListener("click", () => {
    const before = nextBefore(notices);
    if (before !== null) void load(before);
  });

  draw();
  void load();
  return element;
}
