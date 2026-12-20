// CLI-190 part 2, AUTH-56: the plain logic of a Login with Dalan app (one that is not a Dalan site): which return and
// logout addresses the server takes (the same test as the server's OAuthApps.IsValidAddress), the lines of an address box,
// the hosts people go back to, the scopes an app may allow, and an app as the client the rules card (oauthCard.ts) knows.
import type { AppDraft, LoginClient, OAuthApp } from "./api.ts";
import type { TextKey } from "./i18n.ts";

/** AUTH-56: the 16 random bytes after the prefix produce 22 base64url characters. */
export function isAppId(value: string): boolean {
  return /^dln_[A-Za-z0-9_-]{22}$/.test(value);
}

/** AUTH-42, AUTH-61, AUTH-62: the scopes Dalan knows, in the server's order; `openid` is always allowed. */
export const appScopes = ["openid", "profile", "email", "phone", "offline_access"] as const;
export type AppScope = (typeof appScopes)[number];

export const scopeTexts: Record<AppScope, TextKey> = {
  openid: "scopeOpenid", profile: "scopeProfile", email: "scopeEmail", phone: "scopePhone", offline_access: "scopeOffline",
};

/** ReturnAddress.IsPlain: printable ASCII with no space, `#`, `\`, quotes, angle brackets or braces. */
function plain(address: string): boolean {
  for (const c of address) {
    const code = c.charCodeAt(0);
    if (code <= 0x20 || code >= 0x7f || "\\#\"<>`{}|^".includes(c)) return false;
  }
  return true;
}

// Match the literal host before URL normalization (for example, 127.1 would turn into 127.0.0.1).
const loopback = /^http:\/\/(?:127\.0\.0\.1|\[::1\]|localhost)(?::(\d{1,5}))?(?:[/?]|$)/;

/**
 * AUTH-56: an address an app may register: `https://`, or `http://` on 127.0.0.1, [::1] or localhost (any port); no
 * `#part`, no user part, at most 2000 characters.
 */
export function isAppAddress(address: string): boolean {
  if (address.length === 0 || address.length > 2000 || !plain(address)) return false;
  let url: URL;
  try {
    url = new URL(address);
  } catch {
    return false;
  }
  if (url.username !== "" || url.password !== "" || url.hostname === "") return false;
  if (url.protocol === "https:") return /^https:\/\/[^/]/.test(address);
  const local = loopback.exec(address);
  if (!local) return false;
  const port = local[1];
  return port === undefined || (Number(port) >= 1 && Number(port) <= 65535);
}

/** The addresses of a box: one a line, trimmed, empty lines and repeats left out. */
export function addressLines(text: string): string[] {
  return [...new Set(text.split(/\r?\n/).map(line => line.trim()).filter(line => line !== ""))];
}

/** The first address of these lines the server would refuse, or null. */
export function wrongAddress(lines: string[]): string | null {
  return lines.find(line => !isAppAddress(line)) ?? null;
}

/** The hosts an app's logins go back to (scheme, host and port), each once, for "How to connect". */
export function appOrigins(app: Pick<OAuthApp, "redirect_uris">): string[] {
  return [...new Set(app.redirect_uris.map(address => {
    try {
      return new URL(address).origin;
    } catch {
      return address;
    }
  }))];
}

/** The chosen scopes in the server's order, `openid` always first. */
export function chosenScopes(chosen: Iterable<string>): AppScope[] {
  const set = new Set(chosen);
  return appScopes.filter(scope => scope === "openid" || set.has(scope));
}

/** True when the form's values differ from the saved app. */
export function draftChanged(app: OAuthApp, draft: AppDraft): boolean {
  const same = (a: string[], b: string[]) => a.length === b.length && a.every((value, index) => value === b[index]);
  return (app.name ?? "") !== draft.name || (app.description ?? "") !== draft.description
    || !same(app.redirect_uris, draft.redirect_uris) || !same(app.post_logout_redirect_uris, draft.post_logout_redirect_uris)
    || !same(chosenScopes(app.scopes), chosenScopes(draft.scopes));
}

/** An app as the client the rules card edits (the same rules doors as a site client, AUTH-56). */
export function asLoginClient(app: OAuthApp): LoginClient {
  return {
    client_id: app.client_id, created_at: app.created_at, return_origins: appOrigins(app),
    account_policy: app.account_policy, method_policy: app.method_policy, max_auth_age: app.max_auth_age, phone_allowed: app.phone_allowed,
    id_token_alg: app.id_token_alg,
  };
}
