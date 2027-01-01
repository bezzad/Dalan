// CLI-229, CLI-230: update only the contents. The native control owns its action and focus.
import type { LoadedIcon } from "./buttonIcons.ts";
import { h } from "./dom.ts";
import type { ButtonLabel } from "./messages.ts";

export function buttonFace(control: HTMLElement, button: ButtonLabel, icon?: LoadedIcon, failed?: () => void): void {
  const { text, icon_only } = button;
  const mark = control.querySelector(".link-mark");
  const show = (...nodes: (Node | string)[]) => control.replaceChildren(...nodes, ...(mark ? [mark] : []));
  if (icon_only) {
    control.title = text;
    control.setAttribute("aria-label", text);
  }
  if (!icon) return show(text);

  let picture: HTMLElement;
  if (icon.tint) {
    picture = h("span", { class: "icon-mask" });
    picture.style.maskImage = `url("${icon.image.src}")`;
  } else {
    const image = icon.image.cloneNode() as HTMLImageElement;
    image.alt = "";
    image.onerror = () => {
      if (image.parentElement !== control) return;
      show(text);
      failed?.();
    };
    picture = image;
  }
  picture.classList.add("button-icon");
  picture.setAttribute("aria-hidden", "true");
  if (icon_only) {
    picture.classList.add("alone");
    show(picture);
  } else show(picture, h("span", { class: "button-label" }, text));
}
