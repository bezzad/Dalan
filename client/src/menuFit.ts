// CLI-125: every drop-down menu opens inside the screen, in both directions.

export const menuMargin = 8;

/** How far to move a panel that spans left..right so it stays inside a screen this wide, with a margin on each side. */
export function fitShift(left: number, right: number, screen: number, margin = menuMargin): number {
  if (right - left > screen - 2 * margin) return margin - left;
  if (left < margin) return margin - left;
  if (right > screen - margin) return screen - margin - right;
  return 0;
}

/** Moves the panel of an open menu back inside the screen. */
export function fitPanel(menu: HTMLDetailsElement): void {
  const panel = menu.querySelector<HTMLElement>(":scope > .panel");
  if (!panel) return;
  panel.style.translate = "";
  if (!menu.open) return;
  const screen = document.documentElement.clientWidth;
  panel.style.maxWidth = `${screen - 2 * menuMargin}px`;
  const box = panel.getBoundingClientRect();
  const shift = fitShift(box.left, box.right, screen);
  if (shift !== 0) panel.style.translate = `${shift}px 0`;
}

/** Once per page: each menu that opens (and each open menu when the screen turns) is kept inside the screen. */
export function keepMenusInside(): void {
  document.addEventListener("toggle", event => {
    const target = event.target;
    if (target instanceof HTMLDetailsElement && target.classList.contains("menu")) fitPanel(target);
  }, true);
  window.addEventListener("resize", () => {
    for (const menu of document.querySelectorAll<HTMLDetailsElement>("details.menu[open]")) fitPanel(menu);
  });
}
