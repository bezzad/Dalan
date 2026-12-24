// The public pages (CLI-26 to CLI-28, CLI-38, CLI-56, CLI-57, CLI-199): landing, the console, privacy, FAQ, showcase, the guides, about and contact. They open with or without login.
import { api, ApiError, type LogoutAnswer } from "./api.ts";
import { errorText } from "./app.ts";
import { showBuilt } from "./built.ts";
import { linkButton } from "./buttons.ts";
import { h } from "./dom.ts";
import { botFace } from "./icon.ts";
import { gate } from "./logo.ts";
import { tunnel } from "./tunnel.ts";
import { hostOf, loginGuideSteps } from "./loginGuide.ts";
import type { BuilderState } from "./panels.ts";
import { botFlow, siteFlow } from "./setupGuides.ts";
import { consoleFlow, consoleGuidePath } from "./consoleGuide.ts";
import { consolePage } from "./consolePage.ts";
import { fromDalan, fromDalanJump } from "./fromDalan.ts";
import { deviceFrame } from "./shots.ts";
import { words } from "./story.ts";
import { domainFlow } from "./domains.ts";
import { stepper } from "./stepper.ts";
import type { Language, TextKey } from "./i18n.ts";
import { themeButton, type Theme } from "./theme.ts";
import { evenOddLogos, stripLogos, wordmarkLogos } from "./logos.ts";
import { about, categoryName, consolePart, privacyPrefs, closing, faqItems, footerLine, hero, initial, labels, landing, offers, privacyPoints, products, security, demoSite, stripLabel, stripNames, tryNow, type Product, type PublicNumbers, type ShowcaseBot } from "./pages.ts";
import { commandPill, osPicker } from "./osPicker.ts";
import { devices, guessDevice, siteCommands } from "./setupFlow.ts";
import { toast } from "./toast.ts";
import { changelogHead, type ChangelogEntry } from "./changelog.ts";
import { supportForm, supportPage } from "./support.ts";
import { preferencesPath, privacyPreferences, type Consent } from "./consent.ts";

export type PublicPage = "landing" | "console" | "privacy" | "privacyPreferences" | "faq" | "showcase" | "guide" | "guideBot" | "guideSite" | "guideDomain" | "guideConsole" | "guideLogin" | "about" | "contact" | "changelog" | "verifyEmail" | "revoke" | "support" | "oauthLogout" | "notFound";

/** Every public page: the same for a visitor and a logged-in user. */
export const publicPages: readonly string[] = ["landing", "console", "privacy", "privacyPreferences", "faq", "showcase", "guide", "guideBot", "guideSite", "guideDomain", "guideConsole", "guideLogin", "about", "contact", "changelog", "verifyEmail", "revoke", "support", "oauthLogout", "notFound"];

export interface PublicContext {
  language: Language;
  loggedIn: boolean;
  /** CLI-57: the logged-in user's email, or null for a visitor or a user with none. */
  email: string | null;
  supportToken?: string;
  /** CLI-64, CLI-66: the logged-in user for the guides, or null for a visitor. */
  user: GuideUser | null;
  /** Goes to an address of the site without a page load. */
  go(path: string): void;
  /** A visitor gets the login screen; a logged-in user goes to the bot list. */
  enter(): void;
  /** The end of the site header: language, theme, and a login button or the user menu (headerTools). */
  tools: HTMLElement;
  /** CLI-131: the cookie choice of this browser. */
  consent: Consent;
}

let numbers: Promise<PublicNumbers> | null = null;

/** CLI-64: what the stepper needs to know about the person. */
export type GuideUser = { name: string; username: string | null; builder: BuilderState; admin: boolean; has_phone: boolean };

