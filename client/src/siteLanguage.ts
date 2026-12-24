// CLI-206: a link of Dalan to a passkey page of a site (SITE-75) carries the language the user sees here: a site is another host, so
// it cannot read the choice kept on this one.
import type { Site } from "./api.ts";
import type { Lang } from "./i18n.ts";

/** The address with `lang`, before any "#" (a one-time link has its token there). */
export function withLanguage(address: string, lang: Lang): string {
  const url = new URL(address);
  url.searchParams.set("lang", lang);
  return url.href;
}

/** Opens a passkey site in this language; a browser with a session goes straight in. */
export function consoleOpenUrl(siteUrl: string, lang: Lang): string {
  return withLanguage(`${siteUrl.replace(/\/+$/, "")}/.dalan/passkey/open`, lang);
}

/** CLI-181, SITE-61: the device page of a passkey site: a device with the passkey shows the QR for a new device there. */
export function devicePageUrl(siteUrl: string, lang: Lang): string {
  return withLanguage(`${siteUrl.replace(/\/+$/, "")}/.dalan/passkey/device`, lang);
}

/** The address a link to the user's own site opens: any other site than a passkey one stays as it is. */
export function siteOpenUrl(site: Pick<Site, "url" | "login_mode">, lang: Lang): string {
  return site.login_mode === "passkey" ? consoleOpenUrl(site.url, lang) : site.url;
}

/**
 * The way back from "Log in with Dalan". Only Dalan's own callback on a site host takes the language, and only one the person chose
 * here: Dalan starts in Persian for everyone. Any other app's address is not ours to change.
 */
export function wayBack(redirect: string, chosen: Lang | null): string {
  return chosen !== null && new URL(redirect).pathname === "/.dalan/callback" ? withLanguage(redirect, chosen) : redirect;
}
