// CLI-192, CLI-197: sign-in integrations and site and game previews share one public catalog.
import { linkButton } from "./buttons.ts";
import { h } from "./dom.ts";
import type { AccountPolicy, MethodPolicy } from "./oauthPolicy.ts";
import type { Lang } from "./pages.ts";

type Copy = { line: string; use: string; note: string };
type Listing = { published: boolean; host: string };
type Preview = Listing & Record<Lang, { name: string; line: string; alt: string }> & {
  kind: "site" | "game"; image: string;
};
type Integration = Listing & Record<Lang, Copy> & {
  kind?: "integration"; name: string; logo: string;
  account: AccountPolicy; method: MethodPolicy; section: string;
};

export async function showBuilt(target: HTMLElement, lang: Lang, go: (href: string) => void): Promise<void> {
  const response = await fetch("/built-with-dalan.json");
  if (!response.ok) return;
  const entries: (Preview | Integration)[] = await response.json();
  const published = entries.filter(entry => entry.published === true && /^[\w.-]+$/.test(entry.host));
  const fa = lang === "fa";
  const previews = published.filter((entry): entry is Preview =>
    (entry.kind === "site" || entry.kind === "game") && /^\/showcase\/[\w-]+\.webp$/.test(entry.image));
  for (const [kind, title] of [["site", fa ? "سایت‌ها" : "Sites"], ["game", fa ? "بازی‌ها" : "Games"]] as const) {
    const items = previews.filter(entry => entry.kind === kind);
    if (!items.length) continue;
    target.append(h("section", { class: `showcase-cards showcase-${kind}s` }, h("h2", {}, title),
      ...items.map(item => {
        const copy = item[lang];
        const button = linkButton("https:" + "//" + item.host,
          kind === "game" ? (fa ? "شروع بازی" : "Play") : item.host, { external: true });
        // The words of a game's button follow the page's direction; only an address reads left to right.
        if (kind === "game") button.removeAttribute("dir");
        return h("article", { class: "card" },
          h("img", { src: item.image, alt: copy.alt, width: "1088", height: "600" }),
          h("div", { class: "column" }, h("h3", {}, h("bdi", {}, copy.name)), h("p", {}, copy.line), button));
      })));
  }

  const shown = published.filter((entry): entry is Integration => (entry.kind === undefined || entry.kind === "integration")
    && /^\/[\w-][\w./-]*$/.test(entry.logo) && !entry.logo.includes("..") && /^[a-z-]+$/.test(entry.section));
  if (!shown.length) return;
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
