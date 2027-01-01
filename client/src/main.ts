// PWA entry point: who is logged in, which screen is open, and the live stream.
import { ApiError, api, type AuthSettings, type User } from "./api.ts";
import { loginErrorText, type App, type Screen } from "./app.ts";
import { Backoff } from "./backoff.ts";
import { draftSettings, localDraft } from "./localDraft.ts";
import { ButtonIcons, clearIconCache } from "./buttonIcons.ts";
import { SvgIcons } from "./svgIcons.ts";
import { chatScreen } from "./chat.ts";
import { Connection } from "./connection.ts";
import { Consent, cookieNotice, showsNotice } from "./consent.ts";
import { Drafts } from "./compose.ts";
import { closeOverlays } from "./overlays.ts";
import { Language, type TextKey } from "./i18n.ts";
import { Live } from "./live.ts";
import { loginErrorKey, loginScreen, markReturning } from "./login.ts";
import { askedNext, clearNext, loginTarget, rememberNext, startsAtTop, takeNext } from "./next.ts";
import { closeSpeech } from "./speech.ts";
import { dashboardRedirect, initial, pageFor } from "./pages.ts";
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";
import { toastRegion } from "./toast.ts";
import { bellMenu } from "./inbox.ts";
import { pageTitle } from "./heads.ts";
import { headerTools, homeMark, publicPages, publicScreen, siteBrand, type PublicPage } from "./public.ts";
import { turnOff } from "./push.ts";
import { totpTicketIn } from "./totp.ts";
import { appLinksFor, Chats, loadsAnew } from "./messages.ts";
import { authorizationError, authorizeScreen } from "./authorize.ts";
import { authorizeQuery, isSilent } from "./loginGuide.ts";
import { dashboardScreen } from "./settings/index.ts";
import { menuSecondLine, userMenuGroups } from "./settings/model.ts";
import { Theme, themeButton } from "./theme.ts";
import { sendView, viewCounter } from "./views.ts";
import { keepMenusInside } from "./menuFit.ts";
import { checkConsole, knownConsole } from "./consoles.ts";
import { supportBubble } from "./support.ts";
import { guideQuery } from "./setupFlow.ts";
import { keepUpdated } from "./update.ts";

const language = new Language(document.documentElement, localStorage);
const theme = new Theme(document.documentElement, localStorage, matchMedia("(prefers-color-scheme: dark)").matches,
  document.querySelectorAll<HTMLMetaElement>('meta[name="theme-color"]'));
const consent = new Consent(localStorage);
let app: App | null = null;
let live: Live | null = null;
let screen: Screen | null = null;
let auth: AuthSettings | null = null;
const supportToken = location.pathname === "/support/verify" ? new URLSearchParams(location.hash.slice(1)).get("token") ?? "" : "";
if (supportToken) history.replaceState(null, "", "/support/verify");
// CLI-113: each page shown is counted once, with no cookie and no personal data (ADM-23).
const countView = viewCounter(sendView);
// CLI-75: the ring on the bot's icon in a chat, on the Dalan mark elsewhere.
const connection = new Connection(
  () => document.querySelector<HTMLElement>("header .who .face") ?? document.querySelector<HTMLElement>("header .mark"),
  () => ({ connected: language.t("connected"), connecting: language.t("connecting") }));

/** AUTH-16: read once; the login and account screens need it. */
async function authSettings(): Promise<AuthSettings> {
  return auth ??= await api.authSettings();
}

