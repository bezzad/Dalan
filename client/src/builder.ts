// "My bots" (CLI-24, CLI-49): /bots is the list, /bots/new the create form, /bots/<username> one bot's own page.
import { backButton, linkButton, smallButton } from "./buttons.ts";
import { ApiError, api } from "./api.ts";
import { errorText, type App, type Screen } from "./app.ts";
import { codeBlock } from "./codeView.ts";
import { ask } from "./ask.ts";
import { h } from "./dom.ts";
import { ownerIconsCard } from "./ownerIcons.ts";
import { editIcon } from "./cropper.ts";
import { botFace, glyph } from "./icon.ts";
import { consoleGuidePath, consoleSiteOf } from "./consoleGuide.ts";
import { keepLightsLive, statusLight, withLight } from "./light.ts";
import { aiButton, docsMenu, emptyState, newButton, runItCard } from "./listPage.ts";
import { categoryName, showcaseStateName, type PublicNumbers } from "./pages.ts";
import { asksBeforePrivate, botByUsername, takeSaved, siteChoices, builderView, guideToken, TokenHandOver, type BuilderBot, type NewToken } from "./panels.ts";
import { guidePath } from "./setupFlow.ts";
import { goCheck, passkeyLock, takeCode, takePending } from "./botPasskey.ts";
import { field } from "./field.ts";
import { recoveryFile } from "./totp.ts";
import { toast } from "./toast.ts";

/** CLI-49: the token from the create form, for the new bot's page only. */
const handOver = new TokenHandOver();

function failedWith(app: App) {
  const t = app.language.t.bind(app.language);
  return (failure: unknown) => {
    toast(failure instanceof ApiError && failure.code === "bad_request" ? t("badBot") : t(errorText(failure)), "error");
  };
}

/** The page title row (docs/UI.md): Back, the title, then the main action. */
function titleRow(back: () => void, backText: string, title: string, ...action: HTMLElement[]): HTMLElement {
  return h("header", {}, backButton(backText, back), h("h1", {}, title), ...action);
}

/** CLI-23: for a user who is not a builder yet, the next step, right here (My bots and My apps). */
export function builderStep(app: App): HTMLElement {
  const t = app.language.t.bind(app.language);
  const view = builderView(app.user);
  const body = view === "phone"
    ? [h("p", { class: "note" }, t("phoneRequired")),
      h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: () => app.go("/account/profile") }, t("verifyPhone")))]
    : [h("p", { class: "note" }, view === "closed" ? t("builderClosed") : t("builderRefused"))];
  return h("section", { class: "card" }, h("h2", {}, t("building")), h("p", { class: "note" }, t("buildingNote")), ...body);
}

