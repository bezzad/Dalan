// CLI-111: the site guide (/guide/site) and the bot guide (/guide/bot) as setup flows: pick a device or a library, add
// the key or the token, start it and watch it come online, then see its traffic or talk to it.
// CLI-147: both pick one of the builder's bots or sites from one list, or make a new one. CLI-148: a token or key fills
// every command after it. CLI-149: "With AI" gives the same bot or site to an AI assistant, with a ready prompt.
import { linkButton } from "./buttons.ts";
import { api, ApiError, type MySites, type Site } from "./api.ts";
import { errorText } from "./app.ts";
import { defaultSiteName, serviceCommands } from "./appGuide.ts";
import { ask } from "./ask.ts";
import { h } from "./dom.ts";
import { chooser, codeBox, command, flow, keepPlace, modeSwitch, picker, promptBox, readyView, trafficTable, waiting, type Choice, type FlowMode, type FlowStep } from "./flow.ts";
import type { Lang, TextKey } from "./i18n.ts";
import { botFace, glyph } from "./icon.ts";
import { statusLight, withLight } from "./light.ts";
import { commandPill, osPicker } from "./osPicker.ts";
import { builderView, guideToken, type BuilderBot, type BuilderState } from "./panels.ts";
import type { PublicNumbers } from "./pages.ts";
import {
  botPrompt, botSecretSetup, botService, botServiceCheck, devices, enableLinger, follower, guessDevice, guideQuery,
  keyCommands, sdks, siteCommands, siteName, sitePrompt, tokenCommands, webServiceExample, webServiceStart,
  type Device, type GuideKind,
} from "./setupFlow.ts";
import { toast } from "./toast.ts";

export interface FlowUser { name: string; username: string | null; builder: BuilderState; admin: boolean; has_phone: boolean }

export interface FlowContext {
  lang: Lang;
  t: (key: TextKey) => string;
  n: (value: number) => string;
  time: (date: string) => string;
  numbers: PublicNumbers;
  user: FlowUser | null;
  go: (path: string) => void;
  enter: () => void;
}

const deviceNote: Partial<Record<Device, TextKey>> = { pi: "piNote", windows: "windowsNote", docker: "dockerNote", kiri: "kiriNote" };

/** CLI-156: the guide shows only the newest requests; the app's page shows all the server keeps. */
export const guideRequests = 10;

const note = (text: string) => h("p", { class: "note" }, text);
const fail = (t: FlowContext["t"], surface?: HTMLElement) => (failure: unknown) => {
  if (surface && failure instanceof ApiError) surface.dataset.supportError = failure.code;
  toast(t(errorText(failure)), "error");
};

/** The systems a terminal line (a token or a key) is set on; Windows sets it in PowerShell (CLI-135). */
const shells: readonly Device[] = ["linux", "windows", "macos"];
function firstShell(): Device {
  const guessed = guessDevice(typeof navigator === "object" ? navigator.userAgent : "");
  return shells.includes(guessed) ? guessed : "linux";
}

/** CLI-147, CLI-149: what the address asks for, read once when the guide opens. */
function asked(kind: GuideKind): { name: string | null; mode: FlowMode } {
  return guideQuery(kind, typeof location === "object" ? location.search : "");
}

/** CLI-149: the mode goes into the address, so a reload or a shared link keeps it; the rest of the query stays. */
function keepMode(mode: FlowMode): void {
  const query = new URLSearchParams(location.search);
  if (mode === "ai") query.set("mode", "ai");
  else query.delete("mode");
  const text = query.toString();
  history.replaceState(history.state, "", `${location.pathname}${text ? `?${text}` : ""}${location.hash}`);
}

/** The page: the switch (CLI-149), then the numbered steps; a redraw never moves the part the person pressed in. */
function page(element: HTMLElement, t: FlowContext["t"], n: FlowContext["n"], mode: FlowMode, pick: (mode: FlowMode) => void, steps: FlowStep[]): void {
  keepPlace(element, () => element.replaceChildren(modeSwitch(t, mode, pick), flow(steps, n)));
}

/** CLI-147: a site's row: a globe with its light (green online, red offline), its name and address. */
export function siteChoice(t: FlowContext["t"], site: Site): Choice {
  return { id: site.name, name: site.name, note: site.url, face: withLight(h("span", { class: "avatar site-face", "aria-hidden": "true" }, glyph("globe")), statusLight(t, site)) };
}