function show(element: HTMLElement): void {
  // CLI-87, CLI-89, CLI-90: no viewer or editor stays over the next screen.
  closeOverlays();
  // CLI-203: a public page has its own title. The page source names the first page's address; a share button would send that
  // address from every later page, so it follows the page too, and goes away on a page that has none.
  const title = element.classList.contains("public") ? pageTitle(location.pathname, language.current) : null;
  document.title = title ?? language.t("appName");
  const canonical = document.querySelector<HTMLLinkElement>("link[rel=canonical]");
  if (canonical) {
    if (title) canonical.href = new URL(location.pathname, canonical.href).href;
    else canonical.remove();
  }
  // CLI-55: a bot's chat links that bot's manifest and icons; every other screen links Dalan's again.
  const links = appLinksFor(location.pathname);
  document.querySelector("link[rel=manifest]")?.setAttribute("href", links.manifest);
  const icon = document.querySelector("link[rel=icon]");
  icon?.setAttribute("href", links.icon);
  if (links.iconType) icon?.setAttribute("type", links.iconType); else icon?.removeAttribute("type");
  document.querySelector("link[rel=apple-touch-icon]")?.setAttribute("href", links.appleIcon);
  document.body.replaceChildren(element, toastRegion(), connection.status);
  countView(location.pathname);
  const path = location.pathname;
  if (element.classList.contains("login") || /^\/guide\/(?:bot|site|domain|console|login)$/.test(path) || path === "/dashboard" || path.startsWith("/dashboard/")) {
    const kind = path === "/guide/bot" ? "bot" : path === "/guide/site" ? "site" : null;
    const guideName = kind ? guideQuery(kind, location.search).name : null;
    const appName = /^\/dashboard\/(?:bots|apps)\/([a-z0-9][a-z0-9_-]*)$/i.exec(path)?.[1];
    document.body.append(supportBubble({ language, loggedIn: app !== null, email: app?.user.email ?? null, go: navigate }, path, () => {
      const rawName = element.querySelector<HTMLElement>("[data-support-app]")?.dataset.supportApp || guideName || appName;
      const rawError = element.querySelector<HTMLElement>("[data-support-error]")?.dataset.supportError;
      const name = rawName && /^[a-z0-9][a-z0-9_.-]*$/i.test(rawName) ? rawName : undefined;
      const error = rawError && /^[a-z0-9_-]+$/i.test(rawError) ? rawError : undefined;
      return { name, error };
    }));
  }
  // CLI-131: the cookie pill, until this browser has made a choice.
  if (showsNotice(location.pathname, consent.choice)) document.body.append(cookieNotice(consent, language.current, navigate));
  connection.apply();
  // An address like "/#plans": the part is drawn now, so go to it.
  if (location.hash.length > 1) document.getElementById(location.hash.slice(1))?.scrollIntoView();
}

function clearChatIcons(): Promise<void> {
  app?.openedBots.clear();
  app?.svgIcons.clear();
  return app?.buttonIcons.clear() ?? clearIconCache();
}

function showLogin(asked?: unknown): void {
  // CLI-88: a logout, or a session that ended (401), leaves no draft in this browser.
  Drafts.clearAll(localStorage);
  void clearChatIcons();
  closeSpeech(); // CLI-222
  screen?.dispose?.("logout");
  // CLI-172: used as a click or callback handler, it gets an event; that is no error.
  const error = loginErrorKey(asked);
  live?.stop();
  app = live = screen = null;
  connection.reset();
  authSettings().then(settings => show(loginScreen(language, theme, settings, user => {
    // CLI-63: after login, the address the person came from; from the landing page, the landing page.
    history.replaceState(null, "", loginTarget(location.pathname, location.search, takeNext()));
    void enter(user).catch(fail);
  }, () => {
    language.toggle();
    showLogin();
  }, () => navigate("/"), error)), () => connection.setDown());
}

/** CLI-55: an installed app (or one added to the home screen) never loads the page anew. */
const standalone = () => matchMedia("(display-mode: standalone)").matches;

/** The path of the screen shown now, for the back button (CLI-55). */
let shownPath = location.pathname;

/** Goes to an address of the site without a page load; into or out of a bot's chat in a browser tab, with one (CLI-55). */
function navigate(path: string): void {
  if (loadsAnew(location.pathname, path, standalone())) {
    location.assign(path);
    return;
  }
  history.pushState(null, "", path);
  render();
  // CLI-68: a new page starts at the top; an address with a #part goes to that part (show() does it).
  if (startsAtTop(path)) window.scrollTo(0, 0);
}

function render(): void {
  // CLI-55: the back button out of (or into) a bot's chat loads that page anew, like a link does.
  if (loadsAnew(shownPath, location.pathname, standalone())) return location.reload();
  shownPath = location.pathname;
  if (app) route();
  else guest();
}