/** CLI-24, CLI-110: the list of my bots with "New bot" and Documentation, the empty state, or the next step for a user who cannot build yet. */
export function myBotsScreen(app: App): Screen {
  const t = app.language.t.bind(app.language);
  const failed = failedWith(app);
  const body = h("div", { class: "scroller" });
  const element = h("main", { class: "wide" });
  const back = () => app.go("/chats");
  const create = () => newButton(t("newBot"), () => app.go("/bots/new"));
  // CLI-150: the bot guide in its AI mode; the prompt is there, not here.
  const withAi = () => aiButton(t("withAi"), () => app.go(guidePath("bot", { mode: "ai" })));
  const docs = () => docsMenu("bots", t, path => app.go(path));

  if (builderView(app.user) !== "bots") {
    element.replaceChildren(titleRow(back, t("back"), t("myBots")), body);
    body.replaceChildren(builderStep(app));
    return { element };
  }
  element.replaceChildren(titleRow(back, t("back"), t("myBots")), body);
  // CLI-128: each bot's light and "online" or "last seen", by its id; they follow the bots while the list is shown.
  const lights = new Map<number, (bot: BuilderBot) => void>();
  keepLightsLive(element, app.statusRefreshSeconds, () => api.builderBots(), () => lights);
  // CLI-183: a builder with no console hears about it here, once, under the bots.
  const consoleCard = h("div", {});
  api.mySites().then(mine => {
    if (consoleSiteOf(mine)) return;
    consoleCard.replaceChildren(h("section", { class: "card column console-card" },
      h("h2", {}, t("consoleButton")),
      h("p", { class: "note" }, t("consoleCardText")),
      h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: () => app.go(consoleGuidePath) },
        glyph("terminal"), h("span", {}, t("installConsole"))))));
  }).catch(() => { /* no card: the bots still show */ });
  api.builderBots().then(bots => {
    if (bots.length === 0) {
      body.replaceChildren(emptyState("bots", t("botsEmptyTitle"), t("botsEmptyText"), create(), withAi(), docs()), consoleCard);
      return;
    }
    element.replaceChildren(titleRow(back, t("back"), t("myBots"), create(), withAi(), docs()), body);
    const row = (bot: BuilderBot) => {
      const light = statusLight(t, bot);
      const seen = h("span", { class: "note" }, app.language.seen(bot, new Date()));
      lights.set(bot.id, next => {
        light.update(next);
        seen.textContent = app.language.seen(next, new Date());
      });
      return [withLight(botFace(bot), light),
        h("div", { class: "who" }, h("strong", { dir: "auto" }, bot.name), h("span", { class: "note", dir: "ltr" }, `@${bot.username}`)),
        ...(bot.suspended ? [h("span", { class: "badge danger" }, t("suspended"))] : []),
        seen];
    };
    body.replaceChildren(h("section", { class: "card" }, h("ul", { class: "rows bot-list" }, ...bots.map(bot => h("li", {}, h("a", {
      class: "line",
      href: `/bots/${bot.username}`,
      onclick: event => {
        event.preventDefault();
        app.go(`/bots/${bot.username}`);
      },
    },
    ...row(bot)))))), consoleCard);
  }, failed);
  return { element };
}

/** CLI-50: a file picker that opens the icon editor and gives the icon, with a preview. */
function iconPicker(app: App, onIcon: (icon: Blob) => void): { input: HTMLInputElement; preview: HTMLElement } {
  const t = app.language.t.bind(app.language);
  const preview = h("span", { class: "icon-preview" });
  const input = h("input", { type: "file", accept: "image/png,image/jpeg,image/webp", "aria-label": t("iconPick") });
  input.addEventListener("change", async () => {
    const file = input.files?.[0];
    input.value = "";
    if (!file) return;
    const icon = await editIcon(t, file, app.maxBotIconKb);
    if (!icon) return;
    if (icon === "bad") {
      toast(t("badIcon"), "error");
      return;
    }
    // A canvas, not a blob: address: the page's CSP (SEC-04) allows images only from its own origin.
    const shown = await createImageBitmap(icon).catch(() => null);
    if (shown) {
      const face = h("canvas", { class: "avatar", width: String(shown.width), height: String(shown.height), "aria-hidden": "true" });
      face.getContext("2d")!.drawImage(shown, 0, 0);
      shown.close();
      preview.replaceChildren(face);
    }
    onIcon(icon);
  });
  return { input, preview };
}

/** CLI-24: the create form, then the new bot's page with its token. */
export function newBotScreen(app: App): Screen {
  const t = app.language.t.bind(app.language);
  const failed = failedWith(app);
  if (builderView(app.user) !== "bots") return myBotsScreen(app);

  let icon: Blob | null = null;
  const picker = iconPicker(app, picked => { icon = picked; });
  const username = h("input", { id: "new-bot", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "off", placeholder: "weather_bot", required: true });
  const name = h("input", { id: "new-bot-name", type: "text", dir: "auto", autocomplete: "off", required: true });
  const submit = h("button", { type: "submit", class: "primary" }, t("createBot"));
  const form = h("form", {
    class: "card create",
    onsubmit: async event => {
      event.preventDefault();
      submit.disabled = true;
      try {
        const made = await api.createBot(username.value.trim().replace(/^@/, ""), name.value.trim());
        // The bot exists now: a failed icon is only a toast, and can be set again on its page.
        if (icon) await api.setBotIcon(made.id, icon).catch(failed);
        handOver.give(made);
        toast(t("botMade"));
        app.go(`/bots/${made.username}`);
      } catch (failure) {
        failed(failure);
      } finally {
        submit.disabled = false;
      }
    },
  },
  h("div", { class: "fields" },
    h("div", { class: "field" }, h("label", { for: "new-bot" }, t("botUsername")), username, h("p", { class: "note" }, t("usernameNote"))),
    h("div", { class: "field" }, h("label", { for: "new-bot-name" }, t("name")), name)),
  h("div", { class: "field" }, h("label", {}, t("botIcon")), h("div", { class: "row icon-row" }, picker.preview, picker.input),
    h("p", { class: "note" }, t("botIconNote"))),
  h("div", { class: "row" }, submit));

  const element = h("main", { class: "wide" },
    titleRow(() => app.go("/bots"), t("back"), t("createBot")),
    h("div", { class: "scroller" }, form));
  queueMicrotask(() => username.focus());
  return { element };
}

