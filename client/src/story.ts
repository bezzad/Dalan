// CLI-204: a story that follows the scroll (docs/UI.md, "Scroll story"): the texts go by, and one phone beside them changes its picture in step.
// On a small screen, with reduced motion or with no script help, each step simply stands with its own picture. One set of elements does both.
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";
import type { Lang } from "./pages.ts";
import { deviceFrame, type ShotName } from "./shots.ts";

export type Tone = "green" | "blue" | "violet" | "amber";

export interface StoryStep {
  shot: ShotName;
  tone: Tone;
  label: string;
  title: string;
  text: string;
  points: readonly string[];
}

/** Latin names inside Persian text stand in <bdi> (docs/UI.md, "Language"), so a name at an edge never jumps to the other side. */
export function mixed(text: string): (Node | string)[] {
  return text.split(/([A-Za-z][A-Za-z0-9.]*(?: [A-Za-z][A-Za-z0-9.]*)*)/).filter(Boolean)
    .map(part => /^[A-Za-z]/.test(part) ? h("bdi", {}, part) : part);
}

/** The words in the page's language: Persian with its Latin names isolated, English as it is. */
export const words = (lang: Lang, text: string): (Node | string)[] => lang === "fa" ? mixed(text) : [text];

export function scrollStory(steps: readonly StoryStep[], lang: Lang): HTMLElement {
  const parts = steps.map((step, i) => h("article", { class: `story-step tone-${step.tone}${i === 0 ? " now" : ""}` },
    h("div", { class: "story-text" },
      h("span", { class: "label" }, step.label),
      h("h3", {}, ...words(lang, step.title)),
      h("p", {}, ...words(lang, step.text)),
      h("ul", { class: "ticks" }, ...step.points.map(point => h("li", {}, glyph("tick"), h("span", {}, ...words(lang, point)))))),
    deviceFrame(step.shot, lang)));
  const story = h("div", { class: "story-steps" }, ...parts);
  if (typeof IntersectionObserver !== "function") return story;

  // The step whose text crosses the middle of the screen is the one shown.
  story.classList.add("live");
  const watch = new IntersectionObserver(entries => {
    const middle = entries.find(entry => entry.isIntersecting)?.target.parentElement;
    if (middle) for (const part of parts) part.classList.toggle("now", part === middle);
  }, { rootMargin: "-50% 0px -50% 0px" });
  for (const part of parts) watch.observe(part.firstElementChild!);
  return story;
}