/** CLI-111: the site flow for a logged-in builder (a visitor logs in first, CLI-66). */
export function siteFlow(context: FlowContext): HTMLElement {
  const { t, n, numbers, lang } = context;
  const element = h("div", { class: "flow-page" });
  const wanted = asked("site");
  let mode = wanted.mode;
  let device = guessDevice(typeof navigator === "object" ? navigator.userAgent : "");
  let shell = firstShell();
  let key: string | null = null;
  let mine: MySites | null = null;
  // CLI-147: a site's name, "new", or null while nothing is chosen.
  let chosen: string | null = null;
  // CLI-146: the site followed by the waiting box and the traffic table: only the chosen one or the name in the field.
  let followed = "";
  const port = 3000;

  // CLI-146: the new app's name; a new name needs no step here, the agent's first run claims it (SITE-03). Made once, so
  // what the builder typed stays when the device or the mode changes.
  const nameInput = h("input", { id: "flow-site-name", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "off", spellcheck: "false", placeholder: "myapp" });
  const nameNote = note("");
  const runBox = h("div", {});
  const keyBox = h("div", { class: "column" });
  const promptPart = h("div", { class: "column" });
  const name = () => chosen === "new" ? nameInput.value.trim().toLowerCase() : chosen ?? "";
  const shownName = () => siteName(name()) ? name() : "<name>";
  const address = () => `${mine?.scheme ?? "https"}://${name() || "myapp"}.${mine?.domain || "…"}`;
  const commands = () => siteCommands(device, numbers.site_url, mine?.tunnel_url ?? "", key ?? "<KEY>", port, shownName());
  const siteOf = (found: MySites | null) => found?.sites.find(site => site.name === followed) ?? null;

  const watch = (site: string) => waiting(t("waitingSite"), async () => {
    if (!site) return null;
    mine = await api.mySites();
    const online = mine.sites.find(each => each.name === site && each.online);
    if (!online) return null;
    return readyView([h("strong", { dir: "ltr" }, online.name), " · ", t("tunnelConnected")],
      linkButton(online.url, online.url, { external: true, small: true }));
  });
  const watchTraffic = () => trafficTable(t, context.time, n, async query => {
    const site = siteOf(mine);
    return site ? api.siteRequests(site.id, query) : { requests: [], older: false };
  }, guideRequests);
  // Kept across redraws, so their polling goes on when the device or the mode changes; made again when the site changes.
  let live = watch("");
  let traffic = watchTraffic();

  /** The parts that follow the name as it is typed, without a redraw that would take the focus. */
  function drawName(): void {
    element.dataset.supportApp = name();
    runBox.replaceChildren(command(commands().run, t));
    nameNote.textContent = t("siteNameNote").replace("{url}", address());
    // CLI-149: the key line and the prompt come with the first good name, as it is typed.
    keyBox.replaceChildren(...(siteName(name()) ? keyPart() : []));
    promptPart.replaceChildren(...(siteName(name())
      ? [promptBox(sitePrompt(lang, numbers.site_url, mine?.tunnel_url ?? "", address(), name()), t), note(t("aiPromptNote"))]
      : [note(t("aiChooseSiteFirst"))]));
  }

  function follow(): void {
    const next = siteName(name()) ? name() : "";
    if (next === followed) return;
    followed = next;
    live = watch(next);
    traffic = watchTraffic();
    draw();
  }

  nameInput.addEventListener("input", drawName);
  nameInput.addEventListener("change", follow);

  /** CLI-147: the list of the builder's apps and "New app"; with none, only the name field. */
  function pickPart(): (Node | string)[] {
    const sites = mine?.sites ?? [];
    const field = h("div", { class: "field" }, h("label", { for: "flow-site-name" }, t("siteName")), nameInput, nameNote);
    if (sites.length === 0) return [field];
    return [h("p", {}, t("siteChooseHint")), chooser(t("chooseSite"), sites.map(site => siteChoice(t, site)), t("newApp"), chosen, id => {
      chosen = id;
      if (id === "new") queueMicrotask(() => nameInput.focus({ preventScroll: true }));
      follow();
      draw();
    }), ...(chosen === "new" ? [field] : [])];
  }

  /** CLI-149: the key goes in DALAN_KEY; the prompt never holds it. */
  function keyPart(): (Node | string)[] {
    if (!key) return [h("p", {}, t("aiKeyText")), h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: makeKey }, t("makeKey")))];
    const lines = keyCommands(key);
    const windows = shell === "windows";
    return [osPicker(t, shells, shell, picked => {
      shell = picked;
      draw();
    }), commandPill(windows ? lines.windows : lines.unix, t, { powershell: windows, secret: key }), note(t("aiKeyNote"))];
  }

  function draw(): void {
    drawName();
    if (mode === "ai") {
      page(element, t, n, mode, switchTo, [
        { title: t("aiStepPickSite"), body: pickPart() },
        { title: t("aiStepPrompt"), body: [keyBox, promptPart] },
        { title: t("aiStepWait"), body: [live] },
      ]);
      return;
    }
    const c = commands();
    const linux = device === "linux" || device === "pi";
    const container = device === "docker" || device === "kiri";
    const autoStart = c.keep
      ? [note(t("keepNote")), command(c.keep, t),
        ...(linux ? [note(t("agentBootCheck")), command("dalan service status", t)] : [command(serviceCommands.status, t)])]
      : [note(t(device === "kiri" ? "kiriKeepNote" : "dockerKeepNote")),
        ...(device === "docker" ? [codeBox("systemctl is-enabled docker.service\nsystemctl is-active docker.service", t)] : []),
        command(`${device} logs dalan`, t)];
    page(element, t, n, mode, switchTo, [
      { title: t("flowInstall"), body: [osPicker(t, devices, device, picked => {
        device = picked;
        draw();
      }), ...(deviceNote[device] ? [note(t(deviceNote[device]!))] : []),
        ...(linux ? [note(t("agentInstallOnly"))] : []), commandPill(c.install, t, { powershell: device === "windows" })] },
      { title: t("flowKey"), body: key
        ? [command(c.login, t, key), note(t("keyOnce"))]
        : [h("p", {}, t("flowKeyText")), h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: makeKey }, t("makeKey")))] },
      { title: t("flowStart"), body: [...pickPart(), runBox, note(t("portNote")), live] },
      { title: t("flowKeep"), id: "boot", body: [...autoStart,
        ...(device === "windows" ? [note(t("serviceWindowsNote"))] : []),
        note(t("siteWorkloadNote")),
        ...(linux || container ? [note(t("siteUnitNote")),
          command("mkdir -p ~/.config/systemd/user", t), command("~/.config/systemd/user/my-site.service", t),
          codeBox(webServiceExample, t), codeBox(webServiceStart, t)] : []),
        note(t("siteRebootCheck")), note(t("powerRestoreNote"))] },
      { title: t("flowTraffic"), body: [traffic, ...seeAll()] },
    ]);
  }

  /** CLI-156: the followed app's own page has all its kept requests. */
  function seeAll(): Node[] {
    const site = siteOf(mine);
    if (!site) return [];
    // docs/UI.md: a button, never a bare text link.
    return [h("div", { class: "row see-all" }, h("button", { type: "button", onclick: () => context.go(`/dashboard/apps/${site.name}`) }, t("trafficSeeAll")))];
  }

  function switchTo(next: FlowMode): void {
    mode = next;
    keepMode(next);
    draw();
  }

  async function makeKey(): Promise<void> {
    try {
      const made = await api.makeKey(`agent ${new Date().toISOString().slice(0, 10)}`);
      key = made.key;
      toast(t("loginKeyMade"));
      draw();
    } catch (failure) {
      fail(t, element)(failure);
    }
  }

  api.mySites().then(found => {
    mine = found;
    // CLI-147: a site named in the address is chosen; with no site, a new one with a name of their own (CLI-146).
    if (wanted.name && found.sites.some(site => site.name === wanted.name)) chosen = wanted.name;
    else if (found.sites.length === 0) {
      chosen = "new";
      if (!nameInput.value) nameInput.value = defaultSiteName(context.user ?? { username: null, name: "" });
    }
    draw();
    follow();
  }, () => {
    chosen = "new";
    draw();
  });
  draw();
  return element;
}

