// CLI-45: the chat page is the bot's own page. One header: the bot's icon and name, then search, the bell, the console, the user menu
// and the Dalan mark. No Back button: the browser and the Dalan mark go back. CLI-115: the rest is in the bot's details.
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";
import { statusLight, type LightKey } from "./light.ts";
import type { Message } from "./messages.ts";
import { initial } from "./pages.ts";
import { icon } from "./public.ts";

/** The loaded messages whose text or file name has the words, without regard to case. Empty words keep every message. */
export function matchingMessages(messages: Message[], query: string): Message[] {
  const words = query.trim().toLocaleLowerCase();
  if (words === "") return messages;
  return messages.filter(message => `${message.text} ${message.file?.name ?? ""}`.toLocaleLowerCase().includes(words));
}

/** CLI-91: the bar above the input while the bot is offline. `text` has `{name}`, where `@username` goes. */
export function offlineBar(username: string, text: string): {
  element: HTMLElement;
  /** Shows the bar for an offline bot, hides it for an online or suspended one (CLI-25 says that instead). */
  update(status: { online: boolean; last_seen: string | null }, suspended: boolean): void;
} {
  const [before = "", after = ""] = text.split("{name}");
  const element = h("p", { class: "offline-bar", role: "status", hidden: true },
    before, h("bdi", { dir: "ltr" }, `@${username}`), after);
  return { element, update: (status, suspended) => { element.hidden = status.online || suspended; } };
}

export interface ChatHeader {
  element: HTMLElement;
  /** "online" or "last seen ..." (CLI-19); shown in the bot's details (CLI-115), not in the header. */
  status: HTMLElement;
  /** The bot's name, and its showcase icon; with no icon (or a failed one) its first letter. */
  showBot(name: string, iconUrl: string | null): void;
  /** CLI-128: the light on the icon, shown from the first status on. */
  showStatus(status: { online: boolean; slow?: boolean }): void;
  /** CLI-151: what the bot is doing ("typing"), under its name with moving dots; null hides it. */
  showAction(text: string | null): void;
  /** Closes the search and shows every message again (CLI-14: before going to the pinned message). */
  clearSearch(): void;
  /** CLI-153: the console icon, for the bot's builder only (REL-67); null hides it. */
  showConsole(url: string | null): void;
}

/** CLI-153: the Console app's own icon (agent/Dalan.Agent/Console/web/icon.svg): dark tile, orange frame and prompt, green dot. */
export function consoleAppIcon(): SVGSVGElement {
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", "0 0 64 64");
  svg.setAttribute("aria-hidden", "true");
  svg.classList.add("console-app");
  const add = (tag: string, attributes: Record<string, string>) => {
    const node = document.createElementNS(ns, tag);
    for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
    svg.append(node);
  };
  add("rect", { width: "64", height: "64", rx: "14", fill: "#1b1e26" });
  add("rect", { x: "3", y: "3", width: "58", height: "58", rx: "12", fill: "none", stroke: "#d97757", "stroke-width": "3" });
  add("path", { d: "M16 22l11 10-11 10", fill: "none", stroke: "#d97757", "stroke-width": "5", "stroke-linecap": "round", "stroke-linejoin": "round" });
  add("path", { d: "M31 43h17", stroke: "#f3efe9", "stroke-width": "5", "stroke-linecap": "round" });
  add("circle", { cx: "48", cy: "18", r: "4", fill: "#3fb950" });
  return svg;
}

/**
 * CLI-153: the console address for this chat. The server's `console_url` (a bot linked to a site) wins; with none, a bot of
 * the signed-in builder gets the builder's own console site (`consoleSiteUrl`, null when none is installed), because the
 * console is one shortcut for every bot on that PC. Another user's bot never gets it.
 */
export function consoleAddress(
  foundUrl: string | null | undefined, username: string, ownBots: { username: string }[] | null, consoleSiteUrl: string | null): string | null {
  if (foundUrl) return foundUrl;
  const mine = ownBots?.some(bot => bot.username.toLowerCase() === username.toLowerCase()) ?? false;
  return mine ? consoleSiteUrl : null;
}

