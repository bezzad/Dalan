// CLI-227, CLI-228: only the current bot's management screen asks for its editable list.
import { api, ApiError, type OwnerIcon, type OwnerIcons } from "./api.ts";
import { errorText } from "./app.ts";
import { ask } from "./ask.ts";
import { smallButton } from "./buttons.ts";
import { latinDigits } from "./digits.ts";
import { h } from "./dom.ts";
import { field } from "./field.ts";
import type { Language, TextKey } from "./i18n.ts";
import { glyph } from "./icon.ts";
import { fileDrawing, iconSamples, savedDrawing } from "./iconPreview.ts";
import { newButton } from "./listPage.ts";
import { choiceCard } from "./oauthCard.ts";
import { toast } from "./toast.ts";

export function validName(name: string): boolean {
  return /^[a-z0-9][a-z0-9_-]{0,31}$/.test(name);
}

export function suggestedName(file: string): string {
  return latinDigits(file).toLowerCase().replace(/\.[^.]*$/, "").replace(/[^a-z0-9_-]+/g, "-")
    .replace(/^[-_]+/, "").slice(0, 32).replace(/-+$/, "") || "icon";
}

export function ownerIconsCard(language: Language, id: number): HTMLElement {
  const t = language.t.bind(language);
  const number = language.number.bind(language);
  const title = h("h2", {}, t("buttonIcons"));
  const card = h("section", { class: "card button-icons" });
  const error = h("p", { class: "error", role: "alert" });
  let list: OwnerIcons;

  function limit(key: TextKey, value: number): string {
    return t(key).replace("{n}", number(value));
  }

  function fail(message: string): void {
    error.textContent = message;
    toast(message, "error");
  }

  function reason(failure: unknown): string {
    if (failure instanceof ApiError) switch (failure.code) {
      case "bad_icon_name": return t("buttonIconRules");
      case "icon_name_taken": return t("buttonIconTaken");
      case "icon_too_big": return t("fileTooBig");
      case "icon_limit": return limit("buttonIconFull", list.max);
      case "icon_not_found": return t("buttonIconMissing");
      case "unsafe_icon": return t("buttonIconUnsafe");
      case "icon_not_drawn":
      case "bad_icon": return t("buttonIconBad");
      case "icon_converter_unavailable": return t("buttonIconLater");
    }
    return t(errorText(failure));
  }

  async function load(): Promise<void> {
    card.setAttribute("aria-busy", "true");
    card.replaceChildren(title, h("p", { class: "note", role: "status" }, t("loading")));
    try {
      list = await api.ownerIcons(id);
      show();
    } catch (failure) {
      error.textContent = t(errorText(failure));
      card.replaceChildren(title, error, smallButton(t("supportRetry"), load));
    } finally {
      card.removeAttribute("aria-busy");
    }
  }

  function show(form?: HTMLFormElement): void {
    const full = list.icons.length >= list.max;
    const count = limit("buttonIconCount", list.max).replace("{used}", number(list.icons.length));
    const add = newButton(t("buttonIconNew"), () => edit());
    add.disabled = full;
    const heading = h("div", { class: "row wrap icon-heading" }, title, h("span", { class: "note" }, count));
    error.textContent = "";
    card.replaceChildren(h("div", { class: "row wrap icon-heading" }, heading, ...(form ? [] : [add])),
      h("p", { class: "note" }, t("buttonIconsNote")),
      h("p", { class: "note" }, limit("buttonIconFile", list.max_kb)));
    if (form) {
      card.append(form);
      return;
    }
    if (full) card.append(h("p", { class: "note" }, limit("buttonIconFull", list.max)));
    card.append(error, list.icons.length
      ? h("ul", { class: "rows" }, ...list.icons.map(row))
      : h("div", { class: "empty" }, glyph("grid"), h("strong", {}, t("buttonIconEmpty"))));
  }

  function row(icon: OwnerIcon): HTMLElement {
    const copy = smallButton(t("copy"), async () => {
      try {
        await navigator.clipboard.writeText(JSON.stringify({ text: icon.name, icon: icon.name }));
        toast(t("copied"));
      } catch {
        fail(t("failed"));
      }
    });
    const del = smallButton(t("delete"), async () => {
      if (await ask(t, t("buttonIconDelete").replace("{name}", icon.name), "delete", true))
        await change(del, () => api.deleteButtonIcon(id, icon.name), "iconRemoved");
    }, "danger");
    return h("li", {}, h("div", { class: "line" },
      iconSamples(savedDrawing(icon.url), icon.tint),
      h("div", { class: "who" }, h("strong", { dir: "ltr" }, icon.name),
        h("span", { class: "note" }, t(icon.tint ? "buttonIconTint" : "buttonIconOwn"))),
      h("div", { class: "row acts", role: "group", "aria-label": icon.name }, copy, smallButton(t("showcaseEdit"), () => edit(icon)), del)));
  }

  async function change(button: HTMLButtonElement, send: () => Promise<unknown>, done: TextKey): Promise<void> {
    if (card.inert) return;
    card.inert = true;
    button.disabled = true;
    button.classList.add("busy");
    button.setAttribute("aria-busy", "true");
    try {
      await send();
      toast(t(done));
      await load();
      card.inert = false;
      card.querySelector<HTMLButtonElement>("button:not(:disabled)")?.focus({ preventScroll: true });
    } catch (failure) {
      fail(reason(failure));
    } finally {
      card.inert = false;
      button.disabled = false;
      button.classList.remove("busy");
      button.removeAttribute("aria-busy");
    }
  }

  function edit(old?: OwnerIcon): void {
    const name = h("input", { id: "button-icon-name", type: "text", dir: "ltr", value: old?.name ?? "",
      autocomplete: "off", autocapitalize: "off", spellcheck: "false", "aria-describedby": "button-icon-rules" });
    const file = h("input", { type: "file", accept: ".png,.svg,image/png,image/svg+xml" });
    const pick = h("label", { class: "button small file" }, t(old ? "buttonIconReplace" : "iconPick"), file);
    const preview = h("div", { class: "row wrap icon-row", "aria-live": "polite" });
    const save = h("button", { type: "submit", class: "primary" }, t("save"));
    let tint = old?.tint ?? true;
    let drawing = old ? savedDrawing(old.url) : null;
    let selected: File | undefined;
    let automatic = "";
    const clear = smallButton(t("buttonIconClear"), () => { file.value = ""; void select(); });

    function paint(): void {
      preview.replaceChildren();
      if (drawing) preview.append(iconSamples(drawing, tint));
      if (selected) preview.append(h("bdi", { class: "note" }, selected.name), clear);
      if (selected && !drawing && !save.disabled) preview.append(h("span", { class: "note" }, t("buttonIconComplex")));
    }

    async function select(): Promise<void> {
      const current = selected = file.files?.[0];
      error.textContent = "";
      drawing = null;
      save.disabled = false;
      if (!current) {
        drawing = old ? savedDrawing(old.url) : null;
        paint();
        return;
      }
      if (!old && (!name.value || name.value === automatic)) name.value = automatic = suggestedName(current.name);
      save.disabled = true;
      paint();
      if (current.size > list.max_kb * 1024) return fail(t("fileTooBig"));
      if (!current.size || !/\.(svg|png)$/i.test(current.name)) return fail(t("buttonIconBad"));
      try {
        const next = await fileDrawing(current);
        if (selected !== current) return;
        drawing = next;
        save.disabled = false;
        paint();
      } catch (failure) {
        if (selected === current) fail(t(failure instanceof Error && failure.message === "unsafe_icon" ? "buttonIconUnsafe" : "buttonIconBad"));
      }
    }
    paint();
    file.addEventListener("change", select);
    const choice = (value: boolean) => choiceCard("button-icon-colour", String(value), tint === value,
      t(value ? "buttonIconTint" : "buttonIconOwn"), "", null, () => { tint = value; paint(); });

    async function submit(event: Event): Promise<void> {
      event.preventDefault();
      if (save.disabled) return;
      const key = name.value;
      if (!validName(key)) return fail(t("buttonIconRules"));
      const rename = old && key !== old.name;
      if (rename && selected) return fail(t("buttonIconSeparate"));
      if ((!old || rename) && list.icons.some(icon => icon.name === key)) return fail(t("buttonIconTaken"));
      const picture = selected;
      if (picture) {
        if (old && !await ask(t, t("buttonIconConfirm").replace("{name}", old.name), "buttonIconReplace")) return;
        await change(save, () => api.uploadButtonIcon(id, key, picture, tint, !!old), "iconSaved");
      } else if (old) {
        if (!rename && tint === old.tint) return show();
        if (rename && !await ask(t, t("buttonIconRename"), "rename")) return;
        await change(save, () => api.editButtonIcon(id, old.name, {
          ...(rename ? { name: key } : {}), ...(tint !== old.tint ? { tint } : {}),
        }), "iconSaved");
      } else fail(t("buttonIconChoose"));
    }
    const cancel = h("button", { type: "button", class: "cancel", onclick: () => {
      show();
      card.querySelector<HTMLButtonElement>(".new")?.focus({ preventScroll: true });
    } }, t("cancel"));
    const input = field(name.id, t("buttonIconName"), name);
    input.append(h("p", { id: "button-icon-rules", class: "note" }, t("buttonIconRules")));
    show(h("form", { class: "column", onsubmit: submit },
      h("div", { class: "row wrap icon-row" }, pick, preview),
      ...(old ? [h("p", { class: "note" }, t("buttonIconKeep"))] : []),
      input, h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("buttonIconLook") }, choice(true), choice(false)),
      error, h("div", { class: "row wrap end" }, cancel, save)));
    (old ? name : file).focus();
  }

  void load();
  return card;
}
