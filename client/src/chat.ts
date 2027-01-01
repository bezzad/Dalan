// The chat with one bot: history, live messages, reply buttons (CLI-07), inline buttons (CLI-13),
// the pinned bar (CLI-14), the command menu (CLI-15), files (CLI-16), the read position (CLI-18),
// the bot's status (CLI-19), the "not delivered" mark (CLI-20), paste and drop (CLI-47), replies (CLI-52),
// presses in progress (CLI-53), formatted text (CLI-54), command suggestions (CLI-74), the offline bar (CLI-91) and the input:
// the user deletes a message (CLI-224) or clears the chat (CLI-225),
// Enter like Telegram (CLI-85), the growing box (CLI-86), the big editor (CLI-87), a draft per chat (CLI-88),
// the picture viewer (CLI-89) and HTML files in the app (CLI-90).
import { api, ApiError, type Bot, type Command } from "./api.ts";
import { buttonFace } from "./buttonFace.ts";
import { paintIcons, watchLook } from "./svgIcons.ts";
import { rememberChat } from "./localDraft.ts";
import { errorText, type App, type Screen } from "./app.ts";
import { ask, tell } from "./ask.ts";
import { botInfo, botLink, chatHeader, consoleAddress, matchingMessages, offlineBar } from "./chatHeader.ts";
import { coarsePointer, Drafts, enterAction, expandShown, grow, insertText, pressOf } from "./compose.ts";
import { h } from "./dom.ts";
import { dictation } from "./dictation.ts";
import { openEditor } from "./editor.ts";
import { formatNodes, formatTree } from "./format.ts";
import { consoleSiteOf } from "./consoleGuide.ts";
import { botIconUrl, glyph } from "./icon.ts";
import { goCheck, takeCode } from "./botPasskey.ts";
import { consoleOpenUrl } from "./siteLanguage.ts";
import { toast } from "./toast.ts";
import {
  BotAction, buttonAction, clock, commandMessage, fileView, fillText, firstFile, fitsSize, isReplySwipe, KeyboardState, PressState, quoteLine, suggest,
  ownSvg, ReadPosition, replyKeyboard, stamp, ticks,
  longPressKept, longPressMs, type ButtonLabel, type ButtonStyle, type DrawnLabel, type FileInfo, type InlineButton, type Message, type ReplyInfo } from "./messages.ts";
import { messageMenu } from "./messageMenu.ts";
import { icon, notFoundSection } from "./public.ts";
import { track } from "./overlays.ts";
import { openHtml, openPicture } from "./viewer.ts";