/** CLI-153: only a web address opens; anything else (a javascript: link) gives no icon. */
export function consoleLink(url: string | null | undefined): string | null {
  if (!url) return null;
  try {
    const parsed = new URL(url);
    return parsed.protocol === "https:" || parsed.protocol === "http:" ? parsed.href : null;
  } catch {
    return null;
  }
}

/**
 * CLI-45: the bot's icon and name, and nothing more, then search and `tools`. A press on the icon or the name calls
 * `onInfo`, which opens the bot's details (CLI-115).
 */
export function chatHeader(options: {
  username: string;
  t: (key: "search" | "close" | "botInfo" | "console" | LightKey) => string;
  onSearch: (query: string) => void;
  onInfo: () => void;
  /** The bell, the user menu and the Dalan mark, in this order; the console goes before the user menu (CLI-153). */
  tools: HTMLElement[];
}): ChatHeader {
  const { username, t, onSearch } = options;
  const light = statusLight(t);
  const face = h("span", { class: "face lit" }, h("span", { class: "avatar", "aria-hidden": "true" }, initial(username)), light.element);
  const name = h("span", { class: "name", dir: "auto" }, `@${username}`);
  const action = h("span", { class: "action", hidden: true });
  const title = h("span", { class: "title" }, name, action);
  const status = h("span", { role: "status" });
  const who = h("h1", { class: "who" },
    h("button", { type: "button", class: "bot-info", title: t("botInfo"), onclick: options.onInfo }, face, title));

  const input = h("input", { type: "search", dir: "auto", placeholder: t("search"), "aria-label": t("search") });
  const close = h("button", { type: "button", class: "round close", "aria-label": t("close"), title: t("close") }, icon("close"));
  const box = h("div", { class: "search", hidden: true }, input, close);
  const open = h("button", { type: "button", class: "round search", "aria-label": t("search"), title: t("search") }, icon("search"));
  let consoleUrl: string | null = null;
  const consoleButton = h("button", {
    type: "button", class: "round console", hidden: true, "aria-label": t("console"), title: t("console"),
    onclick: () => { if (consoleUrl) window.open(consoleUrl, "_blank", "noopener"); },
  }, consoleAppIcon());

  const closeSearch = () => {
    box.hidden = true;
    who.hidden = open.hidden = false;
    input.value = "";
    onSearch("");
  };
  open.addEventListener("click", () => {
    who.hidden = open.hidden = true;
    box.hidden = false;
    input.focus();
  });
  input.addEventListener("input", () => onSearch(input.value));
  input.addEventListener("keydown", event => { if ((event as KeyboardEvent).key === "Escape") closeSearch(); });
  close.addEventListener("click", closeSearch);

  return {
    element: h("header", { class: "bot" }, who, box, open, ...options.tools.slice(0, -2), consoleButton, ...options.tools.slice(-2)),
    status,
    clearSearch: () => { if (!box.hidden) closeSearch(); },
    showStatus: light.update,
    showConsole(url) {
      consoleUrl = consoleLink(url);
      consoleButton.hidden = consoleUrl === null;
    },
    showAction(text) {
      action.hidden = text === null;
      action.replaceChildren(...(text === null ? [] : [text, h("span", { class: "dots", "aria-hidden": "true" }, h("i"), h("i"), h("i"))]));
    },
    showBot(botName, iconUrl) {
      name.textContent = botName;
      const letter = () => h("span", { class: "avatar", "aria-hidden": "true" }, initial(botName));
      face.replaceChildren(iconUrl ? h("img", { class: "avatar", src: iconUrl, alt: "", onerror: () => face.replaceChildren(letter(), light.element) }) : letter(), light.element);
    },
  };
}

