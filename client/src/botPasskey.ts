// REL-69 to REL-72, CLI-187 to CLI-189: Login with Passkey of a private bot. The check runs on the owner's console site
// (SITE-64) and comes back to this app with "#passkey=<code>" in the address. The pure parts are tested without a browser.
import { api } from "./api.ts";
import type { Lang } from "./i18n.ts";
import { withLanguage } from "./siteLanguage.ts";

/** What the page asked for before it went to the console site. */
export type PasskeyAction = "on" | "off" | "public" | "chat";

const PendingKey = "dalan.botPasskey";
const Actions: readonly PasskeyAction[] = ["on", "off", "public", "chat"];

/** The part of the Storage API that is used, so a test can stand in for it. */
/** CLI-187: why the Passkey switch is locked: a public bot first, then no console site; null when it can change. */
export function passkeyLock(bot: { private: boolean; passkey: boolean; passkey_site: string | null }): "public" | "noSite" | null {
  if (bot.passkey) return null;
  if (!bot.private) return "public";
  return bot.passkey_site ? null : "noSite";
}

export type PendingStore = Pick<Storage, "getItem" | "setItem" | "removeItem">;

/** The one-time code of an address's "#passkey=<code>" (SITE-65: base64url, 43 characters), or null. */
export function codeIn(hash: string): string | null {
  const match = /^#passkey=([A-Za-z0-9_-]{20,100})$/.exec(hash);
  return match?.[1] ?? null;
}

/** CLI-188: takes the code out of the address at once, so Back, a reload or a shared link never holds it. */
export function takeCode(): string | null {
  const code = codeIn(location.hash);
  if (location.hash.startsWith("#passkey=")) history.replaceState(history.state, "", location.pathname + location.search);
  return code;
}

export function keepPending(store: PendingStore, botId: number, action: PasskeyAction): void {
  store.setItem(PendingKey, JSON.stringify({ bot: botId, action }));
}

/** What was asked for this bot before the check, read once; null for another bot or nothing. */
export function takePending(store: PendingStore, botId: number): PasskeyAction | null {
  const text = store.getItem(PendingKey);
  store.removeItem(PendingKey);
  try {
    const pending = JSON.parse(text ?? "null") as { bot?: unknown; action?: unknown } | null;
    return pending?.bot === botId && Actions.includes(pending.action as PasskeyAction) ? pending.action as PasskeyAction : null;
  } catch {
    return null;
  }
}

/** Goes to the check on the owner's console site; it comes back to the chat or to the bot's page. */
export async function goCheck(botId: number, action: PasskeyAction, lang: Lang): Promise<void> {
  const { url } = await api.botPasskeyCheck(botId, action === "chat" ? "chat" : "settings");
  keepPending(sessionStorage, botId, action);
  location.assign(withLanguage(url, lang));
}