/** `tools`: the bell, the user menu and the Dalan mark, for the end of the header (CLI-45). */
export function chatScreen(app: App, username: string, tools: HTMLElement[]): Screen {
  const t = app.language.t.bind(app.language);
  /** CLI-45: the words of the search; empty shows every message. */
  let query = "";
  const header = chatHeader({ username, t, tools, onSearch: words => { query = words; draw(); }, onInfo: showInfo });
  const read = new ReadPosition();
  const keys = new KeyboardState();
  /** CLI-151: what the bot is doing, shown under its name. */
  const botAction = new BotAction();
  let actionTimer = 0;
  const showAction = () => {
    const key = botAction.current(Date.now());
    header.showAction(key === null ? null : t(key));
  };
  const pinBar = h("button", { type: "button", class: "pinned", dir: "auto", hidden: true });
  const older = h("button", { type: "button", class: "small", hidden: true }, t("older"));
  const list = h("ol", { class: "messages" });
  const scroller = h("div", { class: "scroller" }, older, list);
  const keyboard = h("div", { class: "keyboard" });
  const error = h("p", { class: "error", role: "alert" });
  const note = h("p", { class: "note", role: "status" });
  const offline = offlineBar(username, t("botOffline"));
  const menu = h("div", { class: "keyboard commands", hidden: true });
  // CLI-74: the commands that match what the user types after "/", above the input.
  const suggestions = h("div", { class: "suggest", role: "listbox", dir: "ltr", hidden: true });
  let allCommands: Command[] = [];
  let shown: Command[] = [];
  let mark = 0;
  const menuButton = h("button", { type: "button", hidden: true, "aria-label": t("commands"), title: t("commands") }, "☰");
  const picker = h("input", { type: "file", hidden: true });
  const attach = h("button", { type: "button", "aria-label": t("attach"), title: t("attach") }, "📎");
  const input = h("textarea", { rows: "1", dir: "auto", maxlength: String(app.maxTextLength), placeholder: t("message"), "aria-label": t("message") });
  const keyToggle = h("button", { type: "button", class: "key-toggle", hidden: true, "aria-label": t("keyboardToggle"), title: t("keyboardToggle") }, "⌨");
  // CLI-223: a paper plane, like Telegram; its name is still "Send".
  const sendButton = h("button", { type: "submit", class: "primary send", "aria-label": t("send"), title: t("send") }, glyph("send"));
  const speech = app.speech && dictation(input, app.language, app.speech, error);
  const start = h("button", { type: "button", class: "primary start", hidden: true }, t("start"));
  // CLI-87: over 3 lines, the expand button in the corner of the box opens the big editor.
  const expand = h("button", { type: "button", class: "expand", hidden: true, "aria-label": t("expand"), title: t("expand") }, icon("expand"));
  const box = h("div", { class: "compose-box" }, input, expand);
  const form = h("form", { class: "row compose", hidden: true }, menuButton, attach, picker, box, keyToggle, ...(speech ? [speech.button] : []), sendButton);
  // CLI-88: the unsent text of each chat, in this browser only.
  const drafts = new Drafts(localStorage, app.user.id);
  let draftTimer = 0;
  // CLI-47: a file waits here, with the input as its caption, until Send or Cancel.
  const pending = h("div", { class: "pending", hidden: true });
  // CLI-52: the message the next send replies to, shown in a bar above the input.
  const replyBar = h("div", { class: "reply-bar", hidden: true });
  // CLI-52: Reply, Copy and Delete for one message (a right-click, a long press, or Enter on it).
  const actions = messageMenu(scroller);
  /** CLI-224: the messages whose delete is on its way. */
  const deleting = new Set<number>();
  const presses = new PressState();
  let replyTarget: Message | null = null;
  let bot: Bot | null = null;
  /** REL-13: the chat with the bot is active, also when it holds no message. */
  let active = false;
  /** CLI-25: a suspended bot shows its own error, not the offline bar (CLI-91). */
  let suspended = false;
  let waitingFile: File | null = null;
  // CLI-219. Draw can rebuild a bubble during recognition. Keep its controls and text in this chat only.
  const transcripts = new Map<number, { id: string; control: HTMLButtonElement; words: HTMLElement }>();
  /** True while the newest message is in view; then new messages and loaded pictures keep it in view. */
  let following = true;
  const toEnd = () => { scroller.scrollTop = scroller.scrollHeight; };

  /** CLI-16: Dalan's own player: play and pause, a seek bar, the time and the length. */
  function player(src: string, file: FileInfo, messageId: number): HTMLElement {
    const audio = h("audio", { src, preload: "none" });
    const length = file.duration ?? 0;
    const button = h("button", { type: "button", class: "play", "aria-label": t("play"), title: t("play") }, "▶");
    const bar = h("input", { type: "range", min: "0", max: String(length || 1), step: "0.1", value: "0", "aria-label": file.name });
    const time = h("span", { class: "time" }, clock(length));
    const known = () => (Number.isFinite(audio.duration) && audio.duration > 0 ? audio.duration : length);
    button.addEventListener("click", () => { if (audio.paused) void audio.play(); else audio.pause(); });
    audio.addEventListener("play", () => { button.textContent = "⏸"; button.setAttribute("aria-label", t("pause")); });
    const paused = () => { button.textContent = "▶"; button.setAttribute("aria-label", t("play")); };
    audio.addEventListener("pause", paused);
    audio.addEventListener("ended", () => { paused(); time.textContent = clock(known()); });
    audio.addEventListener("loadedmetadata", () => { bar.max = String(known() || 1); });
    audio.addEventListener("timeupdate", () => {
      bar.value = String(audio.currentTime);
      time.textContent = clock(audio.currentTime);
    });
    bar.addEventListener("input", () => { audio.currentTime = Number(bar.value); });
    // Time runs left to right, in Persian too, as in Telegram.
    const row = h("div", { class: `player ${file.kind}`, dir: "ltr" }, button, bar, time, audio);
    if (!speech) return row;
    let transcript = transcripts.get(messageId);
    if (!transcript || transcript.id !== file.id) {
      const words = h("p", { class: "transcript", dir: "auto" });
      const control = speech.audioButton({ url: src, size: file.size, duration: file.duration }, words);
      transcript = { id: file.id, words, control };
      transcripts.set(messageId, transcript);
    }
    row.append(transcript.control);
    return h("div", {}, row, transcript.words);
  }

  function fileElement(file: FileInfo, messageId: number): HTMLElement {
    const src = api.fileUrl(bot!.id, file.id);
    switch (fileView(file)) {
      // CLI-89: a tap opens the picture full screen.
      case "image": return h("img", { src, alt: file.name, tabindex: "0", role: "button", class: "picture",
        onload: () => { if (following) toEnd(); }, onclick: () => openPicture(t, src, file.name),
        onkeydown: (event: Event) => { if ((event as KeyboardEvent).key === "Enter") openPicture(t, src, file.name); } });
      case "html": return htmlCard(file, src);
      case "player": return player(src, file, messageId);
      case "video": return h("video", { src, controls: true, preload: "metadata", onloadedmetadata: () => { if (following) toEnd(); } });
      // CLI-170: any other file is a Download button with its name and size.
      default: return h("a", { class: "button small file", href: src, download: file.name, dir: "auto" }, `📄 ${file.name} (${size(file.size)})`);
    }
  }

  /** CLI-90: an HTML file is a card with its name, size, Open (when the viewer is on) and Download. */
  function htmlCard(file: FileInfo, src: string): HTMLElement {
    const open = h("button", { type: "button", class: "primary" }, t("open"));
    open.addEventListener("click", async () => {
      open.disabled = true;
      try {
        const link = await api.fileViewLink(bot!.id, file.id);
        openHtml(t, link.url, src, file.name);
      } catch (failure) {
        toast(t(errorText(failure)), "error");
      } finally {
        open.disabled = false;
      }
    });
    return h("div", { class: "file-card" },
      h("span", { class: "file-name", dir: "auto" }, `📄 ${file.name}`),
      h("span", { class: "note", dir: "ltr" }, size(file.size)),
      h("div", { class: "row" }, ...(app.fileView ? [open] : []), h("a", { class: "button", href: src, download: file.name }, t("download"))));
  }

  /** CLI-13: a button's colour class; none for no style. */
  const styled = (base: string, style: ButtonStyle | null | undefined) => style ? `${base} style-${style}` : base;

  // Just the controls of this draw. A list change also warms hidden reply keys.
  const faces = new Map<HTMLElement, ButtonLabel>();
  // The buttons whose own message brought the SVG. They are painted once they are in the page.
  const drawings = new Map<HTMLElement, DrawnLabel>();
  /** CLI-234: the bad SVGs of this chat, each said once. */
  const told = new Set<string>();
  function face(control: HTMLElement, label: ButtonLabel, svg?: string): HTMLElement {
    if (svg !== undefined) drawings.set(control, { text: label.text, icon_only: label.icon_only, svg });
    // Until the removal step of m406: a name with no SVG in its message may still be an uploaded icon.
    else if (label.icon && bot) {
      faces.set(control, label);
      buttonFace(control, label, app.buttonIcons.get(bot.id, label.icon));
    }
    return control;
  }

  function paint(): void {
    // Drop references to bad files that disappeared after edits or deletions.
    if (told.size) {
      const current = new Set(Array.from(drawings.values(), label => label.svg));
      for (const svg of told) if (!current.has(svg)) told.delete(svg);
    }
    paintIcons(app.svgIcons, drawings, (label, reason) => {
      if (told.has(label.svg)) return;
      told.add(label.svg);
      console.warn(`Dalan: the icon of the button "${label.text}" is not shown: ${reason}`);
    });
  }
  const unwatch = watchLook(paint);

  /** CLI-229: a redraw gives the focus back to the same button of the same message. */
  function holdFocus(): () => void {
    const old = document.activeElement;
    if (!old?.parentElement?.matches(".row.inline, .row.keys")) return () => {};
    const id = old.closest<HTMLElement>("li[data-id]")?.dataset.id;
    const buttons = () => [...(id ? itemOf(id) : keyboard)?.querySelectorAll<HTMLElement>(".row.inline > *, .row.keys > *") ?? []];
    const name = (button: Element) => button.getAttribute("aria-label") ?? (button.querySelector(".button-label") ?? button.firstChild)?.textContent;
    const place = buttons().indexOf(old as HTMLElement), text = name(old);
    return () => {
      const button = buttons()[place];
      if (button && name(button) === text) button.focus({ preventScroll: true });
    };
  }

  function warmIcons(): void {
    if (!bot) return;
    const chat = app.chats.of(bot.id);
    for (const message of chat.visible) {
      for (const row of message.inline_keyboard ?? []) {
        for (const key of row) if (key.icon && ownSvg(message, key.icon) === undefined) app.buttonIcons.get(bot.id, key.icon);
      }
    }
    for (const row of replyKeyboard(chat.messages)?.rows ?? []) {
      for (const key of row) if (key.icon && key.svg === undefined) app.buttonIcons.get(bot.id, key.icon);
    }
  }

  app.buttonIcons.changed = (id, url) => {
    if (id !== bot?.id || !element.isConnected) return;
    if (!url) warmIcons();
    for (const [control, label] of faces) {
      const icon = app.buttonIcons.get(id, label.icon!);
      if (!url || icon?.image.src.endsWith(url)) buttonFace(control, label, icon);
    }
    if (following) toEnd();
  };

  /** `index`: the button's place in the message; `waiting`: the index of the button in progress (CLI-53), or null. */
  function inlineButton(message: Message, button: InlineButton, index: number, waiting: number | null): HTMLElement {
    const action = buttonAction(button), svg = ownSvg(message, button.icon);
    // A link opens in a new tab and does not tell the bot's site where it came from. It has Telegram's ↗ mark.
    if ("open" in action) {
      return face(h("a", { class: styled("button", button.style), href: action.open, target: "_blank", rel: "noopener noreferrer", dir: "auto" },
        button.text, h("span", { class: "link-mark", "aria-hidden": "true" }, "↗")), button, svg);
    }
    // CLI-13: a switch button puts "@bot query" in the input, as Telegram does in the current chat.
    if ("fill" in action) {
      return face(h("button", { type: "button", class: styled("", button.style), dir: "auto", onclick: () => fill(action.fill) }, button.text), button, svg);
    }
    // CLI-53: while a press waits for the bot, every button of the message is locked and the pressed one moves.
    return face(h("button", {
      type: "button", class: styled(waiting === index ? "waiting" : "", button.style), dir: "auto", disabled: waiting !== null,
      "aria-busy": waiting === index ? "true" : "false", title: waiting === index ? t("pressWait") : false,
      onclick: () => void press(message, index, action.press),
    }, button.text), button, svg);
  }

  /** CLI-52: who wrote a quoted message. */
  const writer = (from: "user" | "bot") => from === "user" ? t("you") : bot?.name ?? "";

  /** CLI-52: the quote at the top of a message that replies; a click goes to the message. */
  function quote(reply: ReplyInfo): HTMLElement {
    const target = bot ? app.chats.of(bot.id).messages.find(m => m.id === reply.id) : undefined;
    const line = reply.deleted || target?.deleted ? t("deletedMessage") : quoteLine(reply);
    return h("button", { type: "button", class: "quote", dir: "auto", onclick: () => void goTo(reply.id, "replyGone") },
      h("strong", {}, writer(reply.from)), h("span", {}, line));
  }

  /** CLI-152: one tick for a saved user message, two for one the bot got, with a text for screen readers. */
  function tickMark(message: Message): HTMLElement[] {
    const count = ticks(message);
    if (count === 0) return [];
    const label = t(count === 2 ? "tickReceived" : "tickSent");
    return [h("span", { class: count === 2 ? "ticks received" : "ticks", role: "img", "aria-label": label, title: label },
      icon(count === 2 ? "received" : "sent"))];
  }

  function bubble(message: Message): HTMLElement {
    const time = stamp(message, app.language.time(message.date), { edited: t("edited"), notDelivered: t("notDelivered") });
    const waiting = presses.pending(message, Date.now());
    let index = 0;
    const item = h("li", { class: message.from, "data-id": String(message.id), "aria-busy": deleting.has(message.id) ? "true" : false },
      ...(message.reply_to ? [quote(message.reply_to)] : []),
      ...(message.file ? [fileElement(message.file, message.id)] : []),
      ...(message.text ? [h("p", { dir: "auto" }, ...formatNodes(formatTree(message.text, message.entities)))] : []),
      ...(message.inline_keyboard ?? []).map(row => h("div", { class: row.some(button => button.icon) ? "row inline with-icons" : "row inline" },
        ...row.map(button => inlineButton(message, button, index++, waiting)))),
      h("time", { datetime: message.date }, time, ...tickMark(message)));
    // CLI-52: Reply from the message's menu, a double-click, or a swipe to the left.
    item.addEventListener("contextmenu", event => {
      if ((event.target as Element).closest("a, button, input, audio, video")) return;
      event.preventDefault();
      openMenu(message, event.clientX, event.clientY);
    });
    item.addEventListener("dblclick", event => {
      if ((event.target as Element).closest("a, button, input")) return;
      window.getSelection()?.removeAllRanges();
      startReply(message);
    });
    let touch: { x: number; y: number } | null = null;
    // CLI-52: a long press opens the menu; a move first makes it a scroll or a swipe.
    let pressTimer = 0;
    const endPress = () => { window.clearTimeout(pressTimer); pressTimer = 0; };
    item.addEventListener("touchstart", event => {
      const first = event.touches[0];
      touch = event.touches.length === 1 && first ? { x: first.clientX, y: first.clientY } : null;
      endPress();
      if (!touch || !first || (event.target as Element).closest("a, button, input, audio, video")) return;
      pressTimer = window.setTimeout(() => { pressTimer = 0; touch = null; openMenu(message, first.clientX, first.clientY); }, longPressMs);
    }, { passive: true });
    item.addEventListener("touchmove", event => {
      const now = event.touches[0];
      if (!touch || !now || !pressTimer) return;
      if (!longPressKept(now.clientX - touch.x, now.clientY - touch.y)) endPress();
    }, { passive: true });
    item.addEventListener("touchcancel", endPress);
    item.addEventListener("touchend", event => {
      endPress();
      const last = event.changedTouches[0];
      if (touch && last && isReplySwipe(last.clientX - touch.x, last.clientY - touch.y)) startReply(message);
      touch = null;
    });
    return item;
  }

  /** CLI-52, CLI-224: the small menu of one message. `back`: from the keyboard, so the focus returns to the message. */
  function openMenu(message: Message, x: number, y: number, back?: () => void): void {
    actions.open([
      { label: t("reply"), run: () => startReply(message) },
      ...(message.text ? [{ label: t("copy"), run: () => void navigator.clipboard.writeText(message.text)
        .then(() => toast(t("copied")), () => toast(t("failed"), "error")) }] : []),
      { label: t("delete"), glyph: "trash", danger: true, disabled: deleting.has(message.id), run: () => void deleteMessage(message.id) },
    ], x, y, back);
  }

  const itemOf = (id: number | string) => list.querySelector<HTMLElement>(`li[data-id="${id}"]`);

  // CLI-224: with a keyboard the message list is one Tab stop (the newest message). The arrows walk, Enter opens the menu.
  list.addEventListener("keydown", event => {
    const item = event.target;
    if (!(item instanceof HTMLLIElement) || !item.dataset.id) return;
    const step = event.key === "ArrowUp" ? item.previousElementSibling : event.key === "ArrowDown" ? item.nextElementSibling : null;
    if (step instanceof HTMLElement && item.matches(":focus-visible")) {
      event.preventDefault();
      step.focus();
    } else if (event.key === "Enter" || event.key === "ContextMenu" || (event.key === "F10" && event.shiftKey)) {
      const id = Number(item.dataset.id);
      const message = bot && app.chats.of(bot.id).visible.find(each => each.id === id);
      if (!message) return;
      event.preventDefault();
      const box = item.getBoundingClientRect();
      openMenu(message, box.left, box.bottom, () => itemOf(id)?.focus());
    }
  });

  /** CLI-224: asks, then deletes one message for the user and the bot. It leaves the screen only when the server says so. */
  async function deleteMessage(id: number): Promise<void> {
    if (!bot || deleting.has(id) || !await ask(t, t("deleteMessageConfirm"), "deleteMessage", true)) return;
    deleting.add(id);
    draw();
    try {
      app.chats.receive(bot.id, await api.deleteMessage(bot.id, id));
      toast(t("messageDeleted"));
    } catch (failure) {
      if (failure instanceof ApiError && failure.code === "message_not_found") {
        app.chats.remove(bot.id, id);
        toast(t("messageDeleted"));
      } else toast(t(errorText(failure)), "error");
    } finally {
      deleting.delete(id);
      draw();
    }
  }

  /** CLI-52: the next message replies to this one. */
  function startReply(message: Message): void {
    if (message.deleted || form.hidden) return;
    replyTarget = message;
    const reply: ReplyInfo = { id: message.id, from: message.from, text: message.text, ...(message.file ? { file: message.file } : {}) };
    replyBar.replaceChildren(
      h("span", { class: "reply-mark", "aria-hidden": "true" }, "↩"),
      h("button", { type: "button", class: "quote", dir: "auto", onclick: () => void goTo(message.id, "replyGone") },
        h("strong", {}, writer(message.from)), h("span", {}, quoteLine(reply))),
      h("button", { type: "button", class: "close", "aria-label": t("cancelReply"), title: t("cancelReply"), onclick: cancelReply }, "✕"));
    replyBar.hidden = false;
    input.focus();
  }

  function cancelReply(): void {
    replyTarget = null;
    replyBar.hidden = true;
    replyBar.replaceChildren();
  }

  /** CLI-13: a switch button's text goes in the input. */
  function fill(query: string): void {
    if (!bot || form.hidden) return;
    input.value = fillText(bot.username, query);
    input.focus();
    input.setSelectionRange(input.value.length, input.value.length);
  }

  /** CLI-07: the reply keyboard under the input, each row as the bot sent it. */
  function drawKeyboard(messages: Message[]): void {
    const current = replyKeyboard(messages);
    const shown = keys.visible(current);
    keyToggle.hidden = !keys.hasToggle(current);
    keyToggle.setAttribute("aria-pressed", String(shown));
    keyboard.classList.toggle("fixed", !!current && !current.resize);
    keyboard.replaceChildren(...(current && shown ? current.rows.map(row =>
      h("div", { class: "row keys" }, ...row.map(button => face(h("button", {
        type: "button", class: styled("", button.style), dir: "auto", onclick: () => {
          keys.tapped(current);
          void send(button.text);
        },
      }, button.text), button, button.svg)))) : []));
  }

  function draw(keepPlace = false): void {
    if (!bot) return;
    const chat = app.chats.of(bot.id);
    const messages = chat.visible;
    const heightBefore = scroller.scrollHeight;

    pinBar.hidden = !chat.pinned;
    pinBar.textContent = chat.pinned ? `📌 ${chat.pinned.text || chat.pinned.file?.name || ""}` : "";
    faces.clear();
    drawings.clear();
    const giveFocus = holdFocus();
    const shown = matchingMessages(messages, query);
    const focused = document.activeElement?.parentElement === list ? document.activeElement as HTMLElement : null;
    const place = focused ? [...list.children].indexOf(focused) : -1;
    list.replaceChildren(...(shown.length === 0 && query.trim() !== "" ? [h("li", { class: "note" }, t("noMatches"))] : shown.map(bubble)));
    if (!coarsePointer()) shown.forEach((_, i) => { (list.children[i] as HTMLElement).tabIndex = i === shown.length - 1 ? 0 : -1; });
    // The new copy of the focused message, or the one that took the place of a deleted one.
    if (focused) (itemOf(focused.dataset.id!) ?? list.children[Math.min(place, list.children.length - 1)] as HTMLElement | undefined)?.focus({ preventScroll: true });
    if (transcripts.size) {
      const kept = new Set(messages.map(m => m.id));
      for (const id of transcripts.keys()) if (!kept.has(id)) transcripts.delete(id);
      speech?.refresh();
    }
    older.hidden = chat.reachedStart || messages.length === 0;
    // CLI-07: with the deleted stubs, which may still carry the keyboard.
    drawKeyboard(chat.messages);
    if (query || !keyboard.childElementCount) warmIcons();
    paint();
    giveFocus();

    // CLI-52: nobody replies to a deleted message.
    if (replyTarget && !messages.some(message => message.id === replyTarget?.id)) cancelReply();

    // CLI-225: an active chat with no message (cleared, or all swept) keeps its message box.
    const started = active || chat.messages.length > 0;
    start.hidden = started;
    form.hidden = !started;

    // Older messages were added on top: stay at the same message. Otherwise follow the newest one.
    if (keepPlace) scroller.scrollTop += scroller.scrollHeight - heightBefore;
    else if (following) toEnd();
    markRead();
  }

  /** CLI-18: tells the server how far the user has read, while the page is visible. */
  function markRead(): void {
    const newest = bot ? app.chats.of(bot.id).messages.at(-1)?.id : undefined;
    if (newest === undefined) return;
    const id = read.next(newest, document.visibilityState === "visible");
    if (id !== null) void api.read(bot!.id, id).catch(() => {});
  }

  /** CLI-225: false when the chat holds no message, here or in older pages. */
  function clearable(): boolean {
    const chat = app.chats.of(bot!.id);
    return chat.visible.length > 0 || (chat.messages.length > 0 && !chat.reachedStart);
  }

  /** CLI-225: the newest message of now is the last one to go; one that comes while the question is open stays. */
  async function askClear(): Promise<number | null> {
    const upTo = app.chats.of(bot!.id).messages.at(-1)?.id;
    if (upTo === undefined) return null;
    return await ask(t, t("clearMessagesConfirm").replace("{name}", () => bot!.name), "clearMessages", true) ? upTo : null;
  }

  /** CLI-225: removes the messages for the user and the bot; the chat, its keyboard and the draft stay. Gives the words of an error. */
  async function clearMessages(upTo: number): Promise<string | null> {
    try {
      app.chats.receive(bot!.id, await api.clearMessages(bot!.id, upTo));
      draw();
      toast(t("messagesCleared"));
      return null;
    } catch (failure) {
      const words = t(errorText(failure));
      toast(words, "error");
      return words;
    }
  }

  /** CLI-115: the bot's details over the chat; closed by a new screen too. */
  function showInfo(): void {
    if (!bot) return;
    const dialog = botInfo({
      t, name: bot.name, username: bot.username, iconUrl: botIconUrl(bot.id, bot.icon_version), status: header.status.textContent ?? "",
      link: botLink(location.origin, bot.username), qrUrl: `/api/bots/${bot.id}/qr`,
      copy: text => navigator.clipboard.writeText(text),
      share: navigator.share ? data => navigator.share(data) : null,
      toast,
      clear: { ready: clearable(), ask: askClear, run: clearMessages },
    });
    const untrack = track(() => dialog.close());
    dialog.addEventListener("close", untrack);
    document.body.append(dialog);
    dialog.showModal();
  }

  /** CLI-19: "online" or "last seen ..."; CLI-91: the offline bar. A failed call leaves both as they were. */
  async function refreshStatus(): Promise<void> {
    if (!bot) return;
    try {
      const status = await api.status(bot.id);
      if (!element.isConnected) return;
      if (status.button_icons_version !== undefined) void app.buttonIcons.refresh(bot.id, status.button_icons_version);
      const seen = app.language.seen(status, new Date());
      header.status.textContent = seen;
      header.showStatus(status);
      offline.update(status, suspended);
    } catch (failure) {
      if (element.isConnected && failure instanceof ApiError && [401, 403, 404].includes(failure.status)) {
        app.openedBots.delete(username);
        if (failure.status === 401) {
          void app.buttonIcons.clear();
          app.svgIcons.clear();
        } else app.buttonIcons.forget(bot.id);
      }
      // The next round tries again.
    }
  }

  // Both stop once this screen is gone.
  const statusTimer = window.setInterval(() => {
    if (element.isConnected) void refreshStatus();
    else window.clearInterval(statusTimer);
  }, app.statusRefreshSeconds * 1000);
  const onVisible = () => {
    if (element.isConnected) markRead();
    else document.removeEventListener("visibilitychange", onVisible);
  };
  document.addEventListener("visibilitychange", onVisible);

  /** Runs a call to the server, shows its error, and draws the answer. A sent message ends the reply (CLI-52). */
  async function run(work: () => Promise<Message | void>): Promise<void> {
    if (!bot) return;
    error.textContent = note.textContent = "";
    speech?.cancelDraft();
    speech?.block(true);
    sendButton.disabled = attach.disabled = true;
    try {
      const message = await work();
      if (message) {
        app.chats.receive(bot.id, message);
        rememberChat(app.user.id, username, bot.id);
        clearBox();
        // Only the reply that was sent ends; one the user picked while it was on its way stays.
        if (message.reply_to && message.reply_to.id === replyTarget?.id) cancelReply();
        following = true;
        draw();
      }
    } catch (failure) {
      error.textContent = t(errorText(failure));
    } finally {
      sendButton.disabled = attach.disabled = false;
      speech?.block(false);
      drawSuggest();
    }
  }

  /** CLI-52: the id the next send replies to, if any. */
  const replyId = () => replyTarget?.id;
  /** CLI-86 and CLI-87: fits the box to its text and shows the expand button over 3 lines. */
  function resize(): void {
    if (input.parentElement === box) expand.hidden = !expandShown(grow(input));
  }
  /** CLI-86 and CLI-88: after a send the box is empty, one row high, and the chat has no draft. */
  function clearBox(): void {
    input.value = "";
    window.clearTimeout(draftTimer);
    if (bot) drafts.remove(bot.id);
    resize();
  }
  /** CLI-74: draws the list for the input now; it closes when nothing matches. */
  function drawSuggest(keepMark = false): void {
    shown = suggest(allCommands, input.value);
    mark = keepMark ? Math.min(mark, shown.length - 1) : 0;
    suggestions.hidden = shown.length === 0;
    suggestions.replaceChildren(...shown.map((c, i) => h("button", {
      type: "button", role: "option", class: i === mark ? "marked" : "", "aria-selected": String(i === mark),
      onmousedown: (event: Event) => event.preventDefault(),
      onclick: () => { clearBox(); drawSuggest(); void send(commandMessage(c.command)); },
    }, h("b", {}, `/${c.command}`), h("span", { dir: "auto" }, c.description))));
    suggestions.children[mark]?.scrollIntoView?.({ block: "nearest" });
  }
  const send = (text: string) => {
    const replyTo = replyId();
    return text.trim() === "" ? Promise.resolve() : run(() => api.send(bot!.id, text, replyTo));
  };

  /** CLI-53: the press waits, with the buttons of its message locked, until the bot answers, changes the message, or the time is over. */
  async function press(message: Message, index: number, data: string): Promise<void> {
    if (!bot || presses.pending(message, Date.now()) !== null) return;
    error.textContent = note.textContent = "";
    const token = presses.start(message, index, Date.now(), app.pressWaitSeconds);
    draw();
    window.setTimeout(() => { if (element.isConnected) draw(); }, app.pressWaitSeconds * 1000 + 50);
    try {
      // A fast bot may have answered before this call came back: then the wait ends here.
      if (presses.sent(message.id, token, (await api.press(bot.id, message.id, data)).id)) draw();
    } catch (failure) {
      presses.end(message.id, token);
      error.textContent = t(errorText(failure));
      draw();
    }
  }

  /** CLI-14 and CLI-52: goes to a message, loading older pages when it is not here yet. */
  async function goTo(id: number, gone: "pinnedGone" | "replyGone"): Promise<void> {
    if (!bot) return;
    header.clearSearch();
    error.textContent = note.textContent = "";
    try {
      const found = await app.chats.find(bot.id, id);
      draw(true);
      const item = found ? list.querySelector<HTMLElement>(`li[data-id="${id}"]`) : null;
      if (!item) {
        note.textContent = t(gone);
        return;
      }
      following = false;
      item.scrollIntoView({ block: "center", behavior: "smooth" });
      item.classList.add("flash");
      window.setTimeout(() => item.classList.remove("flash"), 1200);
    } catch (failure) {
      error.textContent = t(errorText(failure));
    }
  }

  // CLI-16 and CLI-47: one card for 📎, paste and drop. A file over the limit is not taken.
  function attachFile(file: File | null): void {
    if (!file || !bot) return;
    if (!fitsSize(file.size, app.maxFileSizeMb)) {
      error.textContent = t("fileTooBig");
      return;
    }
    error.textContent = "";
    if (waitingFile) dropFile();
    waitingFile = file;
    const audio = file.type.startsWith("audio/") || /\.(ogg|opus|mp3|wav|m4a|webm)$/i.test(file.name);
    const convert = audio && speech ? speech.audioButton(file) : null;
    const preview = file.type.startsWith("image/")
      ? h("img", { src: URL.createObjectURL(file), alt: file.name })
      : h("span", { class: "file-name", dir: "auto" }, `📄 ${file.name} (${size(file.size)})`);
    pending.replaceChildren(preview, h("span", { class: "note" }, t("caption")), ...(convert ? [convert] : []),
      h("button", { type: "button", class: "small", onclick: dropFile }, t("cancel")));
    pending.hidden = false;
    input.placeholder = t("caption");
    input.focus();
  }

  function dropFile(): void {
    speech?.cancelWithin(pending);
    const image = pending.querySelector("img");
    if (image) URL.revokeObjectURL(image.src);
    waitingFile = null;
    pending.hidden = true;
    pending.replaceChildren();
    input.placeholder = t("message");
  }

  function submit(): void {
    const file = waitingFile;
    if (file) {
      const caption = input.value;
      const replyTo = replyId();
      dropFile();
      void run(() => api.sendFile(bot!.id, file, caption, replyTo));
    } else void send(input.value);
  }

  scroller.addEventListener("scroll", () => {
    following = scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < 80;
  });
  form.addEventListener("submit", event => {
    event.preventDefault();
    submit();
  });
  input.addEventListener("keydown", event => {
    if (!suggestions.hidden && !event.isComposing) {
      const step = event.key === "ArrowDown" ? 1 : event.key === "ArrowUp" ? -1 : 0;
      if (step) {
        event.preventDefault();
        mark = (mark + step + shown.length) % shown.length;
        drawSuggest(true);
        return;
      }
      if (event.key === "Escape") { event.preventDefault(); suggestions.hidden = true; return; }
      if (event.key === "Tab" && !event.shiftKey) {
        event.preventDefault();
        input.value = `${commandMessage(shown[mark]!.command)} `;
        drawSuggest();
        return;
      }
      if (event.key === "Enter" && !event.shiftKey) {
        event.preventDefault();
        const chosen = shown[mark];
        clearBox();
        drawSuggest();
        void send(commandMessage(chosen!.command));
        return;
      }
    }
    // CLI-85: a fine pointer sends on Enter; a coarse one adds a line. Shift+Enter keeps the browser's own new line.
    const action = enterAction(pressOf(event));
    if (action === "send") {
      event.preventDefault();
      submit();
    } else if (action === "newline" && !event.shiftKey) {
      event.preventDefault();
      insertText(input, "\n");
    }
    // CLI-52: Esc drops the reply.
    if (event.key === "Escape" && replyTarget) {
      event.preventDefault();
      cancelReply();
    }
  });
  input.addEventListener("input", () => {
    drawSuggest();
    resize();
    // CLI-88: kept after a short quiet, not at every key.
    window.clearTimeout(draftTimer);
    const botId = bot?.id;
    // Not after the chat is gone: a logout in those 300 ms has already removed every draft.
    if (botId !== undefined) draftTimer = window.setTimeout(() => { if (element.isConnected) drafts.save(botId, input.value); }, 300);
  });
  expand.addEventListener("click", () => openEditor(t, input, submit));
  // CLI-47: a pasted file goes to the card; pasted text stays text.
  input.addEventListener("paste", event => {
    const file = firstFile(event.clipboardData?.files ?? [], (f, name) => new File([f], name, { type: f.type }));
    if (!file) return;
    event.preventDefault();
    attachFile(file);
  });
  start.addEventListener("click", () => void send("/start"));
  // CLI-14: the bar takes the user to the pinned message, loading older pages when it is not here yet.
  pinBar.addEventListener("click", () => {
    const pinned = bot ? app.chats.of(bot.id).pinned : null;
    if (pinned) void goTo(pinned.id, "pinnedGone");
  });
  menuButton.addEventListener("click", () => { menu.hidden = !menu.hidden; });
  keyToggle.addEventListener("click", () => {
    const current = bot ? replyKeyboard(app.chats.of(bot.id).messages) : null;
    if (current) keys.toggle(current);
    draw();
  });
  attach.addEventListener("click", () => picker.click());
  picker.addEventListener("change", () => {
    const file = picker.files?.[0] ?? null;
    picker.value = "";
    attachFile(file);
  });
  older.addEventListener("click", async () => {
    if (!bot) return;
    try {
      await app.chats.loadOlder(bot.id);
      draw(true);
    } catch (failure) {
      error.textContent = t(errorText(failure));
    }
  });

  // CLI-188: the code of a passkey check that came back to this chat; out of the address at once.
  const passkeyCode = takeCode();

  /** CLI-188: a locked bot (REL-70): its name and icon, and one card that goes to the passkey check. */
  function showLocked(locked: { id: number; name: string; icon_version: number }): void {
    header.showBot(locked.name, botIconUrl(locked.id, locked.icon_version));
    document.title = locked.name;
    const confirm = h("button", { type: "button", class: "primary", onclick: () => {
      confirm.disabled = true;
      goCheck(locked.id, "chat", app.language.current).catch(failure => {
        confirm.disabled = false;
        toast(t(errorText(failure)), "error");
      });
    } }, t("passkeyCheckButton"));
    header.element.parentElement?.replaceChildren(header.element,
      h("section", { class: "card column chat-locked" }, h("p", {}, t("passkeyLocked")), h("div", { class: "row" }, confirm)));
  }

  (async () => {
    try {
      const found = await api.findBot(username).catch(failure => {
        const previous = app.openedBots.get(username);
        if (previous && !navigator.onLine && failure instanceof TypeError) return previous;
        if (failure instanceof ApiError && [401, 403, 404].includes(failure.status)) {
          app.openedBots.delete(username);
          if (previous) app.buttonIcons.forget(previous.id);
        }
        if (failure instanceof ApiError && failure.code === "bot_not_found") rememberChat(app.user.id, username);
        throw failure;
      });
      if (!header.element.isConnected) return;
      if (found.passkey_required) {
        app.openedBots.delete(username);
        app.buttonIcons.forget(found.id);
        rememberChat(app.user.id, username);
        if (passkeyCode) {
          // REL-70: the check opened this browser; a fresh load starts the live stream with it.
          try {
            await api.unlockBot(found.id, passkeyCode);
            location.replace(location.pathname);
            return;
          } catch (failure) {
            toast(t(errorText(failure)), "error");
          }
        }
        return showLocked(found);
      }
      bot = found;
      active = found.started;
      header.showBot(bot.name, botIconUrl(bot.id, bot.icon_version));
      // CLI-153: the bot's builder gets a console link: its linked site, else their console (a passkey site, CLI-164).
      const openIn = (url: string | null) => header.showConsole(url && consoleOpenUrl(url, app.language.current));
      openIn(found.console_url ?? null);
      if (!found.console_url) void Promise.all([api.builderBots().catch(() => null), api.mySites().catch(() => null)]).then(([own, mine]) => {
        openIn(consoleAddress(null, username, own, consoleSiteOf(mine)?.url ?? null));
      });
      // CLI-55: "Add to Home Screen" names the shortcut from the title.
      document.title = bot.name;
      // CLI-25: say it at once, before the user writes.
      suspended = found.suspended;
      if (suspended) {
        error.textContent = t("botSuspended");
        app.buttonIcons.forget(bot.id);
      }
      void app.buttonIcons.refresh(bot.id);
      void refreshStatus();
      // CLI-88: the text this chat had when the user left it.
      // What the user typed while the chat was loading wins.
      if (input.value === "") input.value = drafts.load(bot.id);
      await app.chats.open(bot.id);
      if (!header.element.isConnected) return;
      if (navigator.onLine) app.openedBots.set(username, found);
      rememberChat(app.user.id, username, active || app.chats.of(bot.id).messages.length ? bot.id : undefined);
      draw();
      resize();
      // CLI-15: the menu shows only when the bot has commands.
      if (!navigator.onLine) return;
      const commands = await api.commands(bot.id);
      menu.replaceChildren(...commands.map(c => h("button", { type: "button", dir: "auto", onclick: () => {
        menu.hidden = true;
        void send(commandMessage(c.command));
      } }, `/${c.command} · ${c.description}`)));
      menuButton.hidden = commands.length === 0;
      allCommands = commands;
    } catch (failure) {
      // CLI-173: no bot with this name is the not-found page, not a red line under an empty chat.
      if (failure instanceof ApiError && failure.code === "bot_not_found") header.element.parentElement?.replaceChildren(header.element, notFoundSection(t, app.go, "botNotFound"));
      else error.textContent = t(errorText(failure));
    }
  })();

  // CLI-07: the reply keyboard sits under the input, where a phone keyboard would be.
  const element = h("main", { class: "chat" },
    header.element,
    pinBar,
    scroller,
    error,
    note,
    offline.element,
    menu,
    suggestions,
    pending,
    replyBar,
    start,
    form,
    keyboard,
    actions.element);

  // CLI-47: a file dropped anywhere on the chat.
  element.addEventListener("dragover", event => {
    if (event.dataTransfer?.types.includes("Files")) event.preventDefault();
  });
  element.addEventListener("drop", event => {
    const file = firstFile(event.dataTransfer?.files ?? [], (f, name) => new File([f], name, { type: f.type }));
    if (!file) return;
    event.preventDefault();
    attachFile(file);
  });

  function saveDraft(): void {
    if (bot && element.isConnected) drafts.save(bot.id, input.value);
  }
  window.addEventListener("pagehide", saveDraft);
  return {
    element,
    dispose(reason) {
      app.buttonIcons.changed = undefined;
      unwatch();
      window.clearInterval(statusTimer);
      window.removeEventListener("pagehide", saveDraft);
      window.clearTimeout(draftTimer);
      if (reason === "navigate") saveDraft();
      speech?.dispose();
    },
    onMessage: (botId, message) => {
      if (botId !== bot?.id) return;
      // CLI-151: the bot's answer ends its "typing" at once.
      if (message?.from === "bot") {
        botAction.clear();
        showAction();
      }
      draw();
    },
    onAction(botId, action, seconds) {
      if (botId !== bot?.id) return;
      botAction.set(action, seconds, Date.now());
      showAction();
      window.clearTimeout(actionTimer);
      actionTimer = window.setTimeout(showAction, seconds * 1000 + 50);
    },
    // CLI-13 and CLI-53: the bot's answer to a press ends its wait, and its text is shown.
    onAnswer(botId, answer) {
      if (botId !== bot?.id) return;
      if (presses.answered(answer.callback_id)) draw();
      if (!answer.text) return;
      if (answer.show_alert) void tell(t, answer.text);
      else note.textContent = answer.text;
    },
  };
}

/** A file size for people: KB below one MB, MB above. */
function size(bytes: number): string {
  return bytes < 1024 * 1024 ? `${Math.ceil(bytes / 1024)} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}