// Small line icons, drawn in the page (rule 7: nothing from another host). Each is a list of SVG path data on a 24 by 24 grid.
const icons = {
  phone: ["M7 2h10a2 2 0 0 1 2 2v16a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2z", "M11 18h2"],
  gate: ["M4 21V10a8 8 0 0 1 16 0v11", "M9 21v-6a3 3 0 0 1 6 0v6", "M2 21h20"],
  computer: ["M3 4h18v12H3z", "M8 20h8", "M12 16v4"],
  home: ["M3 11l9-8 9 8", "M5 10v10h14V10", "M10 20v-5h4v5"],
  shield: ["M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z", "M9 12l2 2 4-4"],
  offline: ["M12 3a9 9 0 1 0 0 18a9 9 0 0 0 0-18z", "M3 12h18", "M4 4l16 16"],
  globe: ["M12 3a9 9 0 1 0 0 18a9 9 0 0 0 0-18z", "M3 12h18", "M12 3c3 3 3 15 0 18", "M12 3c-3 3-3 15 0 18"],
  check: ["M12 3a9 9 0 1 0 0 18a9 9 0 0 0 0-18z", "M8 12l3 3 5-6"],
  terminal: ["M3 5h18v14H3z", "M7 10l3 2-3 2", "M12 15h5"],
  burger: ["M4 7h16", "M4 12h16", "M4 17h16"],
  close: ["M6 6l12 12", "M18 6L6 18"],
  // CLI-152: one tick for a saved message, two for one the bot got.
  sent: ["M5 12.5l4.5 4.5L19 7"],
  received: ["M2 12.5l4.5 4.5L16 7", "M10.5 16l1 1L21 7"],
  mic: ["M12 2a3 3 0 0 0-3 3v7a3 3 0 0 0 6 0V5a3 3 0 0 0-3-3z", "M19 10v2a7 7 0 0 1-14 0v-2", "M12 19v3"],
  search: ["M11 4a7 7 0 1 0 0 14a7 7 0 0 0 0-14z", "M16 16l5 5"],
  // CLI-87: two diagonal arrows. CLI-89 and CLI-90: download, open in a new tab.
  expand: ["M14 4h6v6", "M20 4l-7 7", "M10 20H4v-6", "M4 20l7-7"],
  download: ["M12 3v12", "M7 10l5 5 5-5", "M4 20h16"],
  external: ["M14 4h6v6", "M20 4l-9 9", "M18 14v6H4V6h6"],
  // CLI-26: "Try it now" (an arrow out of a box), copy, and the arrow after a link.
  share: ["M14 5l6 6-6 6", "M20 11H11a7 7 0 0 0-7 7v1"],
  copy: ["M9 9h11v11H9z", "M5 15H4V4h11v1"],
  arrow: ["M4 12h16", "M14 6l6 6-6 6"],
};

/** CLI-40: the not-found page body: the tunnel, one short sentence and a button to the home page. `text`: another sentence than the address one. */
export function notFoundSection(t: (key: TextKey) => string, go: (path: string) => void, text: TextKey = "notFoundText"): HTMLElement {
  return h("section", { class: "not-found" },
    tunnel(t("notFoundCode")),
    h("h2", {}, t("notFoundTitle")),
    h("p", {}, t(text)),
    h("button", { type: "button", class: "primary", onclick: () => go("/") }, icon("home"), t("home")));
}

/** CLI-45: the Dalan mark alone, a link to the home page, at the end of the chat header. */
export function homeMark(name: string, go: (path: string) => void): HTMLElement {
  return h("a", {
    href: "/",
    class: "home",
    "aria-label": name,
    title: name,
    onclick: event => {
      event.preventDefault();
      go("/");
    },
  }, h("span", { class: "mark" }, gate()));
}

/** The logo and the name, a link to the home page. Every page has it at the top (owner, 2026-11-20). */
export function siteBrand(name: string, go: (path: string) => void): HTMLElement {
  return h("h1", {}, h("a", {
    class: "home",
    href: "/",
    onclick: event => {
      event.preventDefault();
      go("/");
    },
  }, h("span", { class: "mark" }, gate()), h("span", { class: "name" }, name)));
}

/**
 * The end of every site header (docs/UI.md): language and theme as small round buttons, then "Log in" or the user menu.
 * The language button shows only a globe; the page itself shows the new language (owner, 2026-11-21). Its name says the other language.
 */
export function headerTools(
  language: Language, theme: Theme, onLanguage: () => void, userArea: HTMLElement, bell: HTMLElement | null = null): HTMLElement {
  const t = language.t.bind(language);
  return h("div", { class: "tools" },
    h("button", { type: "button", class: "round lang", title: t("language"), "aria-label": t("language"), onclick: onLanguage },
      icon("globe")),
    themeButton(theme, t),
    // CLI-96: the bell of a signed-in user, before the user menu.
    ...(bell ? [bell] : []),
    userArea);
}

/** CLI-137: the filled logo of a name in the strip, in one colour; nothing when it has none. */
function logo(name: string): SVGSVGElement[] {
  const d = stripLogos[name];
  if (!d) return [];
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("aria-hidden", "true");
  svg.classList.add("logo");
  if (wordmarkLogos.has(name)) svg.classList.add("wordmark");
  const path = document.createElementNS(ns, "path");
  path.setAttribute("d", d);
  if (evenOddLogos.has(name)) path.setAttribute("fill-rule", "evenodd");
  svg.append(path);
  return [svg];
}

export function icon(name: keyof typeof icons): SVGSVGElement {
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("aria-hidden", "true");
  svg.classList.add("icon");
  for (const d of icons[name]) {
    const path = document.createElementNS(ns, "path");
    path.setAttribute("d", d);
    svg.append(path);
  }
  return svg;
}

