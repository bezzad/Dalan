// CLI-162, CLI-180, CLI-182: the console guide (/guide/console): the whole way in as one setup flow, from the account to a checked
// installation, then the help and the questions. The words are in consoleGuideText.ts, the commands in appGuide.ts, the pictures in shots.ts.
import { api, type MySites, type Site } from "./api.ts";
import { errorText } from "./app.ts";
import { claudeTokenCommand, consoleSetupCommand, installCommands, loginCommand, passkeyLinkCommand, serviceCommands } from "./appGuide.ts";
import { linkButton } from "./buttons.ts";
import { consoleGuideText, type HelpItem } from "./consoleGuideText.ts";
import { h } from "./dom.ts";
import { besidePicture, command, flow, keepPlace, promptBox, readyView, stepNote, waiting, type FlowStep } from "./flow.ts";
import type { TextKey } from "./i18n.ts";
import { glyph } from "./icon.ts";
import { commandPill, osPicker } from "./osPicker.ts";
import type { Lang } from "./pages.ts";
import { builderView, type BuilderState } from "./panels.ts";
import { guessDevice, siteName, type Device } from "./setupFlow.ts";
import { deviceFrame, type ShotName } from "./shots.ts";
import { words } from "./story.ts";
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

/** CLI-180, CON-84: the systems of the console guide's picker, like the site guide's; the console runs on each. */
export const consoleDevices: readonly Device[] = ["linux", "pi", "macos", "windows"];

/** CLI-180: the install line of a system (Windows: PowerShell). */
export function consoleInstall(siteUrl: string, device: Device): { code: string; powershell: boolean } {
  const lines = installCommands(siteUrl);
  return device === "windows" ? { code: lines.windows, powershell: true } : { code: lines.unix, powershell: false };
}

/** CLI-180: the first system the picker shows: this browser's, when the guide has it. */
export function firstConsoleDevice(userAgent: string): Device {
  const guessed = guessDevice(userAgent);
  return consoleDevices.includes(guessed) ? guessed : "linux";
}

export interface ConsoleFlowContext {
  lang: Lang;
  t: T;
  n: (value: number) => string;
  siteUrl: string;
  /** The sites domain of the public settings, for the address of a visitor's name. */
  domain: string;
  user: { builder: BuilderState; admin: boolean; has_phone: boolean } | null;
  /** A visitor gets the login screen and comes back here (CLI-63). */
  enter: () => void;
  go: (path: string) => void;
}

/**
 * CLI-162: the whole way in, for everyone. A builder's name, key and live state fill the steps as they come; a visitor sees the same
 * steps, with the login where an account is needed.
 */