/** CLI-26: a visitor gets the public pages; a bot address asks for login first and opens that chat after it. */
function guest(): void {
  // CLI-92: back from a GitHub login that needs the second factor: the login screen asks for the code.
  if (totpTicketIn(location.search)) return showLogin();
  // CLI-36: the GitHub login came back with an error. Show it once, and clean the address.
  const error = loginErrorText(location.search);
  if (error) {
    // CLI-186: the round trip ended; its kept address must not steer a later login.
    clearNext();
    history.replaceState(null, "", location.pathname);
    return showLogin(error);
  }
  // CLI-63: "/?next=/guide/site" asks for the login and comes back to that address; the address is kept and cleaned.
  const asked = askedNext(location.search, null);
  if (asked) {
    history.replaceState(null, "", location.pathname);
    void authSettings().then(settings => {
      rememberNext(asked, settings.next_seconds ?? 0);
      showLogin();
    }, () => connection.setDown());
    return;
  }
  // CLI-63: a path kept for a GitHub round trip that was left halfway must not steer a later login.
  takeNext();
  const page = pageFor(location.pathname, false);
  // AUTH-69: prompt=none shows no screen; the server sends the app login_required at once.
  if (location.pathname === "/oauth/authorize" && isSilent(location.search)) {
    void api.authorize(authorizeQuery(location.search), null, false)
      .then(result => "redirect" in result ? location.assign(result.redirect) : showLogin(), failure => {
        if (failure instanceof ApiError && (failure.code === "invalid_redirect_uri" || failure.code === "invalid_client"))
          show(h("main", { class: "consent-page" }, authorizationError(failure, language.t.bind(language), navigate)));
        else showLogin();
      });
    return;
  }
  if (page === "login") return showLogin();
  show(publicPage(page as PublicPage, false));
}

/**
 * The end of the site header on every page: "Log in" for a visitor, the user menu after login (owner, 2026-11-20).
 * `face`: the menu shows a round initial instead of the name (the chat header, CLI-45).
 */
function userArea(face = false): HTMLElement {
  const t = language.t.bind(language);
  // On a phone the button says only "Log in", so the header stays on one line (CLI-42).
  if (!app) return h("button", { type: "button", class: "primary", "aria-label": t("enter"), onclick: () => showLogin() },
    h("span", { class: "long" }, t("enter")), h("span", { class: "short" }, t("login")));
  const current = app;
  // CLI-78: the name and the phone or email, then groups with an icon per item and a line between groups.
  const second = menuSecondLine(current.user);
  // CLI-181: "My consoles" only for a user who has a console; asked now and at each opening, the panel drawn again on a change.
  const groups = () => {
    const lines = userMenuGroups(current.user, knownConsole(current.user)).map(group => group.map(entry => h("button", {
      type: "button", class: "item", onclick: () => entry.path === null ? current.logout() : navigate(entry.path),
    }, glyph(entry.glyph), h("span", {}, t(entry.text)))));
    // CLI-45: the chat header has no theme button; the theme is a line of the menu, in its own group before Log out.
    if (face) lines.splice(lines.length - 1, 0, [themeButton(theme, t, true)]);
    return lines.flatMap((group, index) => [
      ...(index > 0 ? [h("hr", {})] : []),
      ...group,
    ]);
  };
  const who = h("div", { class: "who" }, h("strong", { dir: "auto" }, current.user.name), ...(second ? [h("span", { class: "note", dir: "ltr" }, second)] : []));
  const panel = h("div", { class: "panel" }, who, ...groups());
  const redraw = () => panel.replaceChildren(who, ...groups());
  const menu = h("details", { class: face ? "menu user face" : "menu user" },
    h("summary", { "aria-label": current.user.name, title: current.user.name },
      face ? h("span", { class: "avatar" }, initial(current.user.name)) : h("bdi", {}, current.user.name)),
    panel);
  checkConsole(current.user, redraw, false);
  menu.addEventListener("toggle", () => {
    if (menu.open) checkConsole(current.user, redraw);
  });
  return menu;
}

/** CLI-96: the bell of a signed-in user; drawn anew with each screen, so its count is new on each screen change. */
function bell(): HTMLElement | null {
  if (!app) return null;
  return bellMenu(language, navigate);
}

/** Language, theme, the bell and the user area: the same end of the header on every page. */
function tools(): HTMLElement {
  return headerTools(language, theme, () => {
    language.toggle();
    render();
  }, userArea(), bell());
}

function publicPage(page: PublicPage, loggedIn: boolean): HTMLElement {
  return publicScreen(page, {
    tools: tools(),
    language,
    loggedIn,
    email: app?.user.email ?? null,
    supportToken,
    clearChatIcons,
    user: app?.user ?? null,
    go: navigate,
    enter: loggedIn ? () => navigate("/chats") : () => showLogin(),
    consent,
  });
}

