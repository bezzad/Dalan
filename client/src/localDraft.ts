// CLI-221. The draft index is cleared by Drafts.clearAll. It grants no server access.
import type { App, Screen } from "./app.ts";
import { Drafts, enterAction, grow, pressOf } from "./compose.ts";
import { dictation } from "./dictation.ts";
import { h } from "./dom.ts";
import { initial } from "./pages.ts";
import type { Language } from "./i18n.ts";

const indexKey = "dalan.draft.chats";
interface Index {
  user: number;
  chats: Record<string, number>;
  last?: string;
  maxTextLength: number;
  speech: App["speech"];
}

function read(): Index | null {
  try { return JSON.parse(localStorage.getItem(indexKey) ?? "null"); }
  catch { return null; }
}

function keep(index: Index) {
  try { localStorage.setItem(indexKey, JSON.stringify(index)); }
  catch { /* Storage is optional. */ }
}

export function draftSettings(app: App) {
  const saved = read();
  const user = app.user.id;
  const previous = saved?.user === user ? saved : { user, chats: {} };
  keep({ ...previous, maxTextLength: app.maxTextLength, speech: app.speech });
}

export function rememberChat(user: number, username: string, id?: number) {
  const index = read();
  if (!index || index.user !== user) return;
  const path = "/@" + username.toLowerCase();
  if (id !== undefined) {
    index.chats[path] = id;
    index.last = path;
  } else {
    delete index.chats[path];
    if (index.last === path) index.last = Object.keys(index.chats).at(-1);
  }
  keep(index);
}

// Only a local editor. The normal chat loads after the server checks the session again.
export function localDraft(language: Language, installed: boolean): Screen | null {
  const index = read();
  if (!index?.speech) return null;
  const path = installed && location.pathname === "/" ? index.last : location.pathname.toLowerCase();
  if (!path || !/^\/@[a-z0-9_]+$/.test(path)) return null;
  const id = index.chats[path];
  if (!id) return null;
  if (location.pathname === "/") history.replaceState(null, "", path);
  const t = language.t.bind(language);
  const drafts = new Drafts(localStorage, index.user);
  const error = h("p", { class: "error", role: "alert" });
  const input = h("textarea", { rows: "1", dir: "auto", maxlength: String(index.maxTextLength),
    placeholder: t("message"), "aria-label": t("message") });
  input.value = drafts.load(id);
  const speech = dictation(input, language, index.speech, error);
  const form = h("form", { class: "row compose", onsubmit: e => e.preventDefault() },
    h("div", { class: "compose-box" }, input), speech.button);
  const element = h("main", { class: "chat" },
    h("header", { class: "bot" }, h("h1", { class: "who row" },
      h("span", { class: "face lit" }, h("span", { class: "avatar", "aria-hidden": "true" }, initial(path.slice(2)))),
      h("bdi", { class: "name", dir: "ltr" }, path.slice(1)))),
    h("div", { class: "scroller" }), error, form);
  input.addEventListener("keydown", event => {
    if (enterAction(pressOf(event)) === "send") event.preventDefault();
  });
  input.addEventListener("input", () => {
    grow(input);
    drafts.save(id, input.value);
  });
  requestAnimationFrame(() => grow(input));
  const changed = (event: StorageEvent) => {
    if ((!event.key || event.key === indexKey) && read()?.user !== index.user) location.reload();
  };
  window.addEventListener("storage", changed);
  return { element, dispose() {
    window.removeEventListener("storage", changed);
    speech.dispose();
  } };
}
