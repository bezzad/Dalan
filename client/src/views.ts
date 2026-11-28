// CLI-113: the client counts the pages it shows (ADM-23). Only the page's path goes: no cookie, no id, no query.
import { pageFor } from "./pages.ts";

/** The path to count: lower case, no query or #part, no trailing "/", digit parts as ":id", an unknown address as "/404". */
export function viewPath(address: string): string {
  const path = address.split(/[?#]/)[0]!.toLowerCase().replace(/\/+$/, "") || "/";
  if (pageFor(path, true) === "notFound") return "/404";
  return path.split("/").map(part => /^[0-9]+$/.test(part) ? ":id" : part).join("/");
}

/** Sends a view when the page differs from the last one counted; a redraw of the same page (a language switch) sends none. */
export function viewCounter(send: (path: string) => void): (address: string) => void {
  let last: string | null = null;
  return address => {
    const path = viewPath(address);
    if (path === last) return;
    last = path;
    send(path);
  };
}

/** No cookie and no waiting; a lost view never shows an error. */
export function sendView(path: string): void {
  void fetch("/api/views", {
    method: "POST", credentials: "omit", keepalive: true,
    headers: { "Content-Type": "application/json" }, body: JSON.stringify({ path }),
  }).catch(() => {});
}
