// CLI-111: the site guide (/guide/site) and the bot guide (/guide/bot) as setup flows: pick a device or a library, add
// the key or the token, start it and watch it come online, then see its traffic or talk to it.
import { api, type MySites } from "./api.ts";
import { errorText } from "./app.ts";
import { defaultSiteName, serviceCommands } from "./appGuide.ts";
import { ask } from "./ask.ts";
import { h } from "./dom.ts";
import { codeBox, command, flow, picker, trafficTable, waiting, type FlowStep } from "./flow.ts";
import { botServiceCode } from "./guide.ts";
import type { Lang, TextKey } from "./i18n.ts";
import { commandPill, osPicker } from "./osPicker.ts";
import { builderView, type BuilderBot, type BuilderState } from "./panels.ts";
import type { PublicNumbers } from "./pages.ts";
import { devices, guessDevice, sdks, siteCommands, siteName, tokenCommands, type Device } from "./setupFlow.ts";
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

const note = (text: string) => h("p", { class: "note" }, text);
const fail = (t: FlowContext["t"]) => (failure: unknown) => toast(t(errorText(failure)), "error");

/** CLI-111: the site flow for a logged-in builder (a visitor logs in first, CLI-66). */
export function siteFlow(context: FlowContext): HTMLElement {
  const { t, n, numbers } = context;
  const element = h("div", { class: "flow-page" });
  let device = guessDevice(typeof navigator === "object" ? navigator.userAgent : "");
  let key: string | null = null;
  let mine: MySites | null = null;
  // CLI-146: the site followed by the waiting box and the traffic table: only the name in the field.
  let followed = "";
  const port = 3000;

  // CLI-146: the app's name. Empty for a builder with sites (none is chosen for them); a new name needs no step here,
  // the agent's first run claims it (SITE-03). Made once, so what the builder typed stays when the device changes.
  const nameInput = h("input", { id: "flow-site-name", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "off", spellcheck: "false", placeholder: "myapp" });
  const siteSelect = h("select", { id: "flow-site", dir: "ltr", "aria-label": t("chooseSite") });
  const nameNote = note("");
  const runBox = h("div", {});
  const name = () => nameInput.value.trim().toLowerCase();
  const commands = () => siteCommands(device, numbers.site_url, mine?.tunnel_url ?? "", key ?? "<KEY>", port, siteName(name()) ? name() : "<name>");
  const siteOf = (found: MySites | null) => found?.sites.find(site => site.name === followed) ?? null;

  const watch = (wanted: string) => waiting(t("waitingSite"), async () => {
    if (!wanted) return null;
    mine = await api.mySites();
    const site = mine.sites.find(each => each.name === wanted && each.online);
    if (!site) return null;
    return h("span", { class: "ready-text" }, h("strong", { dir: "ltr" }, site.name), " ", t("isOnline"), " ",
      h("a", { href: site.url, target: "_blank", rel: "noopener", dir: "ltr" }, site.url));
  });
  const watchTraffic = () => trafficTable(t, context.time, n, async after => {
    const site = siteOf(mine);
    return site ? api.siteRequests(site.id, after) : [];
  });
  // Kept across redraws, so their polling goes on when the device changes; made again when the name changes.
  let live = watch("");
  let traffic = watchTraffic();

  function drawRun(): void {
    runBox.replaceChildren(command(commands().run, t));
    nameNote.textContent = t("siteNameNote").replace("{url}", `${mine?.scheme ?? "https"}://${name() || "myapp"}.${mine?.domain || "…"}`);
    siteSelect.value = mine?.sites.some(site => site.name === name()) ? name() : "";
  }

  function follow(): void {
    const next = siteName(name()) ? name() : "";
    if (next === followed) return;
    followed = next;
    live = watch(next);
    traffic = watchTraffic();
    draw();
  }

  nameInput.addEventListener("input", drawRun);
  nameInput.addEventListener("change", follow);
  siteSelect.addEventListener("change", () => {
    if (!siteSelect.value) return;
    nameInput.value = siteSelect.value;
    drawRun();
    follow();
  });

  function nameStep(): (Node | string)[] {
    const sites = mine?.sites ?? [];
    return [h("div", { class: "field" }, h("label", { for: "flow-site-name" }, t("siteName")), nameInput, nameNote),
      ...(sites.length > 0 ? [siteSelect] : []), runBox, note(t("portNote")), live];
  }

  function draw(): void {
    const c = commands();
    drawRun();
    const steps: FlowStep[] = [
      { title: t("flowInstall"), body: [osPicker(t, devices, device, picked => {
        device = picked;
        draw();
      }), ...(deviceNote[device] ? [note(t(deviceNote[device]!))] : []), commandPill(c.install, t, { powershell: device === "windows" })] },
      { title: t("flowKey"), body: key
        ? [command(c.login, t, key), note(t("keyOnce"))]
        : [h("p", {}, t("flowKeyText")), h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: makeKey }, t("makeKey")))] },
      { title: t("flowStart"), body: nameStep() },
      { title: t("flowKeep"), body: c.keep
        ? [command(c.keep, t), note(t("keepNote")), ...(device === "windows" ? [note(t("serviceWindowsNote"))] : []),
          command(serviceCommands.status, t)]
        : [note(t(device === "kiri" ? "kiriKeepNote" : "dockerKeepNote"))] },
      { title: t("flowTraffic"), body: [traffic] },
    ];
    element.replaceChildren(flow(steps, n));
  }

  async function makeKey(): Promise<void> {
    try {
      const made = await api.makeKey(`agent ${new Date().toISOString().slice(0, 10)}`);
      key = made.key;
      toast(t("loginKeyMade"));
      draw();
    } catch (failure) {
      fail(t)(failure);
    }
  }

  api.mySites().then(found => {
    mine = found;
    siteSelect.replaceChildren(h("option", { value: "" }, t("chooseSite")),
      ...found.sites.map(site => h("option", { value: site.name }, site.name)));
    // CLI-146: only a builder with no site gets a name of their own; nothing is chosen for one with sites.
    if (found.sites.length === 0 && !nameInput.value) nameInput.value = defaultSiteName(context.user ?? { username: null, name: "" });
    draw();
    follow();
  }, () => draw());
  draw();
  return element;
}

