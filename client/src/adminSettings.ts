// CLI-83, CLI-207, CLI-208: the admin settings page: a list of topics with a search over all of them; a topic is its own page
// with small groups of rows. A row is a name, its help and the control of its kind. The key is never on the page.
import { api } from "./api.ts";
import type { App } from "./app.ts";
import { ask } from "./ask.ts";
import { smallButton } from "./buttons.ts";
import { pageDigits } from "./digits.ts";
import { h } from "./dom.ts";
import { amountField, chipsField, switchInput } from "./field.ts";
import { glyph } from "./icon.ts";
import { choiceCard } from "./oauthCard.ts";
import { flagsValue, listWords, settingDiffers, settingEntry, settingMatches, settingName, settingWords, type Setting } from "./panels.ts";
import { topicPath } from "./settings/model.ts";
import { topicViews, viewSettings, type TopicView } from "./settings/topics.ts";
import { unitName } from "./settings/units.ts";
import { toast } from "./toast.ts";

type Failed = (failure: unknown) => void;

/** The page: one topic, or the list of topics when `topicId` is not one the server has settings for. */
export async function showAdminSettings(app: App, topicId: string | undefined, body: HTMLElement, failed: Failed): Promise<void> {
  const views = topicViews(await api.adminSettings());
  const view = views.find(each => each.topic.id === topicId);
  body.replaceChildren(...(view ? topicPage(app, view, failed) : topicList(app, views, failed)));
}

function topicList(app: App, views: TopicView[], failed: Failed): HTMLElement[] {
  const t = app.language.t.bind(app.language);
  const lang = app.language.current;
  const changedText = (n: number) => t("settingsChanged").replace("{n}", app.language.number(n));
  const find = h("input", { type: "search", placeholder: t("settingSearch"), "aria-label": t("settingSearch") });
  const only = h("button", { type: "button", "aria-pressed": "false" }, t("settingsOnlyChanged"));
  const place = h("div", { class: "column" });

  const topics = () => h("section", { class: "card" }, h("ul", { class: "rows topic-list" }, ...views.map(({ topic, changed }) => h("li", {},
    h("a", {
      class: "line", href: topicPath(topic.id),
      onclick: (event: Event) => { event.preventDefault(); app.go(topicPath(topic.id)); },
    },
    h("span", { class: "topic-icon" }, glyph(topic.glyph)),
    h("span", { class: "who" }, h("strong", {}, topic.name[lang]), h("span", { class: "note" }, topic.help[lang])),
    ...(changed ? [h("span", { class: "badge off" }, changedText(changed))] : []),
    glyph("chevron"))))));

  function draw(): void {
    const changedOnly = only.getAttribute("aria-pressed") === "true";
    if (!find.value.trim() && !changedOnly) {
      place.replaceChildren(topics());
      return;
    }
    // The results of every topic, each list under the name of its topic.
    const found = views.map(view => ({ view, settings: viewSettings(view).filter(setting => (!changedOnly || setting.changed) && settingMatches(setting, find.value)) }))
      .filter(({ settings }) => settings.length > 0);
    place.replaceChildren(...(found.length > 0
      ? found.map(({ view, settings }) => settingGroup(app, view.topic.name[lang], settings, failed))
      : [h("p", { class: "note" }, t("noResults"))]));
  }
  find.addEventListener("input", draw);
  only.addEventListener("click", () => {
    only.setAttribute("aria-pressed", String(only.getAttribute("aria-pressed") !== "true"));
    draw();
  });
  draw();
  return [h("div", { class: "settings-find segments" }, find, ...(views.some(view => view.changed > 0) ? [only] : [])), place];
}

function topicPage(app: App, view: TopicView, failed: Failed): HTMLElement[] {
  const t = app.language.t.bind(app.language);
  const changed = view.advanced.filter(setting => setting.changed).length;
  return [
    ...view.groups.map(group => settingGroup(app, group.title?.[app.language.current] ?? null, group.settings, failed)),
    ...(view.advanced.length > 0 ? [h("details", { class: "setting-advanced" },
      h("summary", {}, glyph("chevron"), h("strong", {}, t("settingsAdvanced")),
        ...(changed ? [h("span", { class: "badge off" }, t("settingsChanged").replace("{n}", app.language.number(changed)))] : [])),
      h("div", { class: "card setting-list" }, ...view.advanced.map(setting => settingRow(app, setting, failed))))] : []),
  ];
}

