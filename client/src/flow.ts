// CLI-111: the setup flow of the bot and site guides (after ngrok's "get started", its principles only): every step is on
// the page at once, numbered on one line down the start side. A picker of devices or libraries, one-line commands with
// Copy (a secret hidden until the eye is pressed), a live "waiting" box and a live traffic table.
import type { SiteRequest, TrafficPage, TrafficQuery } from "./api.ts";
import { dataTable } from "./table.ts";
import { h } from "./dom.ts";
import type { TextKey } from "./i18n.ts";
import { glyph, type GlyphName } from "./icon.ts";
import { masked } from "./setupFlow.ts";
import { toast } from "./toast.ts";

type T = (key: TextKey) => string;

export interface FlowStep { title: string; body: (Node | string)[] }

/** What the person last pressed or typed in in each flow page, so a redraw keeps its place (keepPlace). */
const touched = new WeakMap<HTMLElement, EventTarget | null>();
const parts = ".mode-switch, .flow-step";

/**
 * CLI-147: redraws a flow page without moving it under the person (owner, 2026-12-01: a press must never scroll the
 * page somewhere else). The part they pressed in (the switch or a step) stays at the same place on the screen, and the
 * focus goes back to the same control when it is drawn again. Safari does not focus a pressed button, so the last
 * pressed element is kept here too.
 */
export function keepPlace(element: HTMLElement, redraw: () => void): void {
  if (!touched.has(element)) {
    touched.set(element, null);
    for (const kind of ["pointerdown", "click", "focusin", "input"]) element.addEventListener(kind, event => touched.set(element, event.target), true);
  }
  const last = touched.get(element);
  const from = last instanceof Element && element.contains(last) ? last : null;
  const anchor = from?.closest(parts) ?? null;
  const index = anchor ? [...element.querySelectorAll(parts)].indexOf(anchor) : -1;
  const top = anchor?.getBoundingClientRect().top ?? 0;
  const key = from?.closest<HTMLElement>("[data-key]")?.dataset["key"] ?? null;
  const focused = document.activeElement instanceof HTMLElement && element.contains(document.activeElement);
  redraw();
  if (index < 0) return;
  const now = element.querySelectorAll<HTMLElement>(parts)[index];
  if (!now) return;
  const moved = now.getBoundingClientRect().top - top;
  if (Math.abs(moved) >= 1) window.scrollBy({ top: moved, behavior: "instant" });
  if (!focused || !key || (document.activeElement instanceof HTMLElement && element.contains(document.activeElement))) return;
  const again = [...now.querySelectorAll<HTMLElement>("[data-key]")].find(each => each.dataset["key"] === key);
  again?.focus({ preventScroll: true });
}

/** The steps, numbered, one under another, joined by a line. */
export function flow(steps: FlowStep[], n: (value: number) => string): HTMLOListElement {
  return h("ol", { class: "flow" }, ...steps.map((step, i) => h("li", { class: "flow-step" },
    h("span", { class: "flow-num", "aria-hidden": "true" }, n(i + 1)),
    h("div", { class: "flow-body" }, h("h3", {}, step.title), ...step.body))));
}

/** CLI-162: what a step needs first, above its action, or what to expect, after it: a glyph, a bold word and the sentence. */
export function stepNote(kind: "needs" | "result", label: string, text: (Node | string)[]): HTMLElement {
  return h("p", { class: `step-note step-${kind}` }, glyph(kind === "needs" ? "list" : "tick"), h("span", {}, h("strong", {}, `${label}:`), " ", ...text));
}

/** CLI-162: a part of a step with its picture (`deviceFrame`): beside the text on a computer, under it on a phone. */
export function besidePicture(picture: HTMLElement, ...body: (Node | string)[]): HTMLElement {
  return h("div", { class: "flow-beside" }, h("div", { class: "flow-text" }, ...body), picture);
}

export interface PickItem<Id extends string> { id: Id; name: string; glyph?: GlyphName }