export function consoleFlow(context: ConsoleFlowContext): HTMLElement {
  const { lang, t, n, user } = context;
  const builder = user !== null && builderView(user) === "bots";
  const stage = h("div", { class: "flow-stage" });
  let mine: MySites | null = null;
  let key: string | null = null;
  let device = firstConsoleDevice(typeof navigator === "object" ? navigator.userAgent : "");
  const textNow = () => consoleGuideText[lang]({ windows: device === "windows", macos: device === "macos" });

  const nameInput = h("input", {
    id: "console-name", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "off", spellcheck: "false",
    value: "console",
  });
  const nameNote = h("p", { class: "note" });
  const setupBox = h("div", {});
  const helpSetupBox = h("div", {});
  const haveBox = h("div", {});
  const name = () => nameInput.value.trim().toLowerCase();
  const drawName = () => {
    nameNote.textContent = t("siteNameNote").replace("{url}", `${mine?.scheme ?? "https"}://${name() || "mypc"}.${mine?.domain || context.domain || "…"}`);
    for (const box of [setupBox, helpSetupBox]) box.replaceChildren(command(consoleSetupCommand(siteName(name()) ? name() : "<name>"), t));
  };
  nameInput.addEventListener("input", drawName);

  /** A sentence of the guide: code in backticks, and Latin names inside Persian isolated (docs/UI.md, "Language"). */
  const rich = (text: string) => text.split("`").flatMap((part, i) => i % 2 ? [h("code", { class: "inline", dir: "ltr" }, part)] : words(lang, part));
  const paragraph = (text: string) => h("p", {}, ...rich(text));
  const note = (text: string) => h("p", { class: "note" }, ...rich(text));

  // docs/UI.md: a button, never a bare text link; small inside a status box (CLI-174).
  const openButton = (url: string) => h("button", { type: "button", class: "primary small", onclick: () => window.open(url, "_blank", "noopener") },
    glyph("terminal"), h("span", {}, t("consoleOpen")));

  // The parts below are made once and kept across redraws: the live box goes on asking, and no picture loads twice.
  const live = builder ? [waiting(t("consoleWaiting"), async () => {
    if (!siteName(name())) return null;
    mine = await api.mySites();
    const site = mine.sites.find(each => each.name === name() && each.online);
    if (!site) return null;
    return readyView([h("strong", { dir: "ltr" }, site.name), " ", t("isOnline")], openButton(site.url));
  })] : [];
  const frames = new Map<ShotName, HTMLElement>();
  const withPicture = (shot: ShotName, ...body: (Node | string)[]) => {
    const frame = frames.get(shot) ?? deviceFrame(shot, lang);
    frames.set(shot, frame);
    return besidePicture(frame, ...body);
  };

  /** What a person with no key yet must do first: log in, or verify the number (AUTH-39). */
  const wayIn = () => h("div", { class: "row" }, user === null
    ? h("button", { type: "button", class: "primary", onclick: () => context.enter() }, t("login"))
    : h("button", { type: "button", class: "primary", onclick: () => context.go("/account/profile") }, t("verifyPhone")));

  async function makeKey(): Promise<void> {
    try {
      key = (await api.makeKey(`console ${new Date().toISOString().slice(0, 10)}`)).key;
      toast(t("loginKeyMade"));
      draw();
    } catch (failure) {
      toast(t(errorText(failure)), "error");
    }
  }

  function steps(): FlowStep[] {
    const text = textNow();
    const needs = (step: { needs?: string }) => step.needs ? [stepNote("needs", text.needs, rich(step.needs))] : [];
    const result = (step: { result: string }) => stepNote("result", text.result, rich(step.result));
    const { account, address, install, key: connect, setup, passkey, open, ai, secure, phone, project, check } = text;
    const line = consoleInstall(context.siteUrl, device);
    return [
      { title: account.title, body: [...account.text.map(paragraph),
        builder ? h("div", { class: "row" }, h("span", { class: "badge ok" }, text.ready)) : wayIn(), result(account)] },
      { title: address.title, body: [...address.text.map(paragraph),
        h("div", { class: "field" }, h("label", { for: "console-name" }, text.consoleName), nameInput, nameNote), result(address)] },
      { title: install.title, body: [...needs(install), osPicker(t, consoleDevices, device, picked => {
        device = picked;
        draw();
      }), ...install.text.map(paragraph), commandPill(line.code, t, { powershell: line.powershell }), result(install)] },
      { title: connect.title, body: [...needs(connect), ...connect.text.map(paragraph),
        ...(key ? [command(loginCommand(key, mine?.tunnel_url), t, key), note(text.keyNote)]
          : [builder ? h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: makeKey }, t("makeKey"))) : wayIn(),
            command(loginCommand("<key>"), t)]),
        result(connect)] },
      { title: setup.title, body: [...needs(setup), paragraph(setup.text[0]!), setupBox, ...setup.text.slice(1).map(paragraph), result(setup)] },
      { title: passkey.title, body: [withPicture("passkey-register", ...needs(passkey), ...passkey.text.map(paragraph), result(passkey))] },
      { title: open.title, body: [withPicture("passkey-login", ...needs(open), ...open.text.map(paragraph), ...live, result(open),
        ...(builder ? [note(text.addressLater), h("div", { class: "row" }, linkButton("/dashboard/consoles", t("myConsoles"), { go: context.go }))] : []))] },
      { title: ai.title, body: [
        withPicture("add-account", ...needs(ai), ...ai.text.map(paragraph), paragraph(ai.claude), command(claudeTokenCommand, t), paragraph(ai.codex)),
        withPicture("ai-accounts", paragraph(ai.after), result(ai), note(ai.local))] },
      { title: secure.title, body: [withPicture("network", ...needs(secure), ...secure.text.map(paragraph), result(secure))] },
      { title: phone.title, body: [withPicture("add-phone", ...needs(phone), ...phone.text.map(paragraph), result(phone),
        paragraph(phone.alone), command(passkeyLinkCommand, t))] },
      { title: project.title, body: [withPicture("new-project", ...needs(project), ...project.text.map(paragraph), result(project))] },
      { title: check.title, body: [
        withPicture("chat", h("h4", {}, check.chat.title), paragraph(check.chat.text), promptBox(check.chat.ask, t), result(check.chat)),
        withPicture("terminal", h("h4", {}, check.terminal.title), paragraph(check.terminal.text), command(serviceCommands.status, t), result(check.terminal))] },
    ];
  }

  function draw(): void {
    drawName();
    keepPlace(stage, () => stage.replaceChildren(haveBox, flow(steps(), n)));
  }

  /** One entry of the help or the questions, closed until it is pressed: the title, the message as the program prints it, the answer. */
  const helpItem = (item: HelpItem) => h("details", { class: "prefs-item help-item" },
    h("summary", {}, glyph("chevron"), h("span", {}, h("strong", {}, ...words(lang, item.title)),
      ...(item.quote ? [h("code", { class: "inline help-message", dir: "ltr" }, item.quote)] : []))),
    h("div", { class: "help-body" }, paragraph(item.text),
      ...(item.command === "setup" ? [helpSetupBox] : item.command ? [command(item.command, t)] : [])));
  const { helpTitle, help, questionsTitle, questions } = textNow();
  const helpCard = (title: string, items: HelpItem[]) => h("section", { class: "card guide-help" }, h("h3", {}, title), ...items.map(helpItem));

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

  draw();
  if (builder) api.mySites().then(found => start(found).then(draw, draw), () => {});
  return h("div", { class: "flow-page" }, stage, helpCard(helpTitle, help), helpCard(questionsTitle, questions));
}