/** CLI-49: one bot's own page. Every value on it is this bot's. */
export function botPageScreen(app: App, username: string): Screen {
  const t = app.language.t.bind(app.language);
  const failed = failedWith(app);
  const body = h("div", { class: "scroller" });
  const title = h("h1", { dir: "auto" }, `@${username}`);
  // CLI-110: no run guide on the page; Documentation points to the public one.
  const element = h("main", { class: "wide" },
    h("header", {}, backButton(t("back"), () => app.go("/bots")), title,
      docsMenu("bots", t, path => app.go(path))), body);

  let bot: BuilderBot | null = null;
  let token: NewToken | null = null;
  let settings: PublicNumbers | null = null;
  let categories: string[] = [];
  let icons: HTMLElement | undefined;
  let sites: { name: string }[] = [];
  // CLI-189: the recovery codes of Login with Passkey, shown once after it is turned on.
  let recovery: string[] | null = null;
  let lostOpen = false;
  // CLI-187: the code of a passkey check that came back to this page; out of the address at once.
  const passkeyCode = takeCode();

  Promise.all([api.builderBots(), api.publicSettings(), api.showcase(""), api.mySites().catch(() => null)]).then(([bots, numbers, showcase, mine]) => {
    sites = mine?.sites ?? [];
    bot = botByUsername(bots, username);
    token = bot ? handOver.take(bot.id) : null;
    settings = numbers;
    categories = showcase.categories;
    draw();
    if (bot && passkeyCode) void finishCheck(bot, passkeyCode);
  }, failure => {
    failed(failure);
    body.replaceChildren(h("p", { class: "error" }, t(errorText(failure))));
  });

  function draw(): void {
    if (!bot || !settings) {
      title.textContent = `@${username}`;
      body.replaceChildren(h("section", { class: "card" }, h("p", {}, t("botMissing")),
        h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: () => app.go("/bots") }, t("backToBots")))));
      return;
    }
    title.textContent = bot.name;
    const current = bot;
    icons ??= ownerIconsCard(app.language, current.id);
    body.replaceChildren(headCard(current), icons, linkCard(current, settings), privateCard(current),
      passkeyCard(current), siteCard(current), ...(token ? [tokenCard(token)] : []),
      runItCard(t, mode => openGuide(current, mode)), showcaseCard(current));
  }

  function headCard(current: BuilderBot): HTMLElement {
    const picker = iconPicker(app, async icon => {
      try {
        await api.setBotIcon(current.id, icon);
        current.icon_version += 1;
        toast(t("iconSaved"));
        draw();
      } catch (failure) {
        failed(failure);
      }
    });
    const nameLine = h("div", { class: "who" },
      h("strong", { dir: "auto" }, current.name),
      h("span", { class: "note", dir: "ltr" }, `@${current.username}`),
      h("span", { class: "note" }, app.language.seen(current, new Date())));
    return h("section", { class: "card bot-head" },
      h("div", { class: "line" }, withLight(botFace(current), statusLight(t, current)), nameLine,
        ...(current.suspended ? [h("span", { class: "badge danger" }, t("suspended"))] : [])),
      h("div", { class: "row wrap" },
        h("button", { type: "button", class: "small", onclick: event => rename(current, event.currentTarget as HTMLElement) }, t("rename")),
        h("label", { class: "button small file" }, t("iconPick"), picker.input),
        ...(current.icon_version > 0 ? [h("button", { type: "button", class: "small", onclick: () => void removeIcon(current) }, t("iconRemove"))] : []),
        h("button", { type: "button", class: "small", onclick: () => void rotate(current) }, t("newToken")),
        h("button", { type: "button", class: "small danger", onclick: () => void remove(current) }, t("delete"))),
      h("p", { class: "note" }, t("botIconNote")));
  }

  function linkCard(current: BuilderBot, numbers: PublicNumbers): HTMLElement {
    const link = `${numbers.site_url}/@${current.username}`;
    return h("section", { class: "card" },
      h("h2", {}, t("botLink")),
      h("div", { class: "row wrap" },
        h("code", { dir: "ltr", class: "link-text" }, link),
        h("button", { type: "button", class: "small", onclick: () => app.go(`/@${current.username}`) }, t("open")),
        h("button", {
          type: "button", class: "small", onclick: async () => {
            await navigator.clipboard.writeText(link);
            toast(t("copied"));
          },
        }, t("copy"))));
  }

  /** CLI-154: only the builder finds and chats with a private bot (REL-64). */
  function privateCard(current: BuilderBot): HTMLElement {
    const id = `private-${current.id}`;
    const box = h("input", { id, type: "checkbox", checked: current.private });
    box.addEventListener("change", async () => {
      const next = box.checked;
      box.disabled = true;
      try {
        if (asksBeforePrivate(next) && !await ask(t, t("privateConfirm"), "goOn")) {
          box.checked = !next;
          return;
        }
        // CLI-189: public turns Login with Passkey off too, so it asks and goes to the passkey check first.
        if (!next && current.passkey) {
          box.checked = true;
          if (await ask(t, t("passkeyPublicConfirm"), "goOn")) await goCheck(current.id, "public", app.language.current);
          return;
        }
        const saved = await api.setBotPrivate(current.id, next);
        takeSaved(current, saved);
        toast(t(next ? "privateOn" : "privateOff"));
        draw();
      } catch (failure) {
        box.checked = !next;
        failed(failure);
      } finally {
        box.disabled = false;
      }
    });
    return h("section", { class: "card column" },
      h("label", { class: "check", for: id }, box, h("span", {}, t("privateSwitch"))),
      h("p", { class: "note" }, t("privateNote")));
  }

  /** CLI-187: Login with Passkey: on and off go to the check on the owner's console site (SITE-64) and come back here. */
  function passkeyCard(current: BuilderBot): HTMLElement {
    const id = `passkey-${current.id}`;
    const lock = passkeyLock(current);
    const box = h("input", { id, type: "checkbox", checked: current.passkey, disabled: lock !== null });
    box.addEventListener("change", async () => {
      const next = box.checked;
      box.checked = !next;
      box.disabled = true;
      try {
        if (!next && !await ask(t, t("passkeyOffConfirm"), "goOn")) return;
        await goCheck(current.id, next ? "on" : "off", app.language.current);
      } catch (failure) {
        failed(failure);
      } finally {
        box.disabled = false;
      }
    });
    const parts: HTMLElement[] = [
      h("label", { class: "check", for: id }, box, h("span", {}, t("botPasskeySwitch"))),
      h("p", { class: "note" }, t("botPasskeyNote")),
    ];
    if (lock === "public") parts.push(h("p", { class: "note" }, t("passkeyMakePrivate")));
    if (lock === "noSite") {
      parts.push(h("p", { class: "note" }, t("passkeyNoSite")),
        linkButton(consoleGuidePath, t("passkeyGuide"), { go: app.go, small: true, glyph: "book" }));
    }
    if (recovery) parts.push(...recoveryCodes(recovery));
    else if (current.passkey) parts.push(lostOpen ? lostForm(current) : smallButton(t("passkeyLost"), () => { lostOpen = true; draw(); }));
    return h("section", { class: "card column" }, ...parts);
  }

  /** CLI-189: the recovery codes once, in two columns, with Copy, Download and Done (as CLI-92). */
  function recoveryCodes(codes: string[]): HTMLElement[] {
    const file = URL.createObjectURL(new Blob([recoveryFile(codes, t("recoveryCodesTitle"))], { type: "text/plain" }));
    return [
      h("h3", {}, t("recoveryCodesTitle")),
      h("p", { class: "note" }, t("passkeyRecoveryNote")),
      h("ol", { class: "recovery", dir: "ltr" }, ...codes.map(code => h("li", {}, h("code", {}, code)))),
      h("div", { class: "row wrap" },
        h("button", { type: "button", onclick: () => void navigator.clipboard.writeText(codes.join("\n")).then(() => toast(t("copied")), failed) }, t("copy")),
        h("a", { class: "button", href: file, download: "dalan-bot-recovery-codes.txt" }, t("download")),
        h("button", { type: "button", onclick: () => { URL.revokeObjectURL(file); recovery = null; draw(); } }, t("done"))),
    ];
  }

  /** CLI-189: a recovery code turns Login with Passkey off when the passkey is lost. */
  function lostForm(current: BuilderBot): HTMLElement {
    const input = h("input", { id: `recovery-${current.id}`, dir: "ltr", autocomplete: "off", spellcheck: "false" });
    const form = h("form", {
      class: "column",
      onsubmit: async (event: Event) => {
        event.preventDefault();
        try {
          const saved = await api.setBotPasskey(current.id, { on: false, recovery_code: input.value.trim() });
          Object.assign(current, saved.bot);
          lostOpen = false;
          toast(t("botPasskeyOff"));
          draw();
        } catch (failure) {
          failed(failure);
        }
      },
    }, field(input.id, t("passkeyRecoveryLabel"), input),
    h("div", { class: "row" }, h("button", { type: "submit" }, t("passkeyOffAction")),
      h("button", { type: "button", onclick: () => { lostOpen = false; draw(); } }, t("cancel"))));
    queueMicrotask(() => input.focus({ preventScroll: true }));
    return form;
  }

  /** CLI-187, CLI-189: the check came back with its code: do what the page asked for before it left. */
  async function finishCheck(current: BuilderBot, code: string): Promise<void> {
    const action = takePending(sessionStorage, current.id);
    try {
      if (action === "on") {
        const saved = await api.setBotPasskey(current.id, { on: true, code });
        Object.assign(current, saved.bot);
        recovery = saved.recovery_codes ?? null;
        toast(t("botPasskeyOn"));
      } else if (action === "off") {
        Object.assign(current, (await api.setBotPasskey(current.id, { on: false, code })).bot);
        toast(t("botPasskeyOff"));
      } else if (action === "public") {
        Object.assign(current, await api.setBotPrivate(current.id, false, { code }));
        toast(t("privateOff"));
      } else return;
      draw();
    } catch (failure) {
      failed(failure);
    }
  }

  /** CLI-155: the builder's site this bot is linked to (the PC of the Dalan console, REL-65). */
  function siteCard(current: BuilderBot): HTMLElement {
    const head = h("label", { for: `site-${current.id}` }, t("linkedApp"));
    if (sites.length === 0 && !current.site) {
      return h("section", { class: "card column" }, h("strong", {}, t("linkedApp")),
        h("p", { class: "note" }, t("linkedAppNone")), linkButton("/apps", t("myApps"), { go: app.go, small: true, glyph: "apps" }));
    }
    const select = h("select", { id: `site-${current.id}` },
      ...siteChoices(sites, current.site).map(choice =>
        h("option", { value: choice.value, selected: choice.chosen }, choice.value || t("linkedAppEmpty"))));
    select.addEventListener("change", async () => {
      select.disabled = true;
      try {
        const saved = await api.setBotSite(current.id, select.value || null);
        current.site = saved.site;
        toast(t("saved"));
      } catch (failure) {
        failed(failure);
        draw();
      } finally {
        select.disabled = false;
      }
    });
    return h("section", { class: "card column" }, head, select, h("p", { class: "note" }, t("linkedAppNote")));
  }

  /** CLI-150: the guide with this bot chosen; a token shown here goes with it, in memory only (CLI-148). */
  function openGuide(current: BuilderBot, mode: "steps" | "ai"): void {
    if (token?.id === current.id) guideToken.give(token);
    app.go(guidePath("bot", { name: current.username, mode }));
  }

  // CLI-24: shown only right after create or New token, and gone on Close or when leaving the page.
  function tokenCard(shown: NewToken): HTMLElement {
    const path = guidePath("bot", { name: shown.username });
    return h("section", { class: "card token" },
      h("p", {}, t("tokenOnce")),
      codeBlock(shown.token, t),
      h("p", {}, t("tokenNext")),
      h("div", { class: "row" },
        linkButton(path, t("guideTitle"), { variant: "primary", glyph: "book", go: () => { if (bot) openGuide(bot, "steps"); } }),
        h("button", { type: "button", onclick: () => { token = null; draw(); } }, t("close"))));
  }

  // CLI-29: ask to be listed, change the entry (each change waits for review), or leave.
  function showcaseCard(current: BuilderBot): HTMLElement {
    // CLI-154: a private bot is not listed, and cannot ask.
    if (current.private) return h("section", { class: "card" }, h("p", { class: "note" }, t("privateNotListed")));
    const entry = current.showcase;
    const changed = (next: BuilderBot["showcase"]) => {
      current.showcase = next;
      draw();
    };
    const run = (work: () => Promise<void>) => { work().then(() => toast(t("saved")), failed); };
    const description = h("textarea", { dir: "auto", "aria-label": t("description"), required: true });
    description.value = entry?.description ?? "";
    const category = h("select", { "aria-label": t("category") },
      ...categories.map(key => h("option", { value: key }, categoryName(app.language.current, key))));
    if (entry) category.value = entry.category;
    return h("details", { class: "card showcase-form" },
      h("summary", {}, `${t("showcase")}: ${showcaseStateName(app.language.current, entry)}`),
      h("form", {
        class: "column",
        onsubmit: event => {
          event.preventDefault();
          run(async () => changed(await api.askShowcase(current.id, description.value.trim(), category.value)));
        },
      },
      h("p", { class: "note" }, t("reviewNote")),
      h("label", {}, t("description")), description,
      h("label", {}, t("category")), category,
      h("button", { type: "submit", class: "primary" }, t("sendForReview")),
      ...(entry ? [h("button", {
        type: "button",
        onclick: () => run(async () => {
          await api.leaveShowcase(current.id);
          changed(null);
        }),
      }, t("leaveShowcase"))] : [])));
  }

  // REL-48: the name becomes a small form in its card.
  function rename(current: BuilderBot, button: HTMLElement): void {
    const row = button.closest(".card")!.querySelector(".who")!;
    const input = h("input", { type: "text", dir: "auto", value: current.name, required: true, "aria-label": t("name") });
    row.replaceChildren(h("form", {
      class: "row grow",
      onsubmit: async event => {
        event.preventDefault();
        try {
          const renamed = await api.renameBot(current.id, input.value.trim());
          current.name = renamed.name;
          draw();
          toast(t("saved"));
        } catch (failure) {
          failed(failure);
        }
      },
    }, input, h("button", { type: "submit", class: "primary small" }, t("save")), h("button", { type: "button", class: "small", onclick: draw }, t("close"))));
    input.focus();
  }

  async function removeIcon(current: BuilderBot): Promise<void> {
    try {
      await api.removeBotIcon(current.id);
      current.icon_version = 0;
      toast(t("iconRemoved"));
      draw();
    } catch (failure) {
      failed(failure);
    }
  }

  async function rotate(current: BuilderBot): Promise<void> {
    if (!await ask(t, t("newTokenConfirm"), "newToken")) return;
    try {
      token = await api.rotateToken(current.id);
      toast(t("tokenMade"));
      draw();
    } catch (failure) {
      failed(failure);
    }
  }

  // REL-49: gone at once for the owner and its users (the admin keeps its chats), so ask first.
  async function remove(current: BuilderBot): Promise<void> {
    if (!await ask(t, t("deleteBotConfirm").replace("{name}", `@${current.username}`), "delete", true)) return;
    try {
      await api.deleteBot(current.id);
      app.buttonIcons.forget(current.id);
      app.openedBots.delete(current.username);
      toast(t("botDeleted"));
      app.go("/bots");
    } catch (failure) {
      failed(failure);
    }
  }

  return { element };
}