/** A list of choices in groups; the chosen one has a tick. Each press calls `pick`. */
export function picker<Id extends string>(label: string, groups: { title?: string; items: PickItem<Id>[] }[], chosen: Id,
  pick: (id: Id) => void): HTMLElement {
  const element = h("div", { class: "picker", role: "radiogroup", "aria-label": label });
  const draw = (current: Id) => element.replaceChildren(...groups.map(group => h("div", { class: "picker-group" },
    ...(group.title ? [h("span", { class: "picker-title" }, h("bdi", {}, group.title))] : []),
    ...group.items.map(item => h("button", {
      type: "button", role: "radio", "aria-checked": String(item.id === current), class: "pick", "data-key": `pick-${item.id}`,
      onclick: () => {
        draw(item.id);
        pick(item.id);
      },
    }, ...(item.glyph ? [glyph(item.glyph)] : []), h("span", { dir: "ltr" }, item.name), ...(item.id === current ? [glyph("tick")] : []))))));
  draw(chosen);
  return element;
}

/** One command on a line with Copy beside it. With `secret`, the secret shows as dots until the eye is pressed. */
export function command(code: string, t: T, secret = ""): HTMLElement {
  let shown = secret === "";
  const text = h("code", { dir: "ltr" });
  const eye = h("button", { type: "button", class: "eye" });
  const draw = () => {
    text.textContent = shown ? code : masked(code, secret);
    eye.replaceChildren(glyph(shown ? "eyeOff" : "eye"));
    eye.setAttribute("aria-label", t(shown ? "hideSecret" : "showSecret"));
    eye.title = t(shown ? "hideSecret" : "showSecret");
  };
  eye.addEventListener("click", () => {
    shown = !shown;
    draw();
  });
  draw();
  return h("div", { class: "command-line" },
    h("div", { class: "line" }, h("pre", { dir: "ltr" }, text), ...(secret ? [eye] : [])),
    h("button", {
      type: "button", class: "copy-out", onclick: async () => {
        await navigator.clipboard.writeText(code);
        toast(t("copied"));
      },
    }, glyph("copy"), h("span", {}, t("copy"))));
}

/**
 * A longer piece of code (a sample program): the dark block with Copy inside. With `secret` (CLI-148), the secret shows
 * as dots until the eye beside Copy is pressed; Copy always takes the real one.
 */
export function codeBox(code: string, t: T, secret = ""): HTMLElement {
  let shown = secret === "";
  const text = h("code", {});
  const eye = h("button", { type: "button", class: "eye" });
  const draw = () => {
    text.textContent = shown ? code : masked(code, secret);
    eye.replaceChildren(glyph(shown ? "eyeOff" : "eye"));
    eye.setAttribute("aria-label", t(shown ? "hideSecret" : "showSecret"));
    eye.title = t(shown ? "hideSecret" : "showSecret");
  };
  eye.addEventListener("click", () => {
    shown = !shown;
    draw();
  });
  draw();
  return h("div", { class: "code" }, h("pre", { dir: "ltr" }, text),
    h("div", { class: "code-tools" }, ...(secret ? [eye] : []),
      h("button", { type: "button", class: "copy", onclick: async () => {
        await navigator.clipboard.writeText(code);
        toast(t("copied"));
      } }, t("copy"))));
}

/** CLI-149: a ready prompt for an AI assistant: plain text in the reading direction of its language, with Copy. */
export function promptBox(text: string, t: T): HTMLElement {
  return h("div", { class: "code prompt" }, h("pre", { dir: "auto" }, text),
    h("div", { class: "code-tools" }, h("button", { type: "button", class: "copy", onclick: async () => {
      await navigator.clipboard.writeText(text);
      toast(t("copied"));
    } }, t("copy"))));
}

export type FlowMode = "steps" | "ai";