/** CLI-111: the bot flow, for everyone: a visitor sees every step, and the token step asks them to log in. */
export function botFlow(context: FlowContext): HTMLElement {
  const { t, n, numbers, user } = context;
  const element = h("div", { class: "flow-page" });
  const libraries = sdks(numbers.bot_api_url);
  let sdk = libraries[0]!;
  // CLI-144: null while the list loads (step 2 has no button then). No bot is chosen until the builder makes or picks one.
  let bots: BuilderBot[] | null = null;
  let bot: { id: number; username: string } | null = null;
  let token: string | null = null;
  let useMine = false;
  const shells: readonly Device[] = ["linux", "windows", "macos"];
  const guessed = guessDevice(typeof navigator === "object" ? navigator.userAgent : "");
  let shell: Device = shells.includes(guessed) ? guessed : "linux";
  const builder = user !== null && builderView(user) === "bots";

  const live = waiting(t("waitingBot"), async () => {
    if (!bot) return null;
    const id = bot.id;
    const found = (await api.builderBots()).find(each => each.id === id);
    if (!found?.online) return null;
    return h("span", { class: "ready-text" }, h("strong", { dir: "ltr" }, `@${found.username}`), " ", t("isOnline"), " ",
      h("a", { href: `/@${found.username}`, onclick: (event: Event) => {
        event.preventDefault();
        context.go(`/@${found.username}`);
      } }, t("openChat")));
  });

  function tokenStep(): (Node | string)[] {
    if (!user) return [h("p", {}, t("tokenLogin")), h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: context.enter }, t("login")))];
    if (!builder) return [h("p", {}, t("phoneRequired")), h("div", { class: "row" },
      h("button", { type: "button", class: "primary", onclick: () => context.go("/account/profile") }, t("verifyPhone")))];
    if (bots === null) return [h("p", { class: "note loading-note" }, t("loading"))];
    const mine = bots;
    if (!useMine) {
      if (token) return tokenLines(token);
      return [createForm, ...(mine.length > 0 ? [h("div", { class: "row" },
        h("button", { type: "button", class: "use-bot", onclick: () => { useMine = true; draw(); } }, t("useMyBot")))] : [])];
    }
    // CLI-144: an existing bot only by choice; the list starts with no bot chosen.
    const select = h("select", { id: "flow-bot", dir: "ltr" }, h("option", { value: "" }, t("chooseBot")),
      ...mine.map(each => h("option", { value: String(each.id) }, `@${each.username}`)));
    select.value = bot ? String(bot.id) : "";
    select.addEventListener("change", () => {
      bot = mine.find(each => String(each.id) === select.value) ?? null;
      token = null;
      draw();
    });
    const choose = [h("label", { for: "flow-bot" }, t("pickBot")), select, h("div", { class: "row" },
      h("button", { type: "button", class: "new-bot", onclick: () => { useMine = false; bot = null; token = null; draw(); } }, t("newBot")))];
    if (!bot) return choose;
    if (token) return [...choose, ...tokenLines(token)];
    const name = `@${bot.username}`;
    return [...choose, h("p", {}, t("replaceTokenText").replaceAll("{name}", name)), h("div", { class: "row" },
      h("button", { type: "button", class: "danger", onclick: rotate }, t("replaceToken")))];
  }

  // CLI-135: the line that sets the token for the chosen system; Windows sets it in PowerShell.
  function tokenLines(shown: string): (Node | string)[] {
    const lines = tokenCommands(shown);
    const windows = shell === "windows";
    return [osPicker(t, shells, shell, picked => {
      shell = picked;
      draw();
    }), commandPill(windows ? lines.windows : lines.unix, t, { powershell: windows, secret: shown }), note(t("tokenOnce"))];
  }

  // CLI-144: a new bot is made on the page, and its first token shows here; no other bot is touched. Made once, so
  // what the builder typed stays when another library is picked.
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
        bot = { id: made.id, username: made.username };
        token = made.token;
        toast(t("botMade"));
        draw();
      } catch (failure) {
        fail(t)(failure);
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
    const groups = [...new Set(libraries.map(each => each.language))].map(language => ({
      title: language, items: libraries.filter(each => each.language === language).map(each => ({ id: each.id, name: each.name })),
    }));
    const link = `${numbers.site_url}/@${bot?.username ?? "your_bot"}`;
    const steps: FlowStep[] = [
      { title: t("botFlowSdk"), body: [h("div", { class: "flow-pick" },
        picker(t("pickSdk"), groups, sdk.id, picked => {
          sdk = libraries.find(each => each.id === picked) ?? sdk;
          draw();
        }),
        h("div", { class: "pick-pane" }, command(sdk.install, t), note(t("sdkSave").replace("{file}", sdk.file)),
          codeBox(sdk.code, t)))] },
      { title: t("botFlowToken"), body: tokenStep() },
      { title: t("botFlowStart"), body: [command(sdk.run, t), ...(bot ? [live] : [])] },
      { title: t("botFlowTalk"), body: [command(link, t),
        note(t("talkNote").replace("{n}", n(numbers.update_expiry_seconds)))] },
      { title: t("botFlowKeep"), body: [note(t("keepBotNote")), codeBox(botServiceCode, t)] },
    ];
    element.replaceChildren(flow(steps, n));
  }

  async function rotate(): Promise<void> {
    // CLI-143: Dalan's own box; red, as the bot stops.
    if (!bot || !await ask(t, t("replaceTokenConfirm").replaceAll("{name}", `@${bot.username}`), "replaceToken", true)) return;
    try {
      token = (await api.rotateToken(bot.id)).token;
      toast(t("tokenMade"));
      draw();
    } catch (failure) {
      fail(t)(failure);
    }
  }

  if (builder) {
    // A failed list still lets the builder make a new bot.
    api.builderBots().then(found => {
      bots = found;
      draw();
    }, () => {
      bots = [];
      draw();
    });
  }
  draw();
  return element;
}
