// CLI-191: loaded only for the public login guide, after its short steps.
import { linkButton, smallButton } from "./buttons.ts";
import { codeBlock, tabbed } from "./codeView.ts";
import { h } from "./dom.ts";
import type { TextKey } from "./i18n.ts";
import { examplesAddress, exampleTabs, exampleText, loginDocs, type DocBlock } from "./loginDocs.ts";
import type { Lang } from "./pages.ts";
import { dataTable } from "./table.ts";

type Translate = (key: TextKey) => string;

function inline(text: string): (string | HTMLElement)[] {
  return text.split("`").map((part, index) => index % 2 ? h("code", { dir: "ltr" }, part) : part);
}

function examples(issuer: string, t: Translate): HTMLElement {
  const panel = h("div", { class: "login-examples" });
  async function load(): Promise<void> {
    panel.setAttribute("aria-busy", "true");
    try {
      const response = await fetch(examplesAddress);
      if (!response.ok) throw new Error(String(response.status));
      const files: Record<string, string> = await response.json();
      const samples = exampleTabs.map(({ name, file }) => ({ name, code: exampleText(files[file]!, issuer) }));
      panel.replaceChildren(...tabbed(samples, t));
    } catch {
      panel.replaceChildren(h("p", { role: "alert" }, t("failed")), smallButton(t("supportRetry"), load));
    } finally {
      panel.removeAttribute("aria-busy");
    }
  }
  void load();
  return panel;
}

export function loginReference(lang: Lang, issuer: string, t: Translate): HTMLElement {
  const sections = loginDocs(lang, issuer);
  const contents = lang === "fa" ? "فهرست راهنمای ورود" : "Sign in with Dalan reference";
  function render(block: DocBlock): HTMLElement {
    switch (block.kind) {
      case "p": return h("p", {}, ...inline(block.text));
      case "steps":
      case "list": return h(block.kind === "steps" ? "ol" : "ul", {}, ...block.items.map(text => h("li", {}, ...inline(text))));
      case "code": return codeBlock(block.code, t);
      case "table": return dataTable(block.label, block.head, h("tbody", {},
        ...block.rows.map(row => h("tr", {}, ...row.map(cell => h("td", {}, ...inline(cell)))))));
      case "examples": return examples(issuer, t);
    }
  }
  return h("div", { class: "login-reference" },
    h("nav", { id: "reference", class: "card login-index", "aria-label": contents },
      h("h3", {}, contents),
      h("ol", {}, ...sections.map(({ id, title }) => h("li", {}, h("a", { class: "nav", href: "#" + id }, title))))),
    ...sections.map(({ id, title, blocks }) => h("section", { id, class: "card" },
      h("h3", {}, title), ...blocks.map(render),
      linkButton("#reference", lang === "fa" ? "فهرست" : "Contents", { small: true }))));
}
