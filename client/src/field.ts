import { h } from "./dom.ts";
import { glyph } from "./icon.ts";

/** A labelled control. The label action, when present, stays alongside the label. */
export function field(id: string, label: string, input: Node, action: Node | null = null): HTMLElement {
  const name = h("label", { for: id }, label);
  return h("div", { class: "field" }, action ? h("div", { class: "field-head" }, name, action) : name, input);
}

/** CLI-132, CLI-207: an on/off switch drawn from a checkbox. */
export function switchInput(label: string, checked: boolean, disabled = false): HTMLInputElement {
  return h("input", { type: "checkbox", role: "switch", class: "switch", "aria-label": label, checked, disabled });
}

/** CLI-207: one bordered box with the number and its unit after it. */
export function amountField(input: HTMLInputElement, unit: string): HTMLElement {
  return h("label", { class: "amount" }, input, ...(unit ? [h("span", { class: "unit" }, unit)] : []));
}

export interface ChipsOptions {
  words: readonly string[];
  /** Splits what the person typed into words. */
  split: (text: string) => string[];
  /** The label of the field that adds a word. */
  label: string;
  add: string;
  remove: (word: string) => string;
  onchange: () => void;
}

/** CLI-207: a list of words as chips, each with a remove button, then a field that adds one (Enter or the button). */
export function chipsField(options: ChipsOptions): { element: HTMLElement; input: HTMLInputElement; words: () => string[] } {
  let words = [...options.words];
  const list = h("ul", { class: "chips" });
  const input = h("input", { type: "text", dir: "auto", autocomplete: "off", autocapitalize: "off", spellcheck: "false", "aria-label": options.label, placeholder: options.label });
  const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();
  const typed = () => options.split(input.value).filter((word, at, all) =>
    !words.some(other => same(other, word)) && all.findIndex(other => same(other, word)) === at);
  function draw(): void {
    list.replaceChildren(...words.map((word, at) => h("li", { class: "chip" }, h("bdi", {}, word),
      h("button", {
        type: "button", title: options.remove(word), "aria-label": options.remove(word),
        onclick: () => {
          words = words.filter(other => other !== word);
          draw();
          options.onchange();
          // The next chip keeps the keyboard's place.
          (list.querySelectorAll("button")[Math.min(at, words.length - 1)] ?? input).focus();
        },
      }, glyph("x")))));
    list.hidden = words.length === 0;
  }
  function add(): void {
    words.push(...typed());
    input.value = "";
    draw();
    options.onchange();
  }
  input.addEventListener("input", options.onchange);
  // With nothing typed Enter is the form's own Save.
  input.addEventListener("keydown", event => {
    if (event.key !== "Enter" || event.isComposing || !input.value.trim()) return;
    event.preventDefault();
    add();
  });
  draw();
  return {
    element: h("div", { class: "chips-field" }, list,
      h("div", { class: "row chips-add" }, input, h("button", { type: "button", onclick: () => { add(); input.focus(); } }, options.add))),
    input,
    // A word typed but not added yet counts too, so Save never drops it.
    words: () => [...words, ...typed()],
  };
}
