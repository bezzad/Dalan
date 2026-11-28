// CLI-111: the setup flow of the bot and site guides (after ngrok's "get started", its principles only): every step is on
// the page at once, numbered on one line down the start side. A picker of devices or libraries, one-line commands with
// Copy (a secret hidden until the eye is pressed), a live "waiting" box and a live traffic table.
import type { SiteRequest } from "./api.ts";
import { h } from "./dom.ts";
import type { TextKey } from "./i18n.ts";
import { glyph, type GlyphName } from "./icon.ts";
import { masked } from "./setupFlow.ts";
import { toast } from "./toast.ts";

type T = (key: TextKey) => string;

export interface FlowStep { title: string; body: (Node | string)[] }

/** The steps, numbered, one under another, joined by a line. */
export function flow(steps: FlowStep[], n: (value: number) => string): HTMLOListElement {
  return h("ol", { class: "flow" }, ...steps.map((step, i) => h("li", { class: "flow-step" },
    h("span", { class: "flow-num", "aria-hidden": "true" }, n(i + 1)),
    h("div", { class: "flow-body" }, h("h3", {}, step.title), ...step.body))));
}

export interface PickItem<Id extends string> { id: Id; name: string; glyph?: GlyphName }

/** A list of choices in groups; the chosen one has a tick. Each press calls `pick`. */
export function picker<Id extends string>(label: string, groups: { title?: string; items: PickItem<Id>[] }[], chosen: Id,
  pick: (id: Id) => void): HTMLElement {
  const element = h("div", { class: "picker", role: "radiogroup", "aria-label": label });
  const draw = (current: Id) => element.replaceChildren(...groups.map(group => h("div", { class: "picker-group" },
    ...(group.title ? [h("span", { class: "picker-title" }, h("bdi", {}, group.title))] : []),
    ...group.items.map(item => h("button", {
      type: "button", role: "radio", "aria-checked": String(item.id === current), class: "pick",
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

/** A longer piece of code (a sample program): the dark block with Copy inside. */
export function codeBox(code: string, t: T): HTMLElement {
  return h("div", { class: "code" }, h("pre", { dir: "ltr" }, h("code", {}, code)),
    h("button", { type: "button", class: "copy", onclick: async () => {
      await navigator.clipboard.writeText(code);
      toast(t("copied"));
    } }, t("copy")));
}

/**
 * A box that says "Waiting…" with a turning ring and asks `check` again every `everyMs` while it is on the page. When
 * `check` gives an element, that element takes the box's place for good (the device or bot is online).
 */
export function waiting(text: string, check: () => Promise<HTMLElement | null>, everyMs = 3000): HTMLElement {
  const box = h("div", { class: "waiting", role: "status" }, h("span", { class: "spinner", "aria-hidden": "true" }), h("span", {}, text));
  let started = false;
  const ask = async () => {
    if (started && !box.isConnected) return;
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

/** CLI-111: the live table of a site's requests (SITE-27), newest on top; asked again every `everyMs` while on the page. */
export function trafficTable(t: T, time: (date: string) => string, n: (value: number) => string,
  load: (after: number) => Promise<SiteRequest[] | null>, everyMs = 3000): HTMLElement {
  const rows = h("tbody", {});
  const empty = h("tr", { class: "empty-row" }, h("td", { colspan: "6" }, t("trafficEmpty")));
  rows.append(empty);
  const table = h("div", { class: "table-wrap traffic" }, h("table", {},
    h("thead", {}, h("tr", {}, ...(["trafficTime", "trafficAddress", "trafficMethod", "trafficPath", "trafficStatus", "trafficDuration"] as const)
      .map(key => h("th", {}, t(key))))),
    rows));
  let last = 0;
  let started = false;
  const ask = async () => {
    if (started && !table.isConnected) return;
    started = true;
    const fresh = await load(last).catch(() => null);
    if (fresh && fresh.length > 0) {
      empty.remove();
      for (const request of fresh) {
        last = Math.max(last, request.id);
        rows.prepend(h("tr", { class: request.status >= 500 ? "bad" : request.status >= 400 ? "warn" : "" },
          h("td", {}, time(request.at)),
          h("td", { dir: "ltr" }, request.address),
          h("td", { dir: "ltr" }, request.method),
          h("td", { dir: "ltr", class: "path" }, request.path),
          h("td", { dir: "ltr" }, String(request.status)),
          h("td", {}, `${n(request.ms)} ${t("ms")}`)));
      }
      while (rows.children.length > 50) rows.lastElementChild?.remove();
    }
    setTimeout(() => void ask(), everyMs);
  };
  queueMicrotask(() => void ask());
  return table;
}
