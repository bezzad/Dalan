// Pure logic of the account, builder and admin screens (CLI-23 to CLI-25), kept apart so tests run without a browser.

import { latinDigits } from "./digits.ts";
import type { ShowcaseEntry } from "./pages.ts";
import { unitName } from "./settings/units.ts";

export type BuilderState = "none" | "requested" | "approved" | "refused";

/**
 * CLI-23: what the account screen shows about building bots. A verified phone makes a builder with no request (AUTH-39);
 * a user with no phone must verify one first (CLI-34). CLI-84: a refused user sees why. "closed": a phone that is not a
 * builder, only while the admin has turned Identity:AutoBuilder off.
 */
export function builderView(user: { builder: BuilderState; admin: boolean; has_phone: boolean }): "phone" | "refused" | "closed" | "bots" {
  if (user.admin || user.builder === "approved") return "bots";
  if (!user.has_phone) return "phone";
  return user.builder === "refused" ? "refused" : "closed";
}

/** CLI-30: the account screen shows the access keys and the ready prompt only to an approved builder or an admin. */
export function keysShown(user: { builder: BuilderState; admin: boolean; has_phone: boolean }): boolean {
  return builderView(user) === "bots";
}

export interface BuilderBot {
  id: number;
  username: string;
  name: string;
  created_at: string;
  online: boolean;
  /** REL-33 */
  slow: boolean;
  last_seen: string | null;
  suspended: boolean;
  /** REL-51: 0 with no icon. */
  icon_version: number;
  /** REL-40: null when the bot is not in the showcase. */
  showcase: ShowcaseEntry | null;
  /** REL-64: only the builder finds and chats with a private bot. */
  private: boolean;
  /** REL-65: the builder's site this bot is linked to, or null. */
  site: string | null;
  /** REL-69: Login with Passkey is on. */
  passkey: boolean;
  /** REL-72: the owner's console site where the passkey check runs; null when there is none. */
  passkey_site: string | null;
}

/** CLI-155: "" (none) first, then each site name; the linked one is chosen, also when it is no longer in the list. */
export function siteChoices(sites: readonly { name: string }[], linked: string | null): { value: string; chosen: boolean }[] {
  const names = sites.map(site => site.name);
  if (linked && !names.includes(linked)) names.push(linked);
  return [{ value: "", chosen: !linked }, ...names.map(name => ({ value: name, chosen: name === linked }))];
}

/** CLI-187: the page's bot takes the server's whole answer, so `passkey_site` (sent only for a private bot) is not left behind. */
export function takeSaved<T extends object>(current: T, saved: T): T {
  return Object.assign(current, saved);
}

/** CLI-154: turning "Private" on stops other people's chats, so it asks first; turning it off does not. */
export function asksBeforePrivate(next: boolean): boolean {
  return next;
}

export type NewToken = { id: number; username: string; name: string; token: string };

/**
 * CLI-24 and CLI-49: carries a new token from the create form to its bot's page, in memory only.
 * Only that bot's page can take it, and only once: a reload or another bot's page never shows it.
 */
export class TokenHandOver {
  private waiting: NewToken | null = null;

  give(token: NewToken): void {
    this.waiting = token;
  }

  /** The token of this bot, once; null for any other bot. A token for another bot is dropped. */
  take(botId: number): NewToken | null {
    const token = this.waiting;
    this.waiting = null;
    return token?.id === botId ? token : null;
  }
}

/** CLI-148: a token a bot's page showed, for the bot guide opened from that page; kept in memory only. */
export const guideToken = new TokenHandOver();

/** CLI-49: the bot of a page address, by username, without regard to case. */
export function botByUsername<T extends { username: string }>(bots: T[], username: string): T | null {
  const wanted = username.toLowerCase();
  return bots.find(bot => bot.username.toLowerCase() === wanted) ?? null;
}

export type SettingKind = "number" | "switch" | "text";
/** ADM-19: how the page edits a text, or a number that is an id. */
export type SettingControl = "text" | "url" | "email" | "list" | "choice" | "flags" | "id";

