// CLI-96: the bell in the header. The unread count, a panel with only the unread notices, "More", and a tap opens a notice's link.
// What the panel shows is marked read, so it never shows there again; the inbox page (CLI-125) keeps it, as read.
import { api, type Notice } from "./api.ts";
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";
import type { Language } from "./i18n.ts";
import { toast } from "./toast.ts";

/** The badge on the bell: nothing at 0, "99+" over 99. */
export function badgeText(unread: number): string {
  if (unread <= 0) return "";
  return unread > 99 ? "99+" : String(unread);
}

/** A notice opens only a path of this site (never another host, never a script). */
export function noticeLink(link: string | null): string | null {
  return link && link.startsWith("/") && !link.startsWith("//") && !link.includes("\\") ? link : null;
}

/** The unread notices shown: the panel marks only these read (an older unread one it did not show stays unread). */
export function unreadIds(notices: readonly Notice[]): number[] {
  return notices.filter(notice => !notice.read).map(notice => notice.id);
}

/** CLI-125: the inbox page changed the inbox; each bell reads its count again. */
export const inboxChanged = "dalan-inbox-changed";

/** CLI-125: the inbox address. */
export const inboxPath = "/dashboard/inbox";

/** "More" asks for the notices before the oldest one shown. */
export function nextBefore(notices: readonly Notice[]): number | null {
  return notices.length ? Math.min(...notices.map(notice => notice.id)) : null;
}

/** The bell and its panel. The count is read when it is drawn, so it is new on each screen change. */
export function bellMenu(language: Language, go: (path: string) => void): HTMLElement {
  const t = language.t.bind(language);
  const count = h("span", { class: "bell-count", "aria-hidden": "true" });
  const summary = h("summary", { class: "round", title: t("inbox"), "aria-label": t("inbox") }, glyph("bell"), count);
  const list = h("ul", { class: "notices" });
  const more = h("button", { type: "button", class: "small", hidden: true }, t("more"));
  const all = h("a", { class: "all", href: inboxPath, onclick: (event: Event) => {
    event.preventDefault();
    menu.open = false;
    go(inboxPath);
  } }, t("inboxAll"));
  const panel = h("div", { class: "panel" }, h("strong", { class: "head" }, t("inbox")), list, more, all);
  const menu = h("details", { class: "menu bell" }, summary, panel);
  let shown: Notice[] = [];

  const setCount = (value: number) => {
    const unread = Math.max(0, value);
    count.textContent = badgeText(unread);
    count.hidden = unread <= 0;
    summary.setAttribute("aria-label", unread > 0 ? `${t("inbox")} (${language.number(unread)})` : t("inbox"));
  };

  const row = (notice: Notice) => {
    const link = noticeLink(notice.link);
    const body = [
      h("span", { class: "title", dir: "auto" }, notice.title),
      ...(notice.text ? [h("span", { class: "note", dir: "auto" }, notice.text)] : []),
      h("span", { class: "note when" }, language.dateTime(notice.at)),
    ];
    const item = link
      ? h("button", { type: "button", class: "item", onclick: () => { menu.open = false; go(link); } }, ...body)
      : h("div", { class: "item" }, ...body);
    if (!notice.read) item.classList.add("unread");
    return h("li", {}, item);
  };

  const draw = (page: Notice[], hasMore: boolean) => {
    shown = [...shown, ...page];
    list.append(...page.map(row));
    if (!shown.length) {
        list.replaceChildren(h("li", { class: "empty" }, glyph("bell"), h("strong", {}, t("inboxNoUnread")),
        h("span", { class: "note" }, t("inboxEmptyNote"))));
    }
    more.hidden = !hasMore;
  };

  /** Shows a page of unread notices, then marks only those read. */
  const show = async (page: { notices: Notice[]; unread: number; more: boolean }) => {
    draw(page.notices, page.more);
    const ids = unreadIds(page.notices);
    if (ids.length) {
      await api.markNotices(ids, true);
      setCount(page.unread - ids.length);
    }
  };

  const open = async () => {
    shown = [];
    list.replaceChildren();
    await show(await api.inbox(undefined, true));
  };

  menu.addEventListener("toggle", () => {
    if (menu.open) open().catch(() => toast(t("inboxFailed"), "error"));
  });
  more.addEventListener("click", () => {
    const before = nextBefore(shown);
    if (before === null) return;
    api.inbox(before, true).then(show).catch(() => toast(t("inboxFailed"), "error"));
  });

  // The count of this screen; an error leaves the bell plain (the stream or the next screen tries again).
  const refresh = () => api.inbox(undefined, true).then(page => setCount(page.unread), () => {});
  const changed = () => {
    if (!menu.isConnected) document.removeEventListener(inboxChanged, changed);
    else void refresh();
  };
  document.addEventListener(inboxChanged, changed);
  setCount(0);
  void refresh();
  return menu;
}
