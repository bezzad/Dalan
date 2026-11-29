// CLI-128: the bot's status light on its icon: green online, orange slow, red offline (REL-33, REL-61).
import { h } from "./dom.ts";

export type LightState = "on" | "slow" | "off";

/** The light for a status; `slow` is only for an online bot. */
export function lightState(status: { online: boolean; slow?: boolean }): LightState {
  if (!status.online) return "off";
  return status.slow ? "slow" : "on";
}

export type LightKey = "lightOn" | "lightSlow" | "lightOff";

const keys: Record<LightState, LightKey> = { on: "lightOn", slow: "lightSlow", off: "lightOff" };

export interface StatusLight {
  element: HTMLElement;
  /** Shows the light of this status, with its words as label and title. */
  update(status: { online: boolean; slow?: boolean }): void;
}

/** A light; hidden until the first status when `status` is not given. */
export function statusLight(t: (key: LightKey) => string, status?: { online: boolean; slow?: boolean }): StatusLight {
  const element = h("span", { class: "light", role: "img", hidden: true });
  const update = (next: { online: boolean; slow?: boolean }) => {
    const state = lightState(next);
    element.setAttribute("class", `light ${state}`);
    element.setAttribute("aria-label", t(keys[state]));
    element.setAttribute("title", t(keys[state]));
    element.hidden = false;
  };
  if (status) update(status);
  return { element, update };
}

/** The bot's icon with its light at the bottom right. */
export function withLight(face: HTMLElement, light: StatusLight): HTMLElement {
  return h("span", { class: "face lit" }, face, light.element);
}

/** CLI-128: the new statuses change only what is drawn for the bots shown (their lights), by id. */
export function updateLights<T extends { id: number }>(updates: ReadonlyMap<number, (bot: T) => void>, bots: T[]): void {
  for (const bot of bots) updates.get(bot.id)?.(bot);
}

/** CLI-128: asks again every `seconds` while `element` is on the page, then stops. A failed call waits for the next. */
export function keepLightsLive<T extends { id: number }>(element: HTMLElement, seconds: number, statuses: () => Promise<T[]>,
  updates: () => ReadonlyMap<number, (bot: T) => void>): void {
  const timer = window.setInterval(() => {
    if (!element.isConnected) window.clearInterval(timer);
    else statuses().then(bots => updateLights(updates(), bots), () => {});
  }, seconds * 1000);
}