/** CLI-149: the switch above a guide's steps: "Step by step" or "With AI". */
export function modeSwitch(t: T, mode: FlowMode, pick: (mode: FlowMode) => void): HTMLElement {
  const items: { id: FlowMode; text: TextKey; icon: GlyphName }[] = [
    { id: "steps", text: "stepByStep", icon: "list" },
    { id: "ai", text: "withAi", icon: "sparkle" },
  ];
  return h("div", { class: "mode-switch", role: "radiogroup", "aria-label": t("guideMode") }, ...items.map(item =>
    h("button", {
      type: "button", role: "radio", class: `mode-${item.id}`, "aria-checked": String(item.id === mode), "data-key": `mode-${item.id}`,
      onclick: () => { if (item.id !== mode) pick(item.id); },
    }, glyph(item.icon), h("span", {}, t(item.text)))));
}

/** CLI-147: one row of the list: the bot's icon or the site's globe with its light, the name and a second line. */
export interface Choice { id: string; name: string; note: string; face: HTMLElement }

/**
 * CLI-147: the builder's bots or sites as one list, then "New …" as the last row. `chosen` is an id, "new", or null
 * when nothing is chosen yet. Each press calls `pick`.
 */
export function chooser(label: string, items: Choice[], newText: string, chosen: string | null, pick: (id: string) => void): HTMLElement {
  const row = (id: string, ...parts: Node[]) => h("button", {
    type: "button", role: "radio", class: id === "new" ? "choice new" : "choice", "aria-checked": String(id === chosen), "data-key": `choice-${id}`,
    onclick: () => { if (id !== chosen) pick(id); },
  }, ...parts, ...(id === chosen ? [glyph("tick")] : []));
  return h("div", { class: "chooser", role: "radiogroup", "aria-label": label },
    ...items.map(item => row(item.id, item.face,
      h("span", { class: "who" }, h("strong", { dir: "auto" }, item.name), h("span", { class: "note", dir: "ltr" }, item.note)))),
    row("new", h("span", { class: "plus" }, glyph("plus")), h("span", { class: "who" }, h("strong", {}, newText))));
}

/**
 * CLI-174 (docs/UI.md "Note and status boxes"): the inside of a status box: the sentence first, then its one action as a
 * small button of its own, never inside the sentence. At the end side on a computer, under the text on a phone.
 */
export function readyView(text: (Node | string)[], action?: HTMLElement): HTMLElement {
  return h("div", { class: "ready-body" }, h("span", { class: "ready-text" }, ...text), action ?? "");
}

/** Presents a pending status. The caller owns any work that completes it. */
export function pendingStatus(text: string): HTMLElement {
  return h("div", { class: "waiting", role: "status" },
    h("span", { class: "spinner", "aria-hidden": "true" }), h("span", {}, text));
}

/**
 * A box that says "Waiting…" with a turning ring and asks `check` again every `everyMs` while it is on the page. When
 * `check` gives an element, that element takes the box's place for good (the device or bot is online).
 * CLI-163: a box that is not on the page (a step that shows it only once a bot is chosen) waits, and asks at once when it
 * comes back, so a bot that is already online is never left turning.
 */
export function waiting(text: string, check: () => Promise<HTMLElement | null>, everyMs = 3000): HTMLElement {
  const box = pendingStatus(text);
  let started = false;
  const ask = async () => {
    if (started && !box.isConnected) {
      const back = new MutationObserver(() => {
        if (!box.isConnected) return;
        back.disconnect();
        void ask();
      });
      back.observe(document.documentElement, { childList: true, subtree: true });
      return;
    }
    started = true;
    const ready = await check().catch(() => null);
    if (ready) {
      box.classList.add("ready");
      box.replaceChildren(h("span", { class: "ready-mark", "aria-hidden": "true" }, glyph("tick")), ready);
      return;
    }
    setTimeout(() => void ask(), everyMs);
  };
  queueMicrotask(() => void ask());
  return box;
}