/** CLI-51: draws the screen of the current address, and only of the address: "/" the landing page, "/dashboard/...", "/@name"... */
function route(): void {
  if (!app) return;
  // CLI-81: the old addresses (/chats, /bots, /apps, /account/..., /admin) now live in the dashboard; links to them still work.
  const moved = dashboardRedirect(location.pathname, location.search, location.hash);
  if (moved) history.replaceState(null, "", moved);
  const page = pageFor(location.pathname, true);
  const username = /^\/@([^/]+)$/.exec(decodeURIComponent(location.pathname))?.[1];
  screen?.dispose?.("navigate");
  screen = publicPages.includes(page)
    ? { element: publicPage(page as PublicPage, true) }
    // AUTH-41: the consent screen of Login with Dalan.
    : page === "authorize" ? { element: authorizeScreen(app) }
    // CLI-45: the chat page has its own header, with no site header above it.
    : username ? chatScreen(app, username, [bell()!, userArea(true), homeMark(language.t("appName"), navigate)])
    // CLI-81: every other signed-in page is in the dashboard.
    : dashboardScreen(app);
  // The public pages have the site header; the app screens get the same logo and name on top.
  if (!screen.element.classList.contains("public") && !username) {
    screen.element.prepend(h("header", { class: "site" }, siteBrand(language.t("appName"), navigate), tools()));
  }
  show(screen.element);
}

async function enter(user: User): Promise<void> {
  // CLI-36: the next login screen of this browser puts the fast ways first.
  markReturning();
  const settings = await api.settings();
  app = {
    language,
    theme,
    user,
    auth: await authSettings(),
    chats: new Chats(api.messages, settings.sync_page_size),
    buttonIcons: new ButtonIcons(api.buttonIcons),
    svgIcons: new SvgIcons(),
    openedBots: new Map(),
    maxTextLength: settings.max_text_length,
    maxFileSizeMb: settings.max_file_size_mb,
    speech: settings.speech_enabled ? {
      packMb: settings.speech_pack_mb, loadSeconds: settings.speech_load_seconds, waitSeconds: settings.speech_wait_seconds,
      idleSeconds: settings.speech_idle_seconds,
      fileMb: settings.speech_file_mb, fileSeconds: settings.speech_file_seconds, captionLength: settings.max_caption_length,
    } : undefined,
    fileView: settings.file_view ?? false,
    statusRefreshSeconds: settings.status_refresh_seconds,
    maxBotIconKb: settings.max_bot_icon_kb,
    pressWaitSeconds: settings.press_wait_seconds,
    go: navigate,
    refresh: render,
    logout() {
      // CLI-186: no kept address outlives the session.
      clearNext();
      closeSpeech(); // CLI-222: at once, not after the server answers
      // CLI-21: the next person on this browser must not get this user's notifications.
      void turnOff().catch(() => {}).then(() => api.logout()).finally(showLogin);
    },
  };

  draftSettings(app);
  live = new Live(new Backoff(settings.reconnect_min_seconds, settings.reconnect_max_seconds), {
    onOpen() {
      connection.setUp();
      // CLI-06: every time the stream opens, ask for what was missed.
      void app?.chats.sync().then(() => app?.chats.openedIds().forEach(botId => screen?.onMessage?.(botId)), fail);
    },
    onMessage(botId, message) {
      app?.chats.receive(botId, message);
      screen?.onMessage?.(botId, message);
    },
    onAnswer: (botId, answer) => screen?.onAnswer?.(botId, answer),
    onRead: botId => screen?.onRead?.(botId),
    onAction: (botId, action, seconds) => screen?.onAction?.(botId, action, seconds),
    onDown: () => connection.setDown(),
    onLoggedOut: showLogin,
  });
  live.start();
  route();
}

/** A call failed: the session has ended, or the server cannot be reached. */
function fail(error: unknown): void {
  if (error instanceof ApiError && error.status === 401) {
    if (app) showLogin();
    else {
      Drafts.clearAll(localStorage);
      void clearIconCache();
      guest();
    }
  } else {
    connection.setDown();
    if (!app && !screen && (error instanceof TypeError || !navigator.onLine)) {
      screen = localDraft(language, standalone());
      if (screen) show(screen.element);
    }
  }
}

keepMenusInside();
window.addEventListener("popstate", render);
// Back on the network before the app could start: start again.
window.addEventListener("online", () => { if (!app) location.reload(); });

if ("serviceWorker" in navigator) {
  void navigator.serviceWorker.register("/sw.js").catch(() => {});
  keepUpdated(navigator.serviceWorker);
  // CLI-22: a tap on a notification while the app is open goes to that chat.
  navigator.serviceWorker.addEventListener("message", event => {
    const open = (event.data as { open?: unknown } | null)?.open;
    if (typeof open === "string" && open.startsWith("/") && !open.startsWith("//")) app?.go(open);
  });
}

// CLI-63: back from GitHub on "/": go to the address kept before the round trip (or `?next=`).
api.me().then(user => {
  const asked = askedNext(location.search, takeNext());
  if (asked && location.pathname === "/") history.replaceState(null, "", asked);
  return enter(user);
}).catch(fail);
