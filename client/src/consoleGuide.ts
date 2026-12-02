// CLI-162: the console guide (/guide/console): install the agent, a key, a name and the one command
// `dalan console setup` (CON-28), the passkey, then a live box with "Open console" when the console site is online.
import { api, type MySites } from "./api.ts";
import { errorText } from "./app.ts";
import { defaultSiteName, installCommands, loginCommand } from "./appGuide.ts";
import { h } from "./dom.ts";
import { command, flow, keepPlace, waiting } from "./flow.ts";
import type { TextKey } from "./i18n.ts";
import { glyph } from "./icon.ts";
import { commandPill } from "./osPicker.ts";
import { siteName } from "./setupFlow.ts";
import { toast } from "./toast.ts";

type T = (key: TextKey) => string;

/** CLI-162: the console guide's address. */
export const consoleGuidePath = "/guide/console";

/** CLI-162: a console site name for this user: their site name with "pc" (SITE-02: at most 20). */
export function consoleSiteName(user: { username: string | null; name: string }): string {
  return `${defaultSiteName(user).slice(0, 18)}pc`;
}

/** CON-28: the one command, run in the project's folder on the PC. */
export function consoleSetupCommand(name: string): string {
  return `dalan console setup --name ${name}`;
}

export interface ConsoleFlowContext {
  t: T;
  n: (value: number) => string;
  siteUrl: string;
  user: { username: string | null; name: string };
}

/** CLI-162: the steps for a logged-in builder; the name and the key fill the commands as they come. */
export function consoleFlow(context: ConsoleFlowContext): HTMLElement {
  const { t, n } = context;
  const element = h("div", { class: "flow-page" });
  let mine: MySites | null = null;
  let key: string | null = null;
  const nameInput = h("input", {
    id: "console-name", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "off", spellcheck: "false",
    value: consoleSiteName(context.user),
  });
  const nameNote = h("p", { class: "note" });
  const setupBox = h("div", {});
  const name = () => nameInput.value.trim().toLowerCase();
  const shownName = () => siteName(name()) ? name() : "<name>";
  const drawName = () => {
    nameNote.textContent = t("siteNameNote").replace("{url}", `${mine?.scheme ?? "https"}://${name() || "mypc"}.${mine?.domain || "…"}`);
    setupBox.replaceChildren(command(consoleSetupCommand(shownName()), t));
  };
  nameInput.addEventListener("input", drawName);

  // Kept across redraws, so its polling goes on.
  const live = waiting(t("consoleWaiting"), async () => {
    if (!siteName(name())) return null;
    mine = await api.mySites();
    const site = mine.sites.find(each => each.name === name() && each.online);
    if (!site) return null;
    // docs/UI.md: a button, never a bare text link.
    return h("span", { class: "ready-text" }, h("strong", { dir: "ltr" }, site.name), " ", t("isOnline"), " ",
      h("button", { type: "button", class: "primary", onclick: () => window.open(site.url, "_blank", "noopener") },
        glyph("terminal"), h("span", {}, t("consoleOpen"))));
  });

  async function makeKey(): Promise<void> {
    try {
      key = (await api.makeKey(`console ${new Date().toISOString().slice(0, 10)}`)).key;
      toast(t("loginKeyMade"));
      draw();
    } catch (failure) {
      toast(t(errorText(failure)), "error");
    }
  }

  function draw(): void {
    drawName();
    const note = (text: TextKey) => h("p", { class: "note" }, t(text));
    keepPlace(element, () => element.replaceChildren(flow([
      { title: t("flowInstall"), body: [note("consoleLinuxNote"), commandPill(installCommands(context.siteUrl).unix, t)] },
      { title: t("flowKey"), body: key
        ? [command(mine?.tunnel_url ? loginCommand(key, mine.tunnel_url) : `dalan login ${key}`, t, key), note("keyOnce")]
        : [h("p", {}, t("flowKeyText")), h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: makeKey }, t("makeKey")))] },
      { title: t("consoleStepSetup"), body: [
        h("div", { class: "field" }, h("label", { for: "console-name" }, t("siteName")), nameInput, nameNote),
        note("consoleFolderNote"), setupBox, note("consoleSetupNote")] },
      { title: t("consoleStepPasskey"), body: [note("consolePasskeyNote")] },
      { title: t("consoleStepOpen"), body: [live] },
    ], n)));
  }

  api.mySites().then(found => {
    mine = found;
    draw();
  }, () => draw());
  draw();
  return element;
}