/** The bot's address that people share: `/@username` on this site. */
export function botLink(origin: string, username: string): string {
  return `${origin}/@${username}`;
}

export type BotInfoKey = "botInfo" | "close" | "copy" | "copied" | "share" | "botLink" | "botQr" | "clearMessages";

/**
 * CLI-115: the bot's details over the chat, like Telegram's profile: the big icon, the name, `@username` and the status,
 * the QR code of the bot's link (REL-60), the link with Copy, and Share where the device can share. Apart from these, at the
 * end, "Clear all chat messages" (CLI-225). Esc, ✕ or a press outside closes it.
 */
export function botInfo(options: {
  t: (key: BotInfoKey) => string;
  name: string;
  username: string;
  iconUrl: string | null;
  status: string;
  link: string;
  qrUrl: string;
  copy: (text: string) => Promise<void>;
  /** The device's share sheet (Web Share), or null where there is none. */
  share: ((data: { title: string; url: string }) => Promise<void>) | null;
  toast: (text: string) => void;
  /** CLI-225. `ready` is false when there is nothing to clear. `ask` gives the id to clear up to, or null for no; `run` gives the words of an error, or null. */
  clear: { ready: boolean; ask: () => Promise<number | null>; run: (upTo: number) => Promise<string | null> };
}): HTMLDialogElement {
  const { t, name, username, link } = options;
  const letter = () => h("span", { class: "avatar", "aria-hidden": "true" }, initial(name));
  const face = h("span", { class: "face" });
  face.replaceChildren(options.iconUrl ? h("img", { class: "avatar", src: options.iconUrl, alt: "", onerror: () => face.replaceChildren(letter()) }) : letter());
  const close = h("button", { type: "button", class: "round close", "aria-label": t("close"), title: t("close") }, icon("close"));
  const copy = h("button", { type: "button", class: "small" }, t("copy"));
  copy.addEventListener("click", () => void options.copy(link).then(() => options.toast(t("copied")), () => {}));
  const share = options.share;
  const shareButton = share ? [h("button", { type: "button", class: "primary share" }, icon("share"), t("share"))] : [];
  shareButton[0]?.addEventListener("click", () => void share!({ title: name, url: link }).catch(() => {}));
  const { clear } = options;
  const clearButton = h("button", { type: "button", class: "danger", disabled: !clear.ready }, glyph("trash"), t("clearMessages"));
  // The page behind an open dialog is dim and silent to a screen reader, so the error of a toast stands here too.
  const clearError = h("p", { class: "error", role: "alert" });
  const busy = (on: boolean) => {
    clearButton.disabled = on;
    clearButton.classList.toggle("busy", on);
    clearButton.setAttribute("aria-busy", String(on));
  };
  clearButton.addEventListener("click", () => void (async () => {
    const upTo = await clear.ask();
    if (upTo === null) return;
    clearError.textContent = "";
    busy(true);
    const failure = await clear.run(upTo);
    if (failure === null) return dialog.close();
    busy(false);
    clearError.textContent = failure;
    clearButton.focus();
  })());
  const dialog = h("dialog", { class: "modal bot-info", "aria-label": t("botInfo") },
    close,
    face,
    h("h2", { dir: "auto" }, name),
    h("p", { class: "note" }, h("bdi", { dir: "ltr" }, `@${username}`), options.status ? ` · ${options.status}` : ""),
    h("img", { class: "qr", src: options.qrUrl, alt: t("botQr"), width: "200", height: "200" }),
    h("div", { class: "link" }, h("span", { class: "note" }, t("botLink")), h("bdi", { dir: "ltr" }, link), copy),
    ...shareButton,
    h("div", { class: "clear" }, clearButton, clearError)) as HTMLDialogElement;
  close.addEventListener("click", () => dialog.close());
  // A press on the backdrop is a press on the dialog itself.
  dialog.addEventListener("click", event => { if (event.target === dialog) dialog.close(); });
  dialog.addEventListener("close", () => dialog.remove());
  return dialog;
}