export interface Setting {
  key: string;
  value: string;
  start: string;
  changed: boolean;
  kind: SettingKind;
  restart: boolean;
  /** ADM-19: the description; a setting without one shows its key. */
  group?: string;
  name?: Partial<Record<"fa" | "en", string>>;
  help?: Partial<Record<"fa" | "en", string>>;
  unit?: string;
  min?: number | null;
  max?: number | null;
  risky?: boolean;
  control?: SettingControl | null;
  /** The values of a `choice` or `flags`. */
  options?: { value: string; name: Record<"fa" | "en", string> }[] | null;
}

/** CLI-83: the readable name in the page language, else the key. */
export function settingName(setting: Setting, lang: "fa" | "en"): string {
  return setting.name?.[lang] || setting.name?.en || setting.key;
}

/** CLI-83: the search box keeps a row whose name (either language), key or help holds the words, without letter case. */
export function settingMatches(setting: Setting, words: string): boolean {
  const query = words.trim().toLowerCase();
  if (!query) return true;
  return [setting.key, setting.name?.fa, setting.name?.en, setting.help?.fa, setting.help?.en]
    .some(text => text?.toLowerCase().includes(query));
}

/** CLI-25: the value as the server stores it, or null when it does not fit the kind (same rule as ADM-07). */
export function cleanValue(kind: SettingKind, text: string): string | null {
  const value = text.trim();
  switch (kind) {
    case "number":
      return /^[0-9]+$/.test(value) && Number(value) >= 1 && Number(value) <= 2147483647 ? String(Number(value)) : null;
    case "switch":
      return value === "true" || value === "false" ? value : null;
    default:
      return text;
  }
}

/** CLI-207: the words of a stored list (`a,b`); a person may also type the Persian comma. */
export function listWords(text: string): string[] {
  return text.split(/[,،]/).map(word => word.trim()).filter(Boolean);
}

/**
 * CLI-207: what the person entered, as the server stores it; null when it is wrong. An amount takes Persian and Latin digits
 * and must be in its range (the server checks it again, ADM-19).
 */
export function settingEntry(setting: Setting, text: string): string | null {
  if (setting.kind === "number") {
    const value = cleanValue("number", latinDigits(text));
    return value !== null && Number(value) >= (setting.min ?? 1) && Number(value) <= (setting.max ?? 2147483647) ? value : null;
  }
  return setting.control === "list" || setting.control === "flags" ? listWords(text).join(",") : text.trim();
}

/** CLI-208: whether an entry differs from the saved value; a wrong entry differs unless it is the saved text itself. */
export function settingDiffers(setting: Setting, text: string): boolean {
  if (setting.kind === "number") return (settingEntry(setting, text) ?? latinDigits(text)) !== setting.value;
  return settingEntry(setting, text) !== settingEntry(setting, setting.value);
}

/** CLI-207: the choices of a `flags` setting as it is stored: in the order of its options, then words the page does not know. */
export function flagsValue(setting: Setting, chosen: readonly string[]): string {
  const known = (setting.options ?? []).map(option => option.value);
  return [...known.filter(value => chosen.includes(value)), ...chosen.filter(value => !known.includes(value))].join(",");
}

/** English for one of a unit: "1 day", "1 try", "1 address". */
function oneUnit(unit: string): string {
  return unit.replace(/ies$/, "y").replace(/sses$/, "ss").replace(/([^s])s$/, "$1");
}

/** CLI-207, CLI-208: a value in words of the page language: On, "180 days", "a, b"; never True, False or a comma-joined text. */
export function settingWords(setting: Setting, value: string, lang: "fa" | "en", words: { on: string; off: string; empty: string },
  number: (value: number) => string): string {
  if (setting.kind === "switch") return value.toLowerCase() === "true" ? words.on : words.off;
  if (value === "") return words.empty;
  if (setting.kind === "number") {
    if (setting.control === "id" || !Number.isInteger(Number(value))) return value;
    const unit = unitName(setting.unit ?? "", lang);
    return `${number(Number(value))} ${lang === "en" && value === "1" ? oneUnit(unit) : unit}`.trim();
  }
  const name = (word: string) => setting.options?.find(option => option.value === word)?.name[lang] ?? word;
  if (setting.control === "list" || setting.control === "flags") return listWords(value).map(name).join(lang === "fa" ? "، " : ", ");
  return name(value);
}

/** CLI-25: an access log time in UTC, for a letter to the police, like "2026-11-17 12:00:05 UTC". */
export function utc(iso: string): string {
  return new Date(iso).toISOString().replace("T", " ").replace(/\.\d+Z$/, " UTC");
}