export function publicScreen(page: PublicPage, context: PublicContext): HTMLElement {
  const { language } = context;
  const lang = language.current;
  const t = language.t.bind(language);
  const error = h("p", { class: "error", role: "alert" });
  const failed = (failure: unknown) => { error.textContent = t(errorText(failure)); };

  /** Opens the login screen (or the bot list). */
  const enterButton = (label: string) => h("button", { type: "button", class: "primary", onclick: () => context.enter() }, context.loggedIn ? t("chats") : label);

  /** A link inside the site, without a page load. "/#plans" goes to the landing page, then to its plans. */
  function go(event: Event, href: string): void {
    event.preventDefault();
    closeMenu();
    const [path = "/", hash] = href.split("#");
    if (!hash) return context.go(path);
    if (page !== "landing") context.go(href);
    document.getElementById(hash)?.scrollIntoView({ behavior: "smooth" });
  }
  // CLI-170: a header, menu or footer item ("nav"), never a bare text link.
  const link = (href: string, label: string, kind = "nav") => h("a", { href, class: kind, onclick: event => go(event, href) }, label);
  /** CLI-136: the big call of the landing page, for everyone: to the plans, where each plan opens its guide (owner, 2026-11-29). */
  const startButton = () => h("button", { type: "button", class: "primary", onclick: event => go(event, "/#plans") }, labels[lang].start);

  // CLI-42: four links only; FAQ and privacy are in the footer. On a phone the links fold into the ☰ button.
  const navLinks = () => [link("/#plans", labels[lang].plans), link("/console", labels[lang].console), link("/showcase", t("showcase")), link("/guide", t("guide"))];
  const sheet = h("nav", { class: "sheet", hidden: true, "aria-label": t("menu") }, ...navLinks());
  const burger = h("button", {
    type: "button",
    class: "round burger",
    title: t("menu"),
    "aria-label": t("menu"),
    "aria-expanded": "false",
    onclick: event => {
      // The click must not reach the document, where it would close the menu at once.
      event.stopPropagation();
      if (sheet.hidden) openMenu();
      else closeMenu();
    },
  }, icon("burger"));
  const onKey = (event: Event) => { if ((event as KeyboardEvent).key === "Escape") closeMenu(); };
  const onOutside = (event: Event) => { if (!sheet.contains(event.target as Node)) closeMenu(); };
  function openMenu(): void {
    sheet.hidden = false;
    burger.setAttribute("aria-expanded", "true");
    burger.replaceChildren(icon("close"));
    document.addEventListener("keydown", onKey);
    document.addEventListener("click", onOutside);
  }
  function closeMenu(): void {
    sheet.hidden = true;
    burger.setAttribute("aria-expanded", "false");
    burger.replaceChildren(icon("burger"));
    document.removeEventListener("keydown", onKey);
    document.removeEventListener("click", onOutside);
  }

  const header = h("header", { class: "site" },
    siteBrand(t("appName"), context.go),
    h("nav", { class: "links" }, ...navLinks()),
    context.tools,
    burger,
    sheet);

  const body = h("div", { class: "content" });
  const n = (value: number) => language.number(value);

  /** Draws a page that needs the public settings. The page keeps a screen of room until they are here, so the footer never jumps (CLI-162). */
  function withNumbers(draw: (values: PublicNumbers) => void): void {
    body.setAttribute("aria-busy", "true");
    void (numbers ??= api.publicSettings()).then(draw, failure => {
      numbers = null;
      failed(failure);
    }).finally(() => body.removeAttribute("aria-busy"));
  }

  /** CLI-111: what a setup flow needs. */
  function flowContext(values: PublicNumbers) {
    return { lang, t, n, time: (date: string) => language.time(date), numbers: values, user: context.user, go: context.go, enter: context.enter };
  }

  switch (page) {
    case "landing":
      landingPage(body);
      break;
    case "console":
      body.append(...consolePage({ lang, go: context.go, n }));
      break;
    case "privacy":
      withNumbers(values => body.append(h("section", { class: "card" }, h("h2", {}, t("privacy")),
        h("ol", {}, ...privacyPoints(language.current, values, n).map(point => h("li", {}, point))))));
      break;
    case "privacyPreferences":
      body.append(...privacyPreferences(context.consent, lang, label => link("/privacy", label, "button")));
      break;
    case "faq":
      body.append(h("h2", { class: "title" }, t("faq")));
      withNumbers(values => body.append(...faqItems(language.current, values, n).map(item =>
        h("section", { class: "card" }, h("h2", {}, item.question), h("p", {}, item.answer)))));
      break;
    case "about":
      // CLI-56: only the current language.
      body.append(h("h2", { class: "title" }, t("about")), ...about[lang].map(part =>
        h("section", { class: "card" }, h("h2", {}, part.title), h("p", {}, part.text))));
      break;
    case "contact":
      body.append(h("h2", { class: "title" }, t("contact")), supportForm(context));
      break;
    case "support":
      body.append(supportPage(context, location.pathname, context.supportToken ?? ""));
      break;
    case "verifyEmail": {
      // CLI-119, AUTH-49: the link of the email proves the address; it works on any device.
      const result = h("p", { role: "status" }, t("verifyEmailWait"));
      const card = h("section", { class: "card column" }, h("h2", {}, t("verifyEmailTitle")), result, error);
      body.append(card);
      const token = new URLSearchParams(location.search).get("token") ?? "";
      api.proveEmailLink(token).then(
        () => {
          result.textContent = t("verifyEmailDone");
          card.append(enterButton(t("login")));
        },
        failure => {
          result.textContent = "";
          if (failure instanceof ApiError && failure.code === "merge_needed") {
            context.go("/dashboard/security?merge=1");
            return;
          }
          failed(failure);
        });
      break;
    }
    case "revoke": {
      // CLI-160, NTF-16: the token is after "#", so it is in no request line and no log until the owner presses the button.
      const token = location.hash.slice(1);
      const result = h("p", { role: "status" }, t("revokeText"));
      const end: HTMLButtonElement = h("button", { type: "button", class: "danger" }, t("revokeButton"));
      end.onclick = () => {
        end.disabled = true;
        api.revokeSessions(token).then(
          answer => {
            end.remove();
            result.textContent = t("revokeDone").replace("{n}", String(answer.ended));
            card.append(enterButton(t("login")));
          },
          failure => {
            end.disabled = false;
            failed(failure);
          });
      };
      const card = h("section", { class: "card column" }, h("h2", {}, t("revokeTitle")), result, end, error);
      body.append(card);
      break;
    }
    case "oauthLogout": {
      // AUTH-64: an app asks to log the person out; Dalan's own session ends only on Yes. The way back is the server's answer.
      const query = location.search.startsWith("?") ? location.search.slice(1) : location.search;
      const result = h("p", { role: "status" }, t("loading"));
      const buttons = h("div", { class: "row" });
      const card = h("section", { class: "card column" }, h("h2", {}, t("oauthLogoutTitle")), result, buttons, error);
      body.append(card);
      const done = (loggedOut: boolean) => {
        result.textContent = t(loggedOut ? "oauthLogoutDone" : "oauthLogoutStayed");
        buttons.replaceChildren(linkButton("/", t("home"), { go: path => context.go(path) }));
      };
      const show = (answer: LogoutAnswer) => {
        if ("redirect" in answer) return location.assign(answer.redirect);
        if ("logged_out" in answer) return done(answer.logged_out);
        const site = answer.logout.url ? hostOf(answer.logout.url) : null;
        result.textContent = (site ? t("oauthLogoutFrom").replace("{site}", "⁨" + site + "⁩") + " " : "")
          + t("oauthLogoutAsk").replace("{name}", answer.logout.name);
        const press = (value: "yes" | "no") => {
          buttons.querySelectorAll("button").forEach(button => { button.disabled = true; });
          api.oauthLogout(query, value).then(show, failure => {
            buttons.querySelectorAll("button").forEach(button => { button.disabled = false; });
            failed(failure);
          });
        };
        buttons.replaceChildren(
          h("button", { type: "button", class: "primary", onclick: () => press("yes") }, t("oauthLogoutYes")),
          h("button", { type: "button", onclick: () => press("no") }, t("oauthLogoutNo")));
      };
      api.oauthLogout(query, null).then(show, failure => {
        result.textContent = "";
        buttons.replaceChildren(linkButton("/", t("home"), { go: path => context.go(path) }));
        failed(failure);
      });
      break;
    }
    case "changelog": {
      // CLI-145: every release of main, newest first, made by the build from the code history; fixes have a tag.
      const list = h("ol", { class: "changelog", dir: "ltr" });
      body.append(h("h2", { class: "title" }, t("changelog")), h("p", { class: "note" }, t("changelogNote")), h("section", { class: "card" }, list), error);
      fetch("/changelog.json").then(response => response.ok ? response.json() as Promise<ChangelogEntry[]> : Promise.reject(new Error(String(response.status)))).then(
        entries => list.replaceChildren(...entries.length ? entries.map(entry => h("li", { class: entry.fix ? "fix" : "" },
          h("span", { class: "head" }, changelogHead(entry)),
          entry.fix ? h("span", { class: "tag-fix" }, t("changelogFix")) : "",
          h("span", { class: "what" }, entry.pr ? `${entry.title} (#${entry.pr})` : entry.title))) : [h("li", { class: "note" }, t("changelogEmpty"))]),
        failed);
      break;
    }
    case "showcase": {
      // CLI-202: the list keeps a screen of room until it is here, so nothing under it jumps.
      const catalog = h("div", { class: "showcase-catalog", "aria-busy": "true" });
      body.append(h("h2", { class: "title" }, t("showcaseTitle")), fromDalanJump(lang), catalog,
        h("h2", {}, lang === "fa" ? "بات‌ها" : "Bots"));
      showcase(body);
      // CLI-202: Dalan's own product, after the customers' work and apart from it.
      body.append(fromDalan(lang, n, context.go));
      void showBuilt(catalog, lang, context.go).catch(failed).finally(() => catalog.removeAttribute("aria-busy"));
      break;
    }
    case "notFound":
      body.append(notFoundSection(t, context.go));
      break;
    case "guide": {
      const navigation = { go: context.go, before: closeMenu };
      // CLI-38: the install steps wait until the person picks a plan.
      // CLI-180: three equal cards. The home page's console card opens its page; here everything opens a guide.
      const planIcons: (keyof typeof icons)[] = ["gate", "globe", "terminal"];
      body.append(h("h2", { class: "title" }, t("guideChoose")), h("div", { class: "choices three" }, ...products[lang].map((product, i) =>
        h("article", {},
          h("div", { class: "card-head" },
            h("span", { class: "badge-icon" }, icon(planIcons[i]!)),
            h("h3", {}, product.title)),
          h("span", { class: "label" }, product.label),
          h("p", {}, product.text),
          linkButton(product.href === "/console" ? consoleGuidePath : product.href, labels[lang].getStarted, { ...navigation, variant: "primary" })))),
        // CLI-97: a site's visitors can log in with Dalan.
        h("div", { class: "row wrap guide-login" }, h("p", { class: "note" }, t("guideLoginAsk")), linkButton("/guide/login", t("guideLoginLink"), navigation)));
      break;
    }
    case "guideBot":
      // CLI-111: the setup flow; a visitor sees every step, and the token step asks them to log in.
      body.append(h("h2", { class: "title" }, t("guideTitle")), h("p", { class: "note intro" }, t("botFlowIntro")));
      withNumbers(values => body.append(botFlow(flowContext(values))));
      break;
    case "guideLogin":
      // CLI-97: both ways of Login with Dalan, for everyone; the server knows none of these steps, so each is done by Next.
      body.append(h("h2", { class: "title" }, t("guideLoginTitle")), h("p", { class: "note" }, t("guideLoginNote")),
        h("div", { class: "row" }, linkButton("#quick-start", t("loginQuickStart"), { small: true })));
      withNumbers(values => {
        body.append(stepper({ steps: loginGuideSteps(lang, values), done: [], t, n }));
        void import("./loginReference.ts").then(({ loginReference }) => {
          if (!body.isConnected) return;
          const reference = loginReference(lang, values.site_url, t);
          body.append(reference);
          // main.ts checks the fragment before the settings and reference arrive.
          const target = document.getElementById(location.hash.slice(1));
          if (target && reference.contains(target)) target.scrollIntoView();
        }).catch(failed);
      });
      break;
    case "guideConsole":
      // CLI-162: the whole way in; a visitor reads every step, and only what needs an account asks them to log in.
      body.append(h("h2", { class: "title" }, t("guideConsoleTitle")), h("p", { class: "note intro" }, ...words(lang, t("guideConsoleIntro"))));
      withNumbers(values => body.append(consoleFlow({ lang, t, n, siteUrl: values.site_url, domain: values.sites_domain ?? "", user: context.user, enter: context.enter, go: context.go })));
      break;
    case "guideSite":
    case "guideDomain":
      body.append(h("h2", { class: "title" }, t(page === "guideSite" ? "guideSiteTitle" : "guideDomainTitle")),
        h("p", { class: "note intro" }, t(page === "guideSite" ? "siteFlowIntro" : "guideDomainIntro")));
      // CLI-66: a visitor logs in first; the steps come after the login, at this same address (CLI-63).
      if (!context.user) {
        body.append(h("section", { class: "card" },
          h("p", {}, t("guideLoginFirst")),
          h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: () => context.enter() }, t("login")))));
        break;
      }
      // CLI-111: a user who is not a builder yet sees the way to become one first.
      if (context.user.builder !== "approved" && !context.user.admin) {
        body.append(h("section", { class: "card" }, h("p", {}, t("phoneRequired")),
          h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: () => context.go("/account/profile") }, t("verifyPhone")))));
        break;
      }
      // CLI-161: the domain guide needs no public numbers.
      if (page === "guideDomain") body.append(domainFlow({ t, n, go: context.go }, location.search));
      else withNumbers(values => body.append(siteFlow(flowContext(values))));
      break;
  }

  // CLI-26: only what Dalan does, its features and its plans. No install steps: they wait in the guide of each plan.
  function landingPage(target: HTMLElement): void {
    const label = (text: string) => h("span", { class: "label" }, text);
    const soon = () => h("span", { class: "soon" }, labels[lang].soon);
    /** A list with a tick before each item; the tick sits on the first line of the text (docs/UI.md). */
    const ticks = (items: Node[][]) => h("ul", { class: "ticks" }, ...items.map(item => h("li", {}, icon("check"), ...item)));
    const featureIcons: (keyof typeof icons)[] = ["home", "shield", "offline"];
    const offerIcons: (keyof typeof icons)[] = ["gate", "shield", "terminal", "globe"];
    // CLI-104: a colour per card; the products are green, blue and amber, the offers green, amber, violet and blue.
    const planTones = ["green", "blue", "amber"];
    const planIcons: (keyof typeof icons)[] = ["gate", "globe", "terminal"];
    const offerTones = ["green", "amber", "violet", "blue"];
    /** CLI-103: a big section title in the display font. */
    const title = (text: string) => h("h2", { class: "landing-title" }, text);
    // CLI-104: in the "What you get" and "Why Dalan" cards the icon and the title share one line (.card-head).
    /** CLI-105: the names twice in a row, so the loop has no seam; the second copy is for the eye only. */
    const names = (hidden: boolean) => h("ul", hidden ? { "aria-hidden": "true" } : {}, ...stripNames.map(name => h("li", {}, ...logo(name), wordmarkLogos.has(name) ? h("span", { class: "sr-only" }, name) : name)));
    const tryPart = h("section", { id: "try", class: "try-now tone-violet" },
      h("span", { class: "badge-icon" }, icon("share")),
      label(tryNow[lang].label),
      h("h2", { class: "landing-title" }, tryNow[lang].title, h("br"), h("em", {}, tryNow[lang].glow)),
      h("p", {}, tryNow[lang].text));
    target.append(
      h("section", { class: "hero" },
        h("h2", {}, hero[lang].title, h("br"), h("span", { class: "accent" }, hero[lang].glow)),
        h("p", { class: "lead" }, hero[lang].text),
        h("div", { class: "row" }, startButton())),
      h("section", { class: "strip", "aria-label": stripLabel[lang] },
        h("div", { class: "rail", dir: "ltr" }, h("div", { class: "track" }, names(false), names(true)))),
      h("section", { id: "plans", class: "products" },
        label(labels[lang].plans),
        title(labels[lang].plansTitle),
        h("div", { class: "cards" }, ...products[lang].map((product, i) => productCard(product, planIcons[i]!, planTones[i]!)))),
      // CLI-201: the console has more to show than a card holds.
      h("section", { class: "console-part tone-amber" },
        h("div", { class: "console-part-text" },
          label(labels[lang].consoleName),
          title(consolePart[lang].title),
          ticks(consolePart[lang].points.map(point => [h("span", {}, ...words(lang, point))])),
          h("div", { class: "row" }, linkButton("/console", consolePart[lang].more, { go: context.go }))),
        deviceFrame("threads", lang)),
      tryPart,
      h("section", { id: "offers", class: "offers" },
        label(labels[lang].offers),
        title(labels[lang].offersTitle),
        h("div", { class: "groups" }, ...offers[lang].map((group, i) => h("article", { class: `tone-${offerTones[i]}` },
          h("div", { class: "card-head" }, h("span", { class: "badge-icon" }, icon(offerIcons[i]!)), h("h3", {}, group.title)),
          h("p", {}, group.text),
          ticks(group.items.map(item => [h("span", {}, item.text), ...(item.soon ? [soon()] : [])])))))),
      h("section", { id: "features", class: "features" },
        label(labels[lang].why),
        h("div", { class: "cards" }, ...landing[lang].map((message, i) => h("article", {},
          h("div", { class: "card-head" }, h("span", { class: "bubble" }, icon(featureIcons[i]!)), h("h3", {}, message.title)), h("p", {}, message.text))))),
      h("section", { class: "security" },
        title(labels[lang].security),
        ticks(security[lang].map(item => [h("span", {}, item)]))),
      h("section", { class: "cta" },
        h("h2", {}, closing[lang].title, h("br"), h("span", { class: "accent" }, closing[lang].glow)),
        h("p", {}, closing[lang].text),
        h("div", { class: "row wrap" }, startButton(), link("/showcase", t("showcase"), "button"))));
    // The install line needs the site address from the public settings; the links come right away.
    const links = h("div", { class: "row wrap more" },
      link("/guide/site", tryNow[lang].site, "button arrow"), link("/guide/bot", tryNow[lang].bot, "button arrow"));
    for (const a of links.children) a.append(icon("arrow"));
    tryPart.append(links);
    (numbers ??= api.publicSettings()).then(values => links.before(installLine(values.site_url), demo(values)), () => numbers = null);
  }

  /** CLI-26, CLI-135: the install line: a round button per system (this visitor's chosen first), then the command and Copy. */
  function installLine(siteUrl: string): HTMLElement {
    let device = guessDevice(typeof navigator === "object" ? navigator.userAgent : "");
    const pill = () => commandPill(siteCommands(device, siteUrl, "", "", 3000, "").install, t, { powershell: device === "windows" });
    let line = pill();
    const systems = osPicker(t, devices, device, picked => {
      device = picked;
      const next = pill();
      line.replaceWith(next);
      line = next;
    });
    return h("div", { class: "install" }, systems, line);
  }

  /**
   * CLI-106: the live demo, drawn in the page (no video, rule 7): a browser shows the site at its public address, and the
   * terminal beside it types the commands that put it online, then logs each page the visitor opens in that browser.
   */
  function demo(values: PublicNumbers): HTMLElement {
    const site = new URL(values.site_url);
    const domain = values.sites_domain || site.host;
    // Built from parts: the built client names no host of its own (CLI-03).
    const local = "http" + "://localhost:3000";
    const address = `${site.protocol}//mysite.${domain}`;
    const still = matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;
    // Left to right inside; the terminal box itself follows the page, so it sits at the end corner in both languages.
    const screen = h("pre", { dir: "ltr" });
    const log = h("div", { class: "log", "aria-live": "polite" });
    const two = (value: number) => String(value).padStart(2, "0");
    const logLine = (path: string) => {
      const now = new Date();
      log.prepend(h("div", {}, h("span", { class: "time" }, `[${two(now.getHours())}:${two(now.getMinutes())}:${two(now.getSeconds())}]`), " ",
        h("span", { class: "method" }, "GET"), " ", h("span", { class: "path" }, path.padEnd(10)), " ", h("span", { class: "status" }, "200")));
      while (log.children.length > 4) log.lastElementChild!.remove();
    };
    // Each step: a command typed letter by letter, or lines that come at once.
    const steps: { command?: string; lines?: [string, string][] }[] = [
      { command: "node index.js &" },
      { lines: [[`Listening on ${local} ...`, "dim"]] },
      { command: "dalan http 3000 --name mysite" },
      { lines: [[`Connecting to ${values.site_url} ...`, "dim"], [`Online: ${address}  ->  ${local}`, "ok"], ["Press Ctrl+C to stop.", "dim"], ["-------------", "dim"]] },
    ];
    let ready = false;
    const finish = () => { ready = true; screen.append(log); logLine("/"); };
    const draw = async () => {
      const wait = (ms: number) => new Promise(done => setTimeout(done, still ? 0 : ms));
      for (const step of steps) {
        if (step.command) {
          const typed = h("span", { class: "typed" });
          screen.append(h("span", { class: "prompt" }, "$ "), typed, "\n");
          for (const letter of step.command) {
            typed.textContent += letter;
            if (!still) await wait(45);
          }
          await wait(350);
        }
        for (const [text, kind] of step.lines ?? []) {
          screen.append(h("span", { class: kind }, text), "\n");
          await wait(250);
        }
      }
      finish();
    };
    if (still) {
      for (const step of steps) {
        if (step.command) screen.append(h("span", { class: "prompt" }, "$ "), h("span", { class: "typed" }, step.command), "\n");
        for (const [text, kind] of step.lines ?? []) screen.append(h("span", { class: kind }, text), "\n");
      }
      finish();
    } else if (typeof IntersectionObserver === "function") {
      // The typing starts when the demo comes into view, once.
      const watch = new IntersectionObserver(entries => {
        if (!entries.some(entry => entry.isIntersecting)) return;
        watch.disconnect();
        void draw();
      });
      queueMicrotask(() => watch.observe(screen));
    } else void draw();

    // The browser: the public address on top, the site's links; each click is one request in the terminal's log.
    const view = h("div", { class: "view" });
    const open = (index: number) => {
      links.forEach((button, i) => i === index ? button.setAttribute("aria-current", "page") : button.removeAttribute("aria-current"));
      view.className = `view page-${index}`;
    };
    const links: HTMLElement[] = demoSite[lang].pages.map((page, i) => h("button", {
      type: "button",
      onclick: () => {
        open(i);
        if (ready) logLine(page.path);
      },
    }, page.label));
    view.append(h("span"), h("span"), h("span"), h("span"), h("span"), h("span"));
    open(0);
    const browser = h("div", { class: "browser" },
      h("div", { class: "bar" }, h("i"), h("i"), h("i"), h("span", { class: "address", dir: "ltr" }, address)),
      h("div", { class: "site" }, h("div", { class: "site-head" }, h("strong", {}, demoSite[lang].name), h("nav", {}, ...links)), view));
    return h("figure", { class: "demo" }, browser,
      h("div", { class: "terminal" }, h("div", { class: "bar", "aria-hidden": "true" }, h("i"), h("i"), h("i")), screen));
  }

  /** A plan: its traffic picture (from, Dalan with its guards, to) and "Get started", which opens its guide. */
  function productCard(product: Product, name: keyof typeof icons, tone: string): HTMLElement {
    return h("article", { class: `product tone-${tone}` },
      h("span", { class: "badge-icon" }, icon(name)),
      h("span", { class: "label" }, product.label),
      h("h3", {}, product.title),
      h("p", {}, ...words(lang, product.text)),
      h("figure", { class: "traffic" },
        h("span", { class: "tag" }, product.from),
        h("span", { class: "wire" }),
        h("div", { class: "hub-row" },
          h("span", { class: "hub" }, icon("gate")),
          h("ul", { class: "guards ticks" }, ...product.guards.map(guard => h("li", {}, icon("check"), h("span", {}, guard))))),
        h("span", { class: "wire" }),
        // CLI-107: the fork carries the traffic from the middle out to both branches.
        h("div", { class: "split" }, h("span", { class: "fork", "aria-hidden": "true" }, h("i"), h("i")),
          ...product.branches.map(branch => h("div", { class: "branch" },
          h("span", { class: "wire" }),
          h("span", { class: "tag", dir: "ltr" }, branch.via),
          h("span", { class: "wire" }),
          h("span", { class: "box" }, icon("computer"), h("span", { dir: "auto" }, branch.to))))),
        h("span", { class: "frame-label" }, product.frame)),
      link(product.href, labels[lang].getStarted, "button learn"));
  }

  // CLI-28: listed bots, a category filter and "more" while a full page came back.
  function showcase(target: HTMLElement): void {
    const list = h("ul", { class: "bots showcase" });
    const filter = h("nav", { class: "row wrap tabs" });
    const more = h("button", { type: "button", hidden: true }, t("more"));
    let category = "";
    let after: number | undefined;

    const card = (bot: ShowcaseBot) => h("li", {},
      h("a", {
        class: "row-open",
        href: `/@${bot.username}`,
        onclick: event => {
          event.preventDefault();
          context.go(`/@${bot.username}`);
        },
      },
      // CLI-50: the bot icon, or the first letter.
      botFace(bot),
      h("span", { class: "column" },
        h("strong", { dir: "auto" }, bot.name),
        h("span", { dir: "ltr" }, `@${bot.username} · ${categoryName(language.current, bot.category)}`),
        h("span", { dir: "auto" }, bot.description))));

    async function load(reset: boolean): Promise<void> {
      if (reset) {
        after = undefined;
        list.replaceChildren();
      }
      const answer = await api.showcase(category, after);
      filter.replaceChildren(...["", ...answer.categories].map(key => h("button", {
        type: "button",
        class: key === category ? "primary" : "",
        onclick: () => {
          category = key;
          load(true).catch(failed);
        },
      }, key ? categoryName(language.current, key) : t("allCategories"))));
      list.append(...answer.bots.map(card));
      if (list.childElementCount === 0) list.append(h("li", { class: "note" }, t("noShowcase")));
      after = answer.bots.at(-1)?.id;
      // An empty page is the end.
      more.hidden = answer.bots.length === 0;
    }
    more.addEventListener("click", () => void load(false).catch(failed));
    target.append(h("p", { class: "note" }, t("showcaseNote")), filter, list, more);
    load(true).catch(failed);
  }

  // CLI-42: FAQ and privacy live here, not in the header. CLI-56: about and contact too.
  const column = (title: string, ...items: Node[]) => h("div", { class: "column" }, h("span", { class: "label" }, title), ...items);
  // CLI-72: the version comes from the public settings (/health is private, OPS-06), once per page load;
  // when they fail the line has no version.
  const copyright = h("p", { class: "copyright" });
  const drawCopyright = (version: string | null | undefined) => {
    const line = footerLine(language.current, version, new Date());
    copyright.replaceChildren(line.text);
    if (line.version) copyright.append(" ", h("span", { dir: "ltr" }, line.version));
  };
  drawCopyright(null);
  (numbers ??= api.publicSettings()).then(settings => drawCopyright(settings.version), () => numbers = null);
  const footer = h("footer", { class: "site" },
    h("div", { class: "columns" },
      column(labels[lang].product, ...products[lang].map(product => link(product.href, product.href === "/console" ? labels[lang].consoleName : product.label)), link("/showcase", t("showcase"))),
      column(labels[lang].resources, link("/guide", t("guide")), link("/faq", t("faq")), link("/privacy", t("privacy")),
        link(preferencesPath, privacyPrefs[lang].settings), link("/changelog", t("changelog")),
        h("a", { class: "nav", href: "/llms.txt" }, "llms.txt"), h("a", { class: "nav", href: "/dalan.mjs" }, "dalan.mjs")),
      column(t("appName"), link("/about", t("about")), link("/contact", t("contact")))),
    copyright,
    h("div", { class: "wordmark", "aria-hidden": "true" }, t("appName")));
  return h("main", { class: "public" }, header, error, h("div", { class: "scroller page" }, body, footer));
}
