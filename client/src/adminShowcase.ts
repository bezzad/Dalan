// The admin's Showcase page (CLI-209 to CLI-212, CLI-214): the public groups in the public order, each row with its actions, and the
// forms of a site or game and of the admin's own bot. The server keeps the order and answers each change with the fresh list
// (ADM-37), so a stale page never overwrites another admin's work.
import { smallButton, linkButton } from "./buttons.ts";
import { ApiError, api, type ShowcaseListedBot, type ShowcaseItem, type ShowcaseList, type ShowcaseText } from "./api.ts";
import { errorText, type App } from "./app.ts";
import { ask } from "./ask.ts";
import { h } from "./dom.ts";
import { field } from "./field.ts";
import type { TextKey } from "./i18n.ts";
import { glyph, showcaseFace } from "./icon.ts";
import { newButton } from "./listPage.ts";
import { categoryName, type Lang } from "./pages.ts";
import { sectionPath } from "./settings/model.ts";
import { botPicture, cardPicture, pictureFields } from "./showcasePictures.ts";
import { toast } from "./toast.ts";

export async function adminShowcase(app: App, body: HTMLElement): Promise<void> {
  const t = app.language.t.bind(app.language);
  const lang: Lang = app.language.current;
  let list = await api.showcaseListed();
  const formPlace = h("div", { class: "column" });
  const groups = h("div", { class: "column" });

  // One change at a time, in the order of the presses, so the last answer drawn is the last list.
  let last: Promise<void> = Promise.resolve();
  function change(run: () => Promise<ShowcaseList>, done: TextKey, after: () => void = () => undefined): Promise<void> {
    last = last.then(async () => {
      try {
        list = await run();
        draw();
        toast(t(done));
        after();
      } catch (failure) {
        const gone = failure instanceof ApiError && failure.code === "showcase_not_found";
        toast(t(gone ? "showcaseGone" : errorText(failure)), "error");
        if (!gone) return;
        list = await api.showcaseListed();
        draw();
      }
    }).catch(failure => toast(t(errorText(failure)), "error"));
    return last;
  }

  interface Row { key: string; name: string; face: HTMLElement; note: string; suspended: boolean; move: (up: boolean) => Promise<ShowcaseList>; edit?: () => void; picture?: () => void; remove: () => void }

  /** A row of a group; `first` and `last` turn off the button that has nowhere to go. */
  function rowOf(row: Row, first: boolean, final: boolean): HTMLElement {
    const mover = (up: boolean, off: boolean) => {
      const label = `${t(up ? "showcaseUp" : "showcaseDown")}: ${row.name}`;
      return h("button", {
        type: "button", class: "round", "data-act": up ? "up" : "down", title: t(up ? "showcaseUp" : "showcaseDown"), "aria-label": label, disabled: off,
        onclick: () => { void change(() => row.move(up), "saved", () => focusRow(row.key, up)); },
      }, glyph(up ? "up" : "down"));
    };
    const act = (name: string, button: HTMLButtonElement) => {
      button.dataset.act = name;
      button.setAttribute("aria-label", `${button.textContent}: ${row.name}`);
      return button;
    };
    return h("li", { "data-key": row.key },
      h("div", { class: "line" }, row.face,
        h("div", { class: "who" },
          h("strong", {}, h("bdi", {}, row.name)),
          h("span", { class: "note" }, h("bdi", { dir: "ltr" }, row.note))),
        ...(row.suspended ? [h("span", { class: "badge off" }, t("suspended"))] : []),
        h("div", { class: "row acts" }, mover(true, first), mover(false, final),
          ...(row.edit ? [act("edit", smallButton(t("showcaseEdit"), row.edit))] : []),
          ...(row.picture ? [act("picture", smallButton(t("showcasePictureButton"), row.picture))] : []),
          act("remove", smallButton(t("showcaseRemove"), row.remove, "danger")))));
  }

  /** The same button of the moved row, or its other one when that is off now. */
  function focusRow(key: string, up: boolean): void {
    const row = groups.querySelector(`[data-key="${key}"]`);
    const button = (way: string) => row?.querySelector<HTMLButtonElement>(`[data-act=${way}]:not(:disabled)`);
    (button(up ? "up" : "down") ?? button(up ? "down" : "up"))?.focus();
  }

  async function remove(text: TextKey, name: string, run: () => Promise<ShowcaseList>): Promise<void> {
    if (await ask(t, t(text).replace("{name}", name), "showcaseRemove", true)) await change(run, "showcaseRemoved");
  }

  const itemRow = (item: ShowcaseItem): Row => ({
    key: `entry-${item.id}`, name: item[lang].name, suspended: false, note: item.address.replace(/^https:\/\//, ""),
    face: h("img", { class: "thumb", src: item[lang].picture, alt: "", loading: "lazy" }),
    move: up => api.moveShowcase("entries", item.id, up),
    edit: () => openItem(item),
    remove: () => void remove("showcaseRemoveItem", item[lang].name, () => api.deleteShowcaseItem(item.id)),
  });
  const botRow = (bot: ShowcaseListedBot): Row => ({
    key: `bot-${bot.id}`, name: bot.name, face: showcaseFace(bot, lang), note: `@${bot.username}`, suspended: bot.suspended,
    move: up => api.moveShowcase("bots", bot.id, up),
    picture: () => openBotPicture(bot),
    // ADM-39: the refusal of the review, so the builder sees the true state.
    remove: () => void remove("showcaseRemoveBot", bot.name, async () => {
      await api.reviewShowcase(bot.id, false);
      return api.showcaseListed();
    }),
  });

  function draw(): void {
    const group = (name: string, title: TextKey, rows: Row[]) => h("section", { class: `card column showcase-group showcase-${name}-admin` },
      h("h3", {}, t(title)),
      rows.length === 0 ? h("p", { class: "note" }, t("showcaseEmpty"))
        : h("ul", { class: "rows" }, ...rows.map((row, at) => rowOf(row, at === 0, at === rows.length - 1))));
    const items = (kind: ShowcaseItem["kind"]) => list.entries.filter(entry => entry.kind === kind).map(itemRow);
    groups.replaceChildren(
      group("sites", "showcaseSites", items("site")), group("games", "showcaseGames", items("game")),
      group("bots", "tabBots", list.bots.map(botRow)));
  }

  // ---- the forms ----
  const close = () => formPlace.replaceChildren();

  /** A form card on top of the list; `send` runs once per press, and the form closes only when the server took it. */
  function open(title: TextKey, fields: HTMLElement[], send: (() => Promise<{ run: () => Promise<ShowcaseList>; done: TextKey } | null>) | null, save: TextKey = "save"): void {
    const submit = h("button", { type: "submit", class: "primary" }, t(save));
    const form = h("form", {
      class: "card column create showcase-form",
      onsubmit: async event => {
        event.preventDefault();
        if (!send || submit.disabled) return;
        submit.disabled = true;
        const call = await send();
        if (call) await change(call.run, call.done, () => form.remove());
        submit.disabled = false;
      },
    }, h("h3", {}, t(title)), ...fields,
    h("div", { class: "row" }, ...(send ? [submit] : []), h("button", { type: "button", onclick: close }, t(send ? "cancel" : "close"))));
    formPlace.replaceChildren(form);
    form.scrollIntoView({ block: "nearest" });
    form.querySelector<HTMLElement>("select, input, textarea, button")?.focus();
  }

  function openItem(item: ShowcaseItem | null): void {
    const id = (name: string) => `showcase-${name}`;
    const kind = h("select", { id: id("kind"), name: "kind" },
      h("option", { value: "site" }, t("showcaseSite")), h("option", { value: "game" }, t("showcaseGame")));
    if (item) kind.value = item.kind;
    const address = h("input", {
      id: id("address"), name: "address", type: "url", dir: "ltr", required: true, placeholder: "https:" + "//" + "example.ir",
      maxlength: String(list.limits.text), value: item?.address ?? "",
    });
    const texts = (["fa", "en"] as const).flatMap(each => (["name", "line", "alt"] as const).map(part => ({ each, part })));
    const inputs = texts.map(({ each, part }) => {
      const name = `${each}_${part}`;
      const props = {
        id: id(name), name, dir: each === "fa" ? "rtl" : "ltr", lang: each, required: true,
        maxlength: String(part === "name" ? list.limits.name : list.limits.text),
      };
      const input = part === "name" ? h("input", { type: "text", ...props }) : h("textarea", { rows: "2", ...props });
      input.value = item?.[each][part] ?? "";
      const label = `${t(part === "name" ? "name" : part === "line" ? "showcaseLine" : "showcaseAlt")} (${t(each === "fa" ? "showcaseInFa" : "showcaseInEn")})`;
      return { each, part, input, label };
    });
    const read = (each: Lang) => Object.fromEntries(
      inputs.filter(entry => entry.each === each).map(entry => [entry.part, entry.input.value.trim()])) as unknown as ShowcaseText;

    const pictures = pictureFields(t, { entry: item, size: cardPicture, maxKb: list.limits.picture_kb, label: "showcasePicture", help: "showcasePictureHelp" });
    open(item ? "showcaseEditTitle" : "showcaseNew", [
      h("div", { class: "fields" }, field(kind.id, t("showcaseKind"), kind), field(address.id, t("showcaseAddress"), address)),
      pictures.element,
      // The two languages of one text side by side on a computer.
      h("div", { class: "fields" }, ...(["name", "line", "alt"] as const).flatMap(part =>
        inputs.filter(entry => entry.part === part).map(entry => field(entry.input.id, entry.label, entry.input)))),
      h("p", { class: "note" }, t("showcaseAltHelp")),
    ], async () => {
      if (pictures.empty()) {
        toast(t("showcasePictureBad"), "error");
        return null;
      }
      const draft = {
        kind: kind.value as ShowcaseItem["kind"], address: address.value.trim(), fa: read("fa"), en: read("en"),
        pictures: await pictures.change(),
      };
      return item ? { run: () => api.changeShowcaseItem(item.id, draft), done: "saved" } : { run: () => api.addShowcaseItem(draft), done: "showcaseAdded" };
    });
  }

  /** CLI-214, ADM-42: the bot's picture in the public list; its own icon stays. */
  function openBotPicture(bot: ShowcaseListedBot): void {
    const alts = (["fa", "en"] as const).map(each => {
      const input = h("textarea", { id: `showcase-${each}_alt`, name: `${each}_alt`, rows: "2", dir: each === "fa" ? "rtl" : "ltr", lang: each,
        maxlength: String(list.limits.text) });
      input.value = bot[each]?.alt ?? "";
      return { each, input, label: `${t("showcaseAlt")} (${t(each === "fa" ? "showcaseInFa" : "showcaseInEn")})` };
    });
    const texts = h("div", { class: "column" }, h("div", { class: "fields" }, ...alts.map(alt => field(alt.input.id, alt.label, alt.input))),
      h("p", { class: "note" }, t("showcaseAltHelp")));
    // A text belongs to a picture.
    const update = () => {
      texts.hidden = pictures.empty();
      for (const { input } of alts) input.required = !texts.hidden;
    };
    const pictures = pictureFields(t, {
      entry: bot, size: botPicture, maxKb: list.limits.picture_kb, label: "showcasePictureButton", help: "showcaseBotPictureHelp", none: "showcaseBotNoPicture", onchange: update,
    });
    update();
    open("showcaseBotPicture", [h("p", {}, h("bdi", {}, bot.name)), pictures.element, texts], async () => {
      const [fa, en] = alts.map(alt => alt.input.value.trim());
      const change = { pictures: await pictures.change(), alt_fa: fa!, alt_en: en! };
      return { run: () => api.setBotPictures(bot.id, change), done: "saved" };
    });
  }

  function openBot(): void {
    if (list.own_bots.length === 0) {
      open("showcaseAddBot", [h("p", { class: "note" }, t("showcaseNoOwnBot"))], null);
      return;
    }
    const bot = h("select", { id: "showcase-bot", name: "bot" }, ...list.own_bots.map(each => h("option", { value: String(each.id) }, `${each.name} (@${each.username})`)));
    const description = h("textarea", { id: "showcase-description", name: "description", rows: "2", dir: "auto", required: true });
    const category = h("select", { id: "showcase-category", name: "category" },
      ...list.categories.map(key => h("option", { value: key }, categoryName(lang, key))));
    // A request of this bot that waits already has both.
    const fill = () => {
      const chosen = list.own_bots.find(each => String(each.id) === bot.value);
      description.value = chosen?.description ?? "";
      if (chosen?.category && list.categories.includes(chosen.category)) category.value = chosen.category;
    };
    bot.addEventListener("change", fill);
    fill();
    open("showcaseAddBot", [
      h("div", { class: "fields" }, field(bot.id, t("botWord"), bot), field(category.id, t("category"), category)),
      field(description.id, t("description"), description),
    ], async () => ({
      run: () => api.addShowcaseBot(Number(bot.value), description.value.trim(), category.value), done: "showcaseAdded",
    }), "showcaseAdd");
  }

  draw();
  body.replaceChildren(
    h("div", { class: "row wrap list-actions" }, newButton(t("showcaseNew"), () => openItem(null)),
      h("button", { type: "button", onclick: openBot }, glyph("bots"), h("span", {}, t("showcaseAddBot"))),
      linkButton(sectionPath("requests"), t("tabRequests"), { go: app.go, glyph: "inbox" })),
    formPlace, groups);
}
