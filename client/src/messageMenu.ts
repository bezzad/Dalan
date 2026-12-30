// CLI-52, CLI-224: the small menu of one item (a message): a list of actions at the pointer. It stays inside the screen, the
// arrows walk its rows, and a press elsewhere, Tab, Esc or a scroll closes it. A step that removes something is last, in red.
import { h } from "./dom.ts";
import { glyph, type GlyphName } from "./icon.ts";
import { menuMargin } from "./menuFit.ts";

export interface MenuAction {
  label: string;
  run: () => void;
  /** Drawn at the row's end, so the words of every row start on one edge. */
  glyph?: GlyphName;
  danger?: boolean;
  disabled?: boolean;
}

export interface MessageMenu {
  element: HTMLElement;
  /** Opens at a point of the screen. `back` gives the focus back to the item; give it when the keyboard opened the menu. */
  open(actions: readonly MenuAction[], x: number, y: number, back?: () => void): void;
}

/** `scroller`: a scroll of it closes the menu, since the item moves away. */
export function messageMenu(scroller: HTMLElement): MessageMenu {
  const element = h("div", { class: "message-menu", role: "menu", hidden: true });
  let goBack: (() => void) | undefined;

  const close = () => {
    element.hidden = true;
    document.removeEventListener("pointerdown", away, true);
    scroller.removeEventListener("scroll", close);
  };
  const away = (event: Event) => { if (!element.contains(event.target as Node)) close(); };
  /** Before the action, so a question it asks gives the focus back to the item too. */
  const leave = () => { close(); goBack?.(); };

  element.addEventListener("contextmenu", event => event.preventDefault());
  element.addEventListener("keydown", event => {
    if (event.key === "Escape" || event.key === "Tab") {
      event.preventDefault();
      event.stopPropagation();
      return leave();
    }
    const rows = [...element.querySelectorAll<HTMLButtonElement>("button:enabled")];
    const at = rows.indexOf(document.activeElement as HTMLButtonElement);
    const to = event.key === "ArrowDown" ? at + 1 : event.key === "ArrowUp" ? at - 1 : event.key === "Home" ? 0 : event.key === "End" ? -1 : null;
    if (to === null) return;
    event.preventDefault();
    rows.at(to % rows.length)?.focus();
  });

  return {
    element,
    open(actions, x, y, back) {
      close();
      goBack = back;
      element.replaceChildren(...actions.map(action => h("button", {
        type: "button", role: "menuitem", class: action.danger ? "danger" : "", disabled: action.disabled === true,
        onclick: () => { leave(); action.run(); },
      }, h("span", {}, action.label), ...(action.glyph ? [glyph(action.glyph)] : []))));
      element.hidden = false;
      element.style.left = element.style.top = "0";
      const box = element.getBoundingClientRect();
      element.style.left = `${Math.max(menuMargin, Math.min(x, innerWidth - box.width - menuMargin))}px`;
      element.style.top = `${Math.max(menuMargin, Math.min(y, innerHeight - box.height - menuMargin))}px`;
      element.querySelector("button")?.focus();
      document.addEventListener("pointerdown", away, true);
      scroller.addEventListener("scroll", close);
    },
  };
}
