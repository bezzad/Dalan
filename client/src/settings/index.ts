// CLI-81: the dashboard: every signed-in page but a bot's chat, in one frame with a side menu in groups (CLI-77's frame).
// Workspace: Chats, My bots, My apps, My consoles (CLI-181). Account and Building (the access keys): the settings sections. Admin: only for an admin, and only once the
// admin has the second factor (SEC-15). Each page is at its own address under /dashboard (CLI-51). Below 760px there is no
// side menu: "/dashboard" is the menu as a list and a page starts with the Back button "Dashboard". docs/UI.md, part "Dashboard".
import { backButton } from "../buttons.ts";
import { adminPage, type AdminSection } from "../admin.ts";
import { appPageScreen } from "../appPage.ts";
import { appsScreen } from "../apps.ts";
import { loginAppScreen } from "../loginApps.ts";
import { isAppId } from "../oauthApps.ts";
import type { App, Screen } from "../app.ts";
import { botsScreen } from "../bots.ts";
import { botPageScreen, myBotsScreen, newBotScreen } from "../builder.ts";
import { checkConsole, consolesScreen, knownConsole } from "../consoles.ts";
import { h } from "../dom.ts";
import { glyph } from "../icon.ts";
import { keysSection } from "./building.ts";
import { dashboardMenu, dashboardPath, dashboardTarget, sectionPath, sections, type SectionId } from "./model.ts";
import { inboxSection } from "./inbox.ts";
import { notificationsSection } from "./notifications.ts";
import { preferencesSection } from "./preferences.ts";
import { profileSection } from "./profile.ts";
import { securitySection } from "./security.ts";
import { topicHead } from "./topics.ts";
import { totpCard } from "./totpCard.ts";

type AccountSection = Extract<SectionId, "profile" | "security" | "inbox" | "notifications" | "preferences" | "keys">;

/** The rows of each settings section. Adding one is an entry here and one in `sections` (model.ts). */
const content: Record<AccountSection, (app: App) => HTMLElement> = {
  profile: profileSection,
  security: securitySection,
  inbox: inboxSection,
  notifications: notificationsSection,
  preferences: preferencesSection,
  keys: keysSection,
};

const workspace = new Set<SectionId>(["chats", "bots", "apps", "consoles"]);
const admin = new Set<SectionId>(["overview", "requests", "adminShowcase", "users", "adminBots", "messages", "adminSettings", "access", "audit", "backup"]);

/** A workspace page is the screen it always was (its own title row, its live updates), now inside the frame. */
function workspaceScreen(app: App, section: SectionId, sub: string | undefined): Screen {
  if (section === "chats") return botsScreen(app);
  // CLI-190 part 2: a Login with Dalan app (`dln_…`, AUTH-56) has its own page; any other name is a site (CLI-140).
  if (section === "apps" && sub && isAppId(sub)) return loginAppScreen(app, sub);
  if (section === "apps") return sub ? appPageScreen(app, sub) : appsScreen(app);
  if (section === "consoles") return consolesScreen(app);
  if (sub === "new") return newBotScreen(app);
  return sub ? botPageScreen(app, sub) : myBotsScreen(app);
}

export function dashboardScreen(app: App): Screen {
  const t = app.language.t.bind(app.language);
  const wide = matchMedia("(min-width: 760px)").matches;
  const target = dashboardTarget(location.pathname, location.search, app.user, wide);
  // A way back from GitHub keeps its query: Login and security reads it (and then cleans the address).
  if (target.path !== location.pathname) history.replaceState(null, "", target.path + (target.section === "security" ? location.search : ""));
  const current = sections.find(section => section.id === target.section) ?? null;

  // CLI-83: a topic of the admin settings has its own title, and Back to the list of topics.
  const topic = current?.id === "adminSettings" ? topicHead(target.sub) : undefined;
  const lang = app.language.current;

  const link = (path: string, ...children: (Node | string)[]) => h("a", {
    class: "nav",
    href: path,
    ...(current && path === sectionPath(current.id) ? { "aria-current": "page" } : {}),
    onclick: (event: Event) => {
      event.preventDefault();
      app.go(path);
    },
  }, ...children);

  // CLI-181: My consoles is in the side menu only for a user who has a console; the menu is drawn again when that is known.
  const menuItems = () => dashboardMenu(app.user, knownConsole(app.user) || current?.id === "consoles").flatMap(group => [
    h("span", { class: "label" }, t(group.title)),
    ...group.sections.map(section => link(sectionPath(section.id), glyph(section.glyph), h("span", { class: "name" }, t(section.title)), glyph("chevron")))]);
  const menu = h("nav", { class: "side", "aria-label": t("dashboard") }, ...menuItems());
  checkConsole(app.user, () => menu.replaceChildren(...menuItems()), false);

  // A workspace page keeps its own screen, so its live updates (new messages, button answers) still reach it.
  const inner = current && workspace.has(current.id) ? workspaceScreen(app, current.id, target.sub) : null;

  function pageBody(section: SectionId): HTMLElement {
    // SEC-15: an admin without the second factor sees only its set-up; the server refuses every admin call meanwhile.
    if (admin.has(section)) return app.user.totp ? adminPage(app, section as AdminSection, target.sub) : h("div", { class: "column" },
      h("p", { class: "note" }, t("adminNeeds2fa")), totpCard(app));
    return content[section as AccountSection](app);
  }

  const page = target.notFound
    // CLI-81: an admin address for anyone else, or an address that does not exist: the same "Not found", no admin data.
    ? h("section", { class: "page" }, h("h2", { class: "head" }, t("notFoundTitle")), h("p", { class: "note" }, t("notFoundText")))
    : inner ? h("section", { class: "page workspace" }, inner.element)
    : current && h("section", { class: "page" },
      h("nav", { class: "crumbs", "aria-label": "breadcrumb" }, t("dashboard"), h("span", { "aria-hidden": "true" }, " › "), t(current.title),
        ...(topic ? [h("span", { "aria-hidden": "true" }, " › "), topic.name[lang]] : [])),
      ...(topic ? [backButton(t(current.title), () => app.go(sectionPath(current.id)), true, "to-topics")] : []),
      h("h2", { class: "head" }, topic ? topic.name[lang] : t(current.title)),
      ...(topic ? [h("p", { class: "note" }, topic.help[lang])] : current.help ? [h("p", { class: "note" }, t(current.help))] : []),
      pageBody(current.id));

  const open = page !== null;
  const element = h("main", { class: open ? "wide settings dashboard" : "wide settings dashboard menu-only" },
    h("header", {},
      ...(open ? [topic ? backButton(t("tabSettings"), () => app.go(sectionPath("adminSettings")), true, "to-menu")
        : backButton(t("dashboard"), () => app.go(dashboardPath), true, "to-menu")] : []),
      h("h1", {}, t("dashboard"))),
    h("div", { class: "scroller" }, h("div", { class: "settings-body" }, menu, ...(page ? [page] : []))));
  return { ...inner, element };
}