function settingGroup(app: App, title: string | null, settings: Setting[], failed: Failed): HTMLElement {
  return h("section", { class: "setting-group" }, ...(title ? [h("h2", {}, title)] : []),
    h("div", { class: "card setting-list" }, ...settings.map(setting => settingRow(app, setting, failed))));
}

let rows = 0;

/** A row draws itself again after each save, from the entry the server answered. */
function settingRow(app: App, setting: Setting, failed: Failed): HTMLElement {
  const t = app.language.t.bind(app.language);
  const lang = app.language.current;
  const number = (value: number) => app.language.number(value);
  const name = settingName(setting, lang);
  const help = setting.help?.[lang] || setting.help?.en || "";
  const id = `setting-${++rows}`;
  const control = setting.control ?? (setting.kind === "text" ? "text" : setting.kind);
  const words = (value: string) => settingWords(setting, value, lang, { on: t("on"), off: t("off"), empty: t("settingEmpty") }, number);
  // U+2068 and U+2069 keep an address or a Latin word whole inside a Persian sentence.
  const whole = (value: string) => `\u2068${words(value)}\u2069`;
  const fill = (text: string, values: Record<string, string>) => text.replace(/\{(\w+)\}/g, (all, key: string) => values[key] ?? all);
  let busy = false;

  /** Saves `value`, or with null puts the default back. A risky setting asks first. False: nothing changed. */
  async function send(value: string | null): Promise<boolean> {
    if (busy) return false;
    busy = true;
    try {
      const question = () => `${t("riskyConfirm")}\n${fill(t("settingFromTo"), { name, old: whole(setting.value), new: whole(value ?? setting.start) })}`;
      if (setting.risky && !await ask(t, question(), "goOn", true)) return false;
      row.setAttribute("aria-busy", "true");
      const saved = value === null ? await api.resetSetting(setting.key) : await api.setSetting(setting.key, value);
      const typing = row.contains(document.activeElement) && document.activeElement instanceof HTMLInputElement;
      const next = settingRow(app, saved, failed);
      row.replaceWith(next);
      // The keyboard stays in the row. After a press on Save the row itself takes the focus, so a phone opens no keyboard.
      const input = typing ? next.querySelector<HTMLElement>("input:checked") ?? next.querySelector<HTMLElement>("input") : null;
      (input ?? next).focus({ preventScroll: true });
      toast(t("saved"));
      return true;
    } catch (failure) {
      failed(failure);
      return false;
    } finally {
      busy = false;
      row.removeAttribute("aria-busy");
    }
  }

  /** A kind with Save: `text` reads the entry, `update` shows Save and Cancel only while it differs. */
  function edited(text: () => string, inputs: HTMLInputElement[], ...content: HTMLElement[]): HTMLElement[] {
    const amount = control === "number";
    const hint = h("p", { class: "note", id: `${id}-hint`, "aria-live": "polite", hidden: true });
    const save = h("button", { type: "submit", class: "primary small" }, t("save"));
    const actions = h("div", { class: "row setting-save", hidden: true }, save,
      smallButton(t("cancel"), () => {
        const next = settingRow(app, setting, failed);
        row.replaceWith(next);
        next.focus({ preventScroll: true });
      }));
    const range = { min: number(setting.min ?? 1), max: number(setting.max ?? 2147483647) };
    update = () => {
      const differs = settingDiffers(setting, text());
      const wrong = differs && settingEntry(setting, text()) === null;
      actions.hidden = !differs;
      save.disabled = wrong;
      hint.hidden = !differs || !(amount || wrong);
      hint.className = wrong ? "error" : "note";
      const next = amount ? fill(t(wrong ? "settingRangeWrong" : "settingRange"), range) : wrong ? t("settingIdWrong") : "";
      if (hint.textContent !== next) hint.textContent = next;
      for (const input of inputs) input.setAttribute("aria-invalid", String(wrong));
    };
    submit = () => {
      const value = settingEntry(setting, text());
      if (value !== null && settingDiffers(setting, text())) void send(value);
    };
    return [...content, hint, actions];
  }
  let update = () => {};
  let submit = () => {};

  const described = [...(help ? [`${id}-help`] : []), `${id}-hint`].join(" ");
  function controls(): HTMLElement[] {
    switch (control) {
      case "switch": {
        const box = switchInput(name, setting.value === "true");
        box.id = id;
        if (help) box.setAttribute("aria-describedby", `${id}-help`);
        box.addEventListener("change", async () => {
          if (!await send(String(box.checked))) box.checked = setting.value === "true";
        });
        return [box];
      }
      case "choice": {
        const values = [...(setting.options ?? [])];
        if (!values.some(option => option.value === setting.value)) values.push({ value: setting.value, name: { fa: setting.value, en: setting.value } });
        const cards = h("div", { class: "radio-cards choices", role: "radiogroup", "aria-labelledby": `${id}-name` });
        const draw = () => cards.replaceChildren(...values.map(option =>
          choiceCard(id, option.value, option.value === setting.value, option.name[lang], "", null, async () => { if (!await send(option.value)) draw(); })));
        draw();
        return [cards];
      }
      case "flags": {
        const chosen = listWords(setting.value);
        const known = setting.options ?? [];
        const all = [...known, ...chosen.filter(value => !known.some(option => option.value === value)).map(value => ({ value, name: { fa: value, en: value } }))];
        const boxes = all.map(option => h("input", { type: "checkbox", value: option.value, checked: chosen.includes(option.value), onchange: () => update() }));
        return edited(() => flagsValue(setting, boxes.filter(box => box.checked).map(box => box.value)), [],
          h("div", { class: "setting-flags", role: "group", "aria-labelledby": `${id}-name` },
            ...boxes.map((box, at) => h("label", { class: "check" }, box, h("span", {}, all[at]!.name[lang])))));
      }
      case "list": {
        const chips = chipsField({
          words: listWords(setting.value), split: listWords, label: t("settingAddWord"), add: t("settingAdd"),
          remove: word => fill(t("settingRemoveWord"), { word }), onchange: () => update(),
        });
        chips.input.id = id;
        return edited(() => chips.words().join(","), [], h("div", { role: "group", "aria-labelledby": `${id}-name` }, chips.element));
      }
      default: {
        const digits = setting.kind === "number";
        const input = h("input", {
          id, type: control === "email" ? "email" : control === "url" ? "url" : "text", autocomplete: "off", "aria-describedby": described,
          ...(digits ? { inputmode: "numeric" } : { autocapitalize: "off", spellcheck: "false" }),
          ...(control === "number" ? {} : { dir: "ltr" }),
          value: control === "number" ? pageDigits(setting.value, lang) : setting.value,
          oninput: () => update(),
        });
        return edited(() => input.value, [input], control === "number" ? amountField(input, unitName(setting.unit ?? "", lang)) : input);
      }
    }
  }

  const grouped = control === "choice" || control === "flags" || control === "list";
  const row: HTMLElement = h("form", {
    class: `setting-row admin-setting is-${control}`, novalidate: true, tabindex: "-1", "aria-labelledby": `${id}-name`,
    onsubmit: event => { event.preventDefault(); submit(); },
  },
  h("div", { class: "what" },
    h("h3", { id: `${id}-name` }, grouped ? name : h("label", { for: id }, name),
      ...(setting.restart ? [" ", h("span", { class: "badge off" }, t("afterRestart"))] : [])),
    ...(help ? [h("p", { class: "note", id: `${id}-help` }, help)] : [])),
  h("div", { class: "control" }, ...controls()),
  ...(setting.changed ? [h("div", { class: "setting-default" },
    h("span", { class: "note" }, `${t("startValue")} `, h("bdi", {}, words(setting.start))),
    smallButton(t("reset"), () => { void send(null); }))] : []));
  return row;
}
