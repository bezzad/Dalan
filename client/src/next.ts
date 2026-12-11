// CLI-63: the address a person came from, kept across the login (also across the GitHub round trip). Pure, so tests run without a browser.

const NextKey = "dalan.next";
/** The consent screen of Login with Dalan (AUTH-41) keeps its whole query, PKCE challenge and state too. */
const MaxLength = 2048;

/** CLI-63: the path when it stays on this site (one `/` at the start, nothing that can mean another host), else null. */
export function safeNext(raw: string | null | undefined): string | null {
  if (typeof raw !== "string" || raw.length === 0 || raw.length > MaxLength) return null;
  if (!raw.startsWith("/") || raw.startsWith("//") || raw.startsWith("/\\")) return null;
  // eslint-disable-next-line no-control-regex
  if (raw.includes("\\") || /[\u0000-\u001f\u007f]/.test(raw)) return null;
  return raw;
}

/** CLI-186: what `dalan.next` holds: the path and the time (ms) it ends. */
interface Kept { path: string; until: number }

/** CLI-63, CLI-186: keeps the path before the person leaves for GitHub or Google, for `seconds` only. Storage that fails keeps nothing. */
export function rememberNext(path: string, seconds: number, storage?: Storage, now = Date.now()): void {
  const safe = safeNext(path);
  if (!safe || !(seconds > 0)) return;
  try {
    (storage ?? sessionStorage).setItem(NextKey, JSON.stringify({ path: safe, until: now + seconds * 1000 } satisfies Kept));
  } catch {
    // Nothing to keep: the login then stays on the current address.
  }
}

/** CLI-186: the kept path while it has not ended, without taking it; null otherwise. */
export function peekNext(storage?: Storage, now = Date.now()): string | null {
  try {
    const kept = JSON.parse((storage ?? sessionStorage).getItem(NextKey) ?? "null") as Partial<Kept> | null;
    return kept && typeof kept.until === "number" && kept.until > now ? safeNext(kept.path) : null;
  } catch {
    return null;
  }
}

/** CLI-186: forgets the kept path (logout, a login error, a finished login). */
export function clearNext(storage?: Storage): void {
  try {
    (storage ?? sessionStorage).removeItem(NextKey);
  } catch {
    // Nothing kept.
  }
}

/** CLI-63, CLI-186: the kept path, once and only while it has not ended; it is cleared at the same time. */
export function takeNext(storage?: Storage, now = Date.now()): string | null {
  const kept = peekNext(storage, now);
  clearNext(storage);
  return kept;
}

/** CLI-68: a link to another address starts at the top, unless it names a #part. */
export function startsAtTop(path: string): boolean {
  return !path.includes("#");
}

/** CLI-63: the address someone asked for: `?next=` first, then the kept path; null when neither is accepted. */
export function askedNext(search: string, kept: string | null): string | null {
  return safeNext(new URLSearchParams(search).get("next")) ?? safeNext(kept);
}

/** AUTH-41: the consent screen; its query is the site's request, so a login there keeps it. */
export const authorizePath = "/oauth/authorize";

/** CLI-63: where a finished login goes: the asked address, else the current one (from `/` the landing page stays). */
export function loginTarget(pathname: string, search: string, kept: string | null): string {
  // A guide keeps its query too (CLI-149): the mode and the bot or site to choose.
  if (pathname === authorizePath) return pathname + search;
  if (pathname.startsWith("/guide/") && !askedNext(search, kept)) return safeNext(pathname + search) ?? pathname;
  return askedNext(search, kept) ?? (pathname === "" ? "/" : pathname);
}
