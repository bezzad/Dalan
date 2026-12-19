// CLI-192: only publish real integrations. Project images live under client/public.
import { linkButton } from "./buttons.ts";
import { h } from "./dom.ts";
import type { AccountPolicy, MethodPolicy } from "./oauthPolicy.ts";
import type { Lang } from "./pages.ts";

type Copy = { line: string; use: string; note: string };
type Entry = Record<Lang, Copy> & {
  published: boolean; name: string; logo: string; host: string;
  account: AccountPolicy; method: MethodPolicy; section: string;
};

export async function showBuilt(target: HTMLElement, lang: Lang, go: (href: string) => void): Promise<void> {
  const response = await fetch("/built-with-dalan.json");
  if (!response.ok) return;
  const entries: Entry[] = await response.json();
  const shown = entries.filter(entry => entry.published === true && /^\/[\w-][\w./-]*$/.test(entry.logo)
    && !entry.logo.includes("..") && /^[\w.-]+$/.test(entry.host) && /^[a-z-]+$/.test(entry.section));
  if (!shown.length) return;
  const fa = lang === "fa";
  target.append(h("section", { class: "built" }, h("h2", {}, fa ? "ساخته‌شده با دالان" : "Built with Dalan"),
    ...shown.map(entry => {
      const copy = entry[lang];
      const address = "https:" + "//" + entry.host;
      return h("article", { class: "card" },
        h("div", { class: "card-head" }, h("img", { src: entry.logo, alt: "", width: "40", height: "40" }),
          h("h3", { dir: "auto" }, entry.name)),
        h("p", {}, copy.line),
        h("dl", { class: "facts" },
          h("dt", {}, fa ? "کاربرد" : "Use case"), h("dd", {}, copy.use),
          h("dt", {}, fa ? "سیاست حساب" : "Account policy"), h("dd", {}, h("code", { dir: "ltr" }, entry.account)),
          h("dt", {}, fa ? "روش ورود" : "Authentication policy"), h("dd", {}, h("code", { dir: "ltr" }, entry.method))),
        h("p", {}, copy.note),
        h("div", { class: "row wrap" }, linkButton(address, address, { external: true }),
          linkButton("/guide/login#" + entry.section, fa ? "راهنمای ورود" : "Sign-in guide", { go })));
    })));
}