/**
 * CLI-111: the live table of a site's requests (SITE-27), newest on top; asked again every `everyMs` while on the page.
 * CLI-156, SITE-45: one page of at most `size` rows. The guide shows the newest page only; with `paged` (the app's page),
 * "Older" and "Newer" move a page at a time, and only the newest page is live.
 */
export function trafficTable(t: T, time: (date: string) => string, n: (value: number) => string,
  load: (query: TrafficQuery) => Promise<TrafficPage | null>, size: number, paged = false, everyMs = 3000): HTMLElement {
  const rows = h("tbody", {});
  const emptyRow = () => h("tr", { class: "empty-row" }, h("td", { colspan: "6" }, t("trafficEmpty")));
  rows.append(emptyRow());
  const older = h("button", { type: "button", class: "small", disabled: true, onclick: () => void back() }, t("trafficOlder"));
  const newer = h("button", { type: "button", class: "small", disabled: true, onclick: () => void forward() }, t("trafficNewer"));
  const headings = ["trafficTime", "trafficAddress", "trafficMethod", "trafficPath", "trafficStatus", "trafficDuration"] as const;
  const wrap = dataTable(t("trafficTitle"), headings.map(t), rows, "traffic");
  // The page buttons sit under the table's box, not in it.
  const table = paged ? h("div", { class: "column" }, wrap, h("div", { class: "row pages" }, newer, older)) : wrap;
  // The newest id the live page has; the oldest id shown, and the `before` of each page back (empty on the live page).
  let last = 0;
  let oldest = 0;
  const pages: number[] = [];
  let started = false;

  const row = (request: SiteRequest) => h("tr", { class: request.status >= 500 ? "bad" : request.status >= 400 ? "warn" : "", "data-id": String(request.id) },
    h("td", {}, time(request.at)),
    h("td", { dir: "ltr" }, request.address),
    h("td", { dir: "ltr" }, request.method),
    h("td", { dir: "ltr", class: "path" }, request.path),
    h("td", { dir: "ltr" }, String(request.status)),
    h("td", {}, `${n(request.ms)} ${t("ms")}`));

  /** A whole page in place of the rows: oldest first from the server, newest on top here. */
  function show(page: TrafficPage): void {
    rows.replaceChildren(...(page.requests.length === 0 ? [emptyRow()] : page.requests.map(row).reverse()));
    oldest = page.requests[0]?.id ?? 0;
    older.disabled = !page.older;
    newer.disabled = pages.length === 0;
  }

  const ask = async () => {
    if (started && !table.isConnected) return;
    started = true;
    if (pages.length === 0) {
      const fresh = await load({ after: last, limit: size }).catch(() => null);
      // A page back was opened while this was asked: the live rows wait until the newest page is shown again.
      if (fresh && fresh.requests.length > 0 && pages.length === 0) {
        rows.querySelector(".empty-row")?.remove();
        // The first answer knows if older ones are kept; later, a row pushed off the page is one.
        if (last === 0) older.disabled = !fresh.older;
        for (const request of fresh.requests) {
          last = Math.max(last, request.id);
          rows.prepend(row(request));
        }
        while (rows.children.length > size) {
          rows.lastElementChild?.remove();
          older.disabled = false;
        }
        oldest = Number(rows.lastElementChild?.getAttribute("data-id") ?? 0);
      }
    }
    setTimeout(() => void ask(), everyMs);
  };

  async function back(): Promise<void> {
    const page = await load({ before: oldest, limit: size }).catch(() => null);
    if (!page || page.requests.length === 0) return;
    pages.push(oldest);
    show(page);
  }

  async function forward(): Promise<void> {
    pages.pop();
    // Back on the newest page: the newest rows again, then live.
    const page = await load(pages.length === 0 ? { limit: size } : { before: pages.at(-1)!, limit: size }).catch(() => null);
    if (!page) return;
    if (pages.length === 0) last = page.requests.at(-1)?.id ?? last;
    show(page);
  }

  queueMicrotask(() => void ask());
  return table;
}
