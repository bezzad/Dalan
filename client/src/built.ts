// CLI-197: the site and game previews come from the server (ADM-36), where the admin keeps them, with a
// picture for each language (CLI-213). CLI-192: the sign-in integrations are a file of the client.
import type { ShowcaseItem } from "./api.ts";
import { linkButton } from "./buttons.ts";
import { h } from "./dom.ts";
import type { AccountPolicy, MethodPolicy } from "./oauthPolicy.ts";
import type { Lang } from "./pages.ts";

type Copy = { line: string; use: string; note: string };
type Integration = Record<Lang, Copy> & {
  published: boolean; host: string; name: string; logo: string;
  account: AccountPolicy; method: MethodPolicy; section: string;
};

export async function showBuilt(target: HTMLElement, lang: Lang, go: (href: string) => void): Promise<void> {
  const [previewsAnswer, integrationsAnswer] = await Promise.all([fetch("/api/public/showcase"), fetch("/built-with-dalan.json")]);
  const fa = lang === "fa";
  const { entries } = previewsAnswer.ok ? await previewsAnswer.json() as { entries: ShowcaseItem[] } : { entries: [] };
  const previews = entries.filter(entry => /^https:\/\/[^/]/.test(entry.address)
    && /^\/api\/public\/showcase\/\d+\/picture\?v=\d+(&lang=(fa|en))?$/.test(entry[lang].picture));
  for (const [kind, title] of [["site", fa ? "سایت‌ها" : "Sites"], ["game", fa ? "بازی‌ها" : "Games"]] as const) {
    const items = previews.filter(entry => entry.kind === kind);
    if (!items.length) continue;
    target.append(h("section", { class: `showcase-cards showcase-${kind}s` }, h("h2", {}, title),
      ...items.map(item => {
        const copy = item[lang];
        const button = linkButton(item.address,
          kind === "game" ? (fa ? "شروع بازی" : "Play") : item.address.replace(/^https:\/\//, ""), { external: true });
        // The words of a game's button follow the page's direction; only an address reads left to right.
        if (kind === "game") button.removeAttribute("dir");
        return h("article", { class: "card" },
          h("img", { src: copy.picture, alt: copy.alt, width: "1088", height: "600" }),
          h("div", { class: "column" }, h("h3", {}, h("bdi", {}, copy.name)), h("p", {}, copy.line), button));
      })));
  }

  if (!integrationsAnswer.ok) return;
  const integrations: Integration[] = await integrationsAnswer.json();
  const shown = integrations.filter(entry => entry.published === true && /^[\w.-]+$/.test(entry.host)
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
