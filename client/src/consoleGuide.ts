// CLI-162, CLI-180, CLI-182: the console guide (/guide/console): pick the system and install the agent, a key, a name and the one command
// `dalan console setup` (CON-28), the passkey, then a live box with "Open console" when the console site is online.
import { api, type MySites, type Site } from "./api.ts";
import { errorText } from "./app.ts";
import { installCommands, loginCommand } from "./appGuide.ts";
import { h } from "./dom.ts";
import { command, flow, keepPlace, readyView, waiting } from "./flow.ts";
import type { TextKey } from "./i18n.ts";
import { glyph } from "./icon.ts";
import { commandPill, osPicker } from "./osPicker.ts";
import { guessDevice, siteName, type Device } from "./setupFlow.ts";
import { toast } from "./toast.ts";

type T = (key: TextKey) => string;

/** CLI-162: the console guide's address. */
export const consoleGuidePath = "/guide/console";

/** CLI-164: the names suggested for a console, in order: what it is, never the user's own name. */
export function consoleNameCandidates(count = 12): string[] {
  return ["console", "shell", "terminal", ...Array.from({ length: count - 3 }, (_, index) => `console${index + 2}`)];
}

/** CLI-164: a site with login mode passkey is the user's console (CON-28 makes it so). */
export function consoleSiteOf(mine: MySites | null): Site | null {
  return consoleSitesOf(mine)[0] ?? null;
}

/** CLI-181: every console of the user (the sites in mode passkey), for My consoles and the user menu. */
export function consoleSitesOf(mine: MySites | null): Site[] {
  return mine?.sites.filter(site => site.login_mode === "passkey") ?? [];
}

/** CLI-181, SITE-61: the device page of a passkey site: a device with the passkey shows the QR for a new device there. */
export function devicePageUrl(siteUrl: string): string {
  return `${siteUrl.replace(/\/+$/, "")}/.dalan/passkey/device`;
}

/** CLI-182, AGT-36: the command for a new device on the console's computer (it asks for the sudo password). */
export const passkeyLinkCommand = "dalan passkey link";

/** CLI-180, CON-84: the systems of the console guide's picker, like the site guide's; the console runs on each. */
export const consoleDevices: readonly Device[] = ["linux", "pi", "macos", "windows"];

/** CLI-180: the install line of a system (Windows: PowerShell) and the note above it. */
export function consoleInstall(siteUrl: string, device: Device): { code: string; powershell: boolean; note: TextKey } {
  const lines = installCommands(siteUrl);
  return device === "windows"
    ? { code: lines.windows, powershell: true, note: "consoleWindowsNote" }
    : { code: lines.unix, powershell: false, note: "consoleUserNote" };
}

/** CLI-180: the first system the picker shows: this browser's, when the guide has it. */
export function firstConsoleDevice(userAgent: string): Device {
  const guessed = guessDevice(userAgent);
  return consoleDevices.includes(guessed) ? guessed : "linux";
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
  let device = firstConsoleDevice(typeof navigator === "object" ? navigator.userAgent : "");
  const nameInput = h("input", {
    id: "console-name", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "off", spellcheck: "false",
    value: "console",
  });
  const nameNote = h("p", { class: "note" });
  const setupBox = h("div", {});
  const haveBox = h("div", {});
  const name = () => nameInput.value.trim().toLowerCase();
  const shownName = () => siteName(name()) ? name() : "<name>";
  const drawName = () => {
    nameNote.textContent = t("siteNameNote").replace("{url}", `${mine?.scheme ?? "https"}://${name() || "mypc"}.${mine?.domain || "…"}`);
    setupBox.replaceChildren(command(consoleSetupCommand(shownName()), t));
  };
  nameInput.addEventListener("input", drawName);

  // docs/UI.md: a button, never a bare text link; small inside a status box (CLI-174).
  const openButton = (url: string) => h("button", { type: "button", class: "primary small", onclick: () => window.open(url, "_blank", "noopener") },
    glyph("terminal"), h("span", {}, t("consoleOpen")));

  // Kept across redraws, so its polling goes on.
  const live = waiting(t("consoleWaiting"), async () => {
    if (!siteName(name())) return null;
    mine = await api.mySites();
    const site = mine.sites.find(each => each.name === name() && each.online);
    if (!site) return null;
    return readyView([h("strong", { dir: "ltr" }, site.name), " ", t("isOnline")], openButton(site.url));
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
    const install = consoleInstall(context.siteUrl, device);
    keepPlace(element, () => element.replaceChildren(haveBox, flow([
      { title: t("flowInstall"), body: [osPicker(t, consoleDevices, device, picked => {
        device = picked;
        draw();
      }), note(install.note), commandPill(install.code, t, { powershell: install.powershell })] },
      { title: t("flowKey"), body: key
        ? [command(mine?.tunnel_url ? loginCommand(key, mine.tunnel_url) : `dalan login ${key}`, t, key), note("keyOnce")]
        : [h("p", {}, t("flowKeyText")), h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: makeKey }, t("makeKey")))] },
      { title: t("consoleStepSetup"), body: [
        h("div", { class: "field" }, h("label", { for: "console-name" }, t("siteName")), nameInput, nameNote),
        note("consoleFolderNote"), setupBox, note("consoleSetupNote")] },
      { title: t("consoleStepPasskey"), body: [note("consolePasskeyNote")] },
      { title: t("consoleStepOpen"), body: [live] },
      // CLI-182: a passkey stays on the device that made it; another device comes from a device that has it, or the computer.
      { title: t("consoleStepDevice"), body: [note("consoleDeviceNote"), command(passkeyLinkCommand, t), note("consoleDeviceSudoNote")] },
    ], n)));
  }

  // CLI-164: the console the user has, else the first free name; the field is theirs to change after.
  async function start(found: MySites): Promise<void> {
    mine = found;
    const have = consoleSiteOf(found);
    if (have) {
      // A name the user already typed (the list can answer after that) stays theirs.
      if (nameInput.value === "console") nameInput.value = have.name;
      haveBox.replaceChildren(h("div", { class: have.online ? "waiting ready console-have" : "waiting console-have", role: "status" },
        readyView([t("consoleHave").replace("{name}", have.name), " ", t(have.online ? "consoleHaveOnline" : "consoleHaveOffline")],
          have.online ? openButton(have.url) : undefined)));
      return;
    }
    const free = await api.freeSiteNames(consoleNameCandidates()).catch(() => null);
    if (free && free[0] && nameInput.value === "console") nameInput.value = free[0];
  }

  api.mySites().then(found => start(found).then(draw, draw), () => draw());
  draw();
  return element;
}