/** CLI-111: the bot flow, for everyone: a visitor sees every step, and the token step asks them to log in. */
export function botFlow(context: FlowContext): HTMLElement {
  const { t, n, numbers, user, lang } = context;
  const element = h("div", { class: "flow-page" });
  const wanted = asked("bot");
  let mode = wanted.mode;
  const libraries = sdks(numbers.bot_api_url);
  let sdk = libraries[0]!;
  // CLI-144: null while the list loads (no button then). No bot is chosen until the builder makes or picks one.
  let bots: BuilderBot[] | null = null;
  // CLI-147: a bot's id, "new", or null while nothing is chosen.
  let chosen: string | null = null;
  let token: string | null = null;
  let shell = firstShell();
  const builder = user !== null && builderView(user) === "bots";
  const bot = () => bots?.find(each => String(each.id) === chosen) ?? null;

  // CLI-147: the waiting box follows the chosen bot; another bot gets a new box, so an old "online" never stays.
  const live = follower(id => waiting(t("waitingBot"), async () => {
    if (chosen !== id) return null;
    const found = (await api.builderBots()).find(each => String(each.id) === id);
    if (!found?.online) return null;
    return readyView([h("strong", { dir: "ltr" }, `@${found.username}`), " ", t("isOnline")],
      linkButton(`/@${found.username}`, t("openChat"), { go: context.go, small: true, glyph: "chats" }));
  }));

  /** CLI-147: log in, become a builder, or the list of bots and "New bot", then the form or "Replace token". */
  function pickPart(): (Node | string)[] {
    if (!user) return [h("p", {}, t("tokenLogin")), h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: () => context.enter() }, t("login")))];
    if (!builder) return [h("p", {}, t("phoneRequired")), h("div", { class: "row" },
      h("button", { type: "button", class: "primary", onclick: () => context.go("/account/profile") }, t("verifyPhone")))];
    if (bots === null) return [h("p", { class: "note loading-note" }, t("loading"))];
    const list = bots.length === 0 ? [] : [h("p", {}, t("botChooseHint")),
      chooser(t("pickBot"), bots.map(each => ({ id: String(each.id), name: each.name, note: `@${each.username}`,
        face: withLight(botFace(each), statusLight(t, each)) })), t("newBot"), chosen, id => {
        chosen = id;
        token = null;
        if (id === "new") queueMicrotask(() => username.focus({ preventScroll: true }));
        draw();
      })];
    if (chosen === "new") return [...list, createForm];
    const current = bot();
    if (!current || token) return list;
    // CLI-144: an old token is never shown again; a new one stops the bot until it runs with it, so ask, in red.
    const name = `@${current.username}`;
    return [...list, h("p", {}, t("replaceTokenText").replaceAll("{name}", name)), h("div", { class: "row" },
      h("button", { type: "button", class: "danger", onclick: rotate }, t("replaceToken")))];
  }

  // CLI-135: the line that sets the token for the chosen system; Windows sets it in PowerShell.
  function tokenLines(shown: string, after: TextKey): (Node | string)[] {
    const lines = tokenCommands(shown);
    const windows = shell === "windows";
    return [osPicker(t, shells, shell, picked => {
      shell = picked;
      draw();
    }), commandPill(windows ? lines.windows : lines.unix, t, { powershell: windows, secret: shown }), note(t(after))];
  }

  // CLI-144: a new bot is made on the page, and its first token shows here; no other bot is touched. Made once, so
  // what the builder typed stays when another library or the mode is picked.
  const username = h("input", { id: "flow-bot-username", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "off", placeholder: "weather_bot", required: true });
  const botName = h("input", { id: "flow-bot-name", type: "text", dir: "auto", autocomplete: "off", required: true });
  const create = h("button", { type: "submit", class: "primary" }, t("createBot"));
  const createForm = h("form", {
    class: "flow-create",
    onsubmit: async (event: Event) => {
      event.preventDefault();
      create.disabled = true;
      try {
        const made = await api.createBot(username.value.trim().replace(/^@/, ""), botName.value.trim());
        // CLI-147: the new bot joins the list, chosen.
        bots = [...(bots ?? []), { id: made.id, username: made.username, name: made.name, created_at: new Date().toISOString(),
          online: false, slow: false, last_seen: null, suspended: false, icon_version: 0, showcase: null, private: false, site: null }];
        chosen = String(made.id);
        token = made.token;
        username.value = "";
        botName.value = "";
        toast(t("botMade"));
        draw();
      } catch (failure) {
        fail(t, element)(failure);
      } finally {
        create.disabled = false;
      }
    },
  },
  h("p", {}, t("tokenNoBot")),
  h("div", { class: "fields" },
    h("div", { class: "field" }, h("label", { for: "flow-bot-username" }, t("botUsername")), username, note(t("usernameNote"))),
    h("div", { class: "field" }, h("label", { for: "flow-bot-name" }, t("name")), botName)),
  h("div", { class: "row" }, create));

  function draw(): void {
    const current = bot();
    element.dataset.supportApp = current?.username ?? "";
    if (mode === "ai") {
      page(element, t, n, mode, switchTo, [
        { title: t("aiStepPickBot"), body: pickPart() },
        { title: t("aiStepPrompt"), body: current
          ? [...(token ? tokenLines(token, "aiTokenNote") : []),
            promptBox(botPrompt(lang, numbers.site_url, numbers.bot_api_url, current.username), t), note(t("aiPromptNote"))]
          : [note(t("aiChooseFirst"))] },
        { title: t("aiStepWait"), body: current ? [live(String(current.id))] : [note(t("aiChooseFirst"))] },
      ]);
      return;
    }
    const groups = [...new Set(libraries.map(each => each.language))].map(language => ({
      title: language, items: libraries.filter(each => each.language === language).map(each => ({ id: each.id, name: each.name })),
    }));
    const link = `${numbers.site_url}/@${current?.username ?? "your_bot"}`;
    page(element, t, n, mode, switchTo, [
      // CLI-38: a Telegram bot moves with no code change, only the address and the token.
      { title: t("botFlowSdk"), body: [note(t("telegramMoveNote").replace("{api}", numbers.bot_api_url)), h("div", { class: "flow-pick" },
        picker(t("pickSdk"), groups, sdk.id, picked => {
          sdk = libraries.find(each => each.id === picked) ?? sdk;
          draw();
        }),
        h("div", { class: "pick-pane" }, command(sdk.install, t), note(t("sdkSave").replace("{file}", sdk.file)),
          codeBox(sdk.code, t)))] },
      { title: t("botFlowToken"), body: [...pickPart(), ...(token ? tokenLines(token, "tokenOnce") : [])] },
      { title: t("botFlowStart"), body: [command(sdk.run, t), ...(current ? [live(String(current.id))] : [])] },
      { title: t("botFlowTalk"), body: [command(link, t),
        note(t("talkNote").replace("{n}", n(numbers.update_expiry_seconds)))] },
      { title: t("botFlowKeep"), body: [note(t("keepBotNote")), note(t("botSecretNote")),
        codeBox(botSecretSetup, t), codeBox(botService(sdk.run), t), note(t("botLingerNote")),
        command('loginctl --no-ask-password enable-linger "$(id -un)"', t), command(enableLinger, t),
        codeBox(botServiceCheck, t), note(t("botRebootCheck")), note(t("powerRestoreNote"))] },
    ]);
  }

  function switchTo(next: FlowMode): void {
    mode = next;
    keepMode(next);
    draw();
  }

  async function rotate(): Promise<void> {
    const current = bot();
    // CLI-143: Dalan's own box; red, as the bot stops.
    if (!current || !await ask(t, t("replaceTokenConfirm").replaceAll("{name}", `@${current.username}`), "replaceToken", true)) return;
    try {
      token = (await api.rotateToken(current.id)).token;
      toast(t("tokenMade"));
      draw();
    } catch (failure) {
      fail(t, element)(failure);
    }
  }

  if (builder) {
    api.builderBots().then(found => {
      bots = found;
      // CLI-147: a bot named in the address is chosen, with the token its page just showed (CLI-148); with no bot, the form.
      const named = wanted.name ? found.find(each => each.username.toLowerCase() === wanted.name) : undefined;
      if (named) {
        chosen = String(named.id);
        token = guideToken.take(named.id)?.token ?? null;
      } else if (found.length === 0) chosen = "new";
      draw();
    }, () => {
      // A failed list still lets the builder make a new bot.
      bots = [];
      chosen = "new";
      draw();
    });
  }
  draw();
  return element;
}
