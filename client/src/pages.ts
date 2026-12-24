// Pure logic and long texts of the public pages (CLI-26 to CLI-29), kept apart so tests run without a browser.
// The owner may change these texts; a lawyer should read them before the public launch (DESIGN section 13).

import { dashboardAddress, dashboardPath } from "./settings/model.ts";
import { codeIn } from "./botPasskey.ts";
import { stripLogos } from "./logos.ts";

export type Lang = "fa" | "en";

/** ADM-14: the numbers the pages print. They come from the server, never from this file (rule 4). */
export interface PublicNumbers {
  history_messages: number;
  history_days: number;
  access_log_days: number;
  file_days: number;
  update_expiry_seconds: number;
  /** ADM-15: the addresses, for the ready prompt. */
  site_url: string;
  bot_api_url: string;
  /** ADM-17: the longest contact message. */
  contact_max_length: number;
  support_subject_max_length?: number;
  /** CLI-72: the running version, like v1.1.3 (OPS-17); "dev" on a local run. */
  version?: string;
  /** CLI-97: the sites domain (empty: sites are off), for the guide of Login with Dalan. */
  sites_domain?: string;
}

/** CLI-26: which screen an address shows. Unknown addresses never reach the page: the server answers 404. */
export type Page = "landing" | "console" | "privacy" | "privacyPreferences" | "faq" | "showcase" | "guide" | "about" | "contact" | "changelog" | "guideBot" | "guideSite" | "guideDomain" | "guideConsole" | "guideLogin" | "login"
  | "verifyEmail" | "revoke" | "support" | "oauthLogout"
  | "authorize"
  | "dashboard" | "chat" | "notFound";


/** CLI-49: the username of a bot's own page (`/bots/<username>`), or null. */
export function botPageUsername(path: string): string | null {
  // A bot username starts with a letter (REL-36), so "/bots/7" is no bot page.
  const name = /^\/bots\/([A-Za-z][A-Za-z0-9_]*)$/.exec(path)?.[1];
  return name && name !== "new" ? name : null;
}

/** CLI-81, CLI-187: a check started before the dashboard fix still comes back to /bots/<username>. */
export function dashboardRedirect(path: string, search: string, hash: string): string | null {
  const moved = dashboardAddress(path);
  if (!moved) return null;
  // Only the bot page consumes this fragment. takeCode removes it before the first bot request.
  return moved + search + (botPageUsername(path) && codeIn(hash) ? hash : "");
}

export function pageFor(path: string, loggedIn: boolean): Page {
  // CLI-199: the product page of Dalan Console.
  // CLI-56, CLI-57: about and contact are public too.
  // CLI-145: the changelog is public too.
  if (["/console", "/privacy", "/faq", "/showcase", "/guide", "/about", "/contact", "/changelog"].includes(path)) return path.slice(1) as Page;
  // CLI-38: the guide of each plan.
  if (path === "/guide/bot") return "guideBot";
  if (path === "/guide/site") return "guideSite";
  // CLI-161: an app on the builder's own domain.
  if (path === "/guide/domain") return "guideDomain";
  if (path === "/guide/console") return "guideConsole";
  // CLI-97: the guide of Login with Dalan; AUTH-41: its consent screen, after Dalan's own login.
  if (path === "/guide/login") return "guideLogin";
  // CLI-119: the email proof link (AUTH-49) works logged in or not.
  if (path === "/verify-email") return "verifyEmail";
  if (/^\/support(?:\/(?:verify|[1-9][0-9]*))?$/.test(path)) return "support";
  // CLI-160, NTF-16: the revoke link of a security alert works logged in or not.
  if (path === "/revoke") return "revoke";
  // CLI-132: the privacy preferences of the cookie pill.
  if (path === "/privacy-preferences") return "privacyPreferences";
  if (path === "/oauth/authorize") return loggedIn ? "authorize" : "login";
  // AUTH-64: the logout page of Login with Dalan works logged in or not.
  if (path === "/oauth/logout") return "oauthLogout";
  if (path.startsWith("/@")) return loggedIn ? "chat" : "login";
  // CLI-81: the dashboard; the old addresses move into it after login (dashboardAddress), so a visitor is asked to log in.
  if (path === dashboardPath || path.startsWith(`${dashboardPath}/`)) return loggedIn ? "dashboard" : "login";
  if (dashboardAddress(path)) return loggedIn ? "dashboard" : "login";
  // CLI-40: an address we do not know is a closed gate, not the landing page.
  return path === "/" || path === "" ? "landing" : "notFound";
}

/** CLI-26: the three messages of DESIGN section 13, in this order. Never "free tunnel". */
export const landing: Record<Lang, { title: string; text: string }[]> = {
  fa: [
    { title: "برنامه‌ی خود را روی کامپیوتر خودتان اجرا کنید", text: "بات یا سایت شما روی کامپیوتر خانه یا محل کارتان اجرا می‌شود. دالان کاربران را به آن وصل می‌کند. لازم نیست سرور بخرید یا تنظیمات مودم و اینترنت را تغییر دهید." },
    { title: "کاربران واقعی، تأییدشده با ایمیل یا پیامک", text: "دالان کاربران را از طریق ایمیل یا پیامک تأیید می‌کند. لازم نیست خودتان سیستم ورود بسازید." },
    { title: "حتی در زمان قطعی اینترنت بین‌الملل کار می‌کند", text: "سرورهای دالان در ایران هستند. کاربران حتی هنگام قطع اینترنت بین‌الملل می‌توانند با بات شما گفت‌وگو کنند." },
  ],
  en: [
    { title: "Run your app from your own computer", text: "Dalan connects users to the bot or site running on your home or office computer. You don't need to buy a server or change your modem or internet settings." },
    { title: "Get real users, verified by email or SMS", text: "Every Dalan user is verified by email or SMS. You do not need to build a login." },
    { title: "Keep working when outside links are down", text: "Dalan's servers are inside the country. Your bot and its users still reach each other when links to the outside world are down." },
  ],
};

/** CLI-56: what Dalan does, for the about page. One language is shown at a time; no owner name. */
export const about: Record<Lang, { title: string; text: string }[]> = {
  fa: [
    { title: "دالان چیست؟", text: "با سرویس ایرانی دالان می‌توانید بات یا سایتی را که روی کامپیوتر خانه یا محل کارتان اجرا می‌شود در دسترس همه قرار دهید. کاربران در دالان با بات شما گفت‌وگو می‌کنند یا سایت شما را باز می‌کنند. نیازی به خرید سرور یا تنظیم مودم نیست." },
    { title: "چه خدماتی می‌دهیم؟", text: "دالان پیام‌های کاربران را به بات شما و پاسخ‌های بات را به کاربران می‌رساند. برای استفاده از بات تلگرام در دالان کافی است آدرس سرور و توکن را عوض کنید. اگر روی کامپیوترتان سایتی دارید، دالان یک آدرس ثابت به آن می‌دهد تا همه بتوانند به آن دسترسی داشته باشند." },
    { title: "چرا دالان؟", text: "سرورهای دالان در ایران هستند. بنابراین بات‌ها و سایت‌ها در زمان قطعی اینترنت بین‌الملل هم در دسترس کاربران می‌مانند. هویت همه‌ی کاربران با ایمیل یا پیامک تأیید می‌شود و شماره‌ی موبایل کاربران هرگز به بات‌ها داده نمی‌شود." },
    { title: "برای چه کسانی؟", text: "برای برنامه‌نویسان، کسب‌وکارهای کوچک و هر کسی که می‌خواهد بات یا برنامه‌ی خود را بدون هزینه‌ی سرور در اختیار کاربران ایرانی قرار دهد." },
  ],
  en: [
    { title: "What is Dalan?", text: "Dalan makes the bot or site running on your home or office computer available online. Users talk to your bot or open your site through Dalan. You do not need to buy a server or set up your modem." },
    { title: "What we offer", text: "Bots: Dalan brings your users' messages to your bot and its answers back to them; bots written for Telegram work on Dalan with no code change; only the server address and the token change. Sites: a website that runs on your computer gets a fixed address that everyone can open." },
    { title: "Why Dalan", text: "Dalan's servers are inside the country, so bots and sites stay reachable when links to the outside world are down. Every user is verified by email or SMS, and a bot never gets a user's phone number." },
    { title: "Who it is for", text: "Developers, small businesses and anyone who wants to bring a bot or an app to their users without paying for a server." },
  ],
};

/** CLI-26, CLI-136: the hero at the top of the landing page: a few words, like ngrok's (owner, 2026-11-29). `glow` is drawn in the accent on its own line. */
export const hero: Record<Lang, { title: string; glow: string; text: string }> = {
  fa: {
    title: "بات و سایت شما،",
    glow: "آنلاین از خانه",
    text: "رایگان. بدون سرور، بدون تنظیم مودم.",
  },
  en: {
    title: "Your bot and site,",
    glow: "online from home",
    text: "Free. No server, no modem setup.",
  },
};

export interface Product {
  label: string; title: string; text: string; soon: boolean;
  /** Where its button goes: the plan's guide (CLI-38), or the console's own page (CLI-199). */
  href: "/guide/bot" | "/guide/site" | "/console";
}

/** A product with a traffic picture. `branches`: the traffic splits in two below Dalan; `frame` names the place both branches run in. */
export interface HomeProduct extends Product {
  from: string; guards: string[];
  branches: { via: string; to: string }[]; frame: string;
}

/** CLI-26: the product cards of the home page, bots and sites, and the words of their traffic pictures. */
export const homeProducts: Record<Lang, HomeProduct[]> = {
  fa: [
    { label: "بات", title: "مسیری امن میان کاربران و بات شما", text: "بات روی کامپیوتر شما اجرا می‌شود و به پیام‌های کاربران در دالان پاسخ می‌دهد. می‌توانید بات تلگرام خود را بدون تغییر در کد روی دالان اجرا کنید. کافی است آدرس سرور را به آدرس دالان تغییر دهید.", soon: false, href: "/guide/bot",
      from: "کاربران تأییدشده", branches: [{ via: "پیام", to: "@shop_bot" }, { via: "پیام", to: "@game_bot" }], frame: "کامپیوتر شما · در خانه", guards: ["جلوگیری از سوءاستفاده", "بررسی امنیتی پیش از ارسال پیامک", "ثبت گزارش ورودها"] },
    { label: "سایت‌ها", title: "سایت روی کامپیوتر شما، با یک آدرس ثابت", text: "برنامه‌ی رابط دالان را روی کامپیوترتان نصب کنید تا همه بتوانند سایت شما را با یک آدرس ثابت باز کنند.", soon: false, href: "/guide/site",
      from: "بازدیدکنندگان", branches: [{ via: "/", to: "localhost:3000" }, { via: "/api", to: "localhost:8080" }], frame: "کامپیوتر شما", guards: ["آدرس امن (HTTPS)", "آدرس ثابت", "ثبت گزارش ورودها"] },
  ],
  en: [
    { label: "Bots", title: "A passage between users and your bot", text: "Your bot runs on your computer and replies to messages in Dalan. You can run your Telegram bot on Dalan with no code change. Just use Dalan's server address.", soon: false, href: "/guide/bot",
      from: "Verified users", branches: [{ via: "messages", to: "@shop_bot" }, { via: "messages", to: "@game_bot" }], frame: "Your computer · at home", guards: ["Abuse limits", "Robot check before SMS", "Login log"] },
    { label: "Sites", title: "A site on your computer, at a fixed address", text: "Install the Dalan program on your computer to make your site available to everyone at a fixed address.", soon: false, href: "/guide/site",
      from: "Visitors", branches: [{ via: "/", to: "localhost:3000" }, { via: "/api", to: "localhost:8080" }], frame: "Your computer", guards: ["Safe address (HTTPS)", "Fixed address", "Login log"] },
  ],
};

/** All the products, for the guide page (CLI-180) and the footer; all are built (CLI-39). The home page tells the console with `consolePart`. */
export const products: Record<Lang, Product[]> = {
  // CLI-200: only what the console really does (openspec change m369, design.md section 1).
  fa: [...homeProducts.fa, { label: "کنسول", title: "دستیارها و کامپیوترتان، از هر جا", text: "ابزاری بر پایه‌ی هوش مصنوعی برای مدیریت هوشمند دستیارها و کار با کامپیوترتان از راه دور: از گوشی کار را به Claude یا Codex بسپارید و در ترمینال دستور اجرا کنید.", soon: false, href: "/console" }],
  en: [...homeProducts.en, { label: "Console", title: "Your assistants and computer, anywhere", text: "An AI-first tool that manages your AI assistants smartly and lets you work on your computer from anywhere: hand work to Claude or Codex from your phone and run commands in a terminal.", soon: false, href: "/console" }],
};

/** `soon`: not built yet; the name of the open change in openspec/changes that will build it (CLI-37). A client test fails when it is archived. */
export interface OfferGroup { title: string; text: string; items: { text: string; soon?: string }[] }

/** CLI-37: what you get. The first three groups are built today; in the last one the built things come first, the rest says "soon". */
export const offers: Record<Lang, OfferGroup[]> = {
  fa: [
    { title: "پیام‌رسانی بات", text: "انتقال پیام میان کاربران و باتی که روی کامپیوتر شما اجرا می‌شود.", items: [
      { text: "بات‌های تلگرام کار می‌کنند؛ کافی است آدرس سرور را در Bot API تغییر دهید" },
      { text: "با اینترنت معمولی خانه کار می‌کند؛ تنظیم مودم لازم نیست" },
      { text: "پشتیبانی از دکمه، منوی دستورها، فایل، پیام سنجاق‌شده و ویرایش پیام" },
      { text: "نمایش وضعیت اتصال بات و نشان «تحویل نشد»" },
      { text: "اعلان پیام‌های جدید برای کاربران" },
      { text: "معرفی بات شما به کاربران جدید در نمونه‌کارها" },
    ] },
    { title: "کاربران و امنیت", text: "کاربران واقعی، بدون نیاز به ساخت سیستم ورود.", items: [
      { text: "کاربران تأییدشده با گیت‌هاب، ایمیل یا کد پیامکی" },
      { text: "بات هرگز شماره‌ی موبایل کاربر را نمی‌بیند" },
      { text: "جلوگیری از سوءاستفاده در همه‌ی بخش‌ها و بررسی امنیتی پیش از هر پیامک" },
      { text: "توکن بات و کلید دسترسی به‌صورت امن نگهداری می‌شوند" },
      { text: "ثبت IP، پورت و زمان هر اتصال، مطابق قانون" },
    ] },
    { title: "ابزارهای توسعه‌دهنده", text: "بات بسازید و مدیریت کنید؛ به‌صورت دستی یا با کمک هوش مصنوعی.", items: [
      { text: "ابزار خط فرمان dalan.mjs" },
      { text: "سرور MCP برای دستیارهای هوش مصنوعی" },
      { text: "امکان حذف کلید دسترسی در هر زمان" },
      { text: "فایل llms.txt برای معرفی دالان به هوش مصنوعی" },
    ] },
    { title: "سایت‌ها و API", text: "سایت یا API روی کامپیوتر شما، با یک آدرس ثابت.", items: [
      { text: "سایت روی کامپیوتر شما با یک آدرس ثابت در دالان" },
      { text: "دامنه‌ی اختصاصی برای سایت شما، با آدرس امن (HTTPS)" },
      { text: "لینک پیش‌نمایش موقت برای نشان‌دادن کارتان به دیگران" },
      { text: "سرور MCP محلی شما، در دسترس دستیارهای هوش مصنوعی" },
      { text: "مشاهده و ارسال دوباره‌ی وب‌هوک‌ها", soon: "m356-webhook-inspector-replay" },
      { text: "بررسی امضای وب‌هوک پیش از رسیدن به شما", soon: "m358-webhook-signature" },
      { text: "محافظت از سایت با رمز عبور و فهرست IPهای مجاز", soon: "m357-site-password-ip-allowlist" },
      { text: "محافظت از API با کلید دسترسی و محدودیت تعداد درخواست‌ها", soon: "m359-api-keys-limits" },
    ] },
  ],
  en: [
    { title: "Bots", text: "Messages between users and the bot on your computer.", items: [
      { text: "Telegram bots work: change only the server address in the Bot API" },
      { text: "Works with a home internet connection, without modem setup" },
      { text: "Buttons, command menu, files, pinned and edited messages" },
      { text: "Bot online status and a \"not delivered\" mark" },
      { text: "New message alerts for users" },
      { text: "Showcase, so new users find your bot" },
    ] },
    { title: "Users and safety", text: "Real users, without building login yourself.", items: [
      { text: "Users verified by GitHub, email or SMS code" },
      { text: "Bots never see a user's mobile number" },
      { text: "Abuse limits everywhere, a robot check before each SMS" },
      { text: "Bot tokens and access keys stored safely" },
      { text: "IP, port and time of every connection logged, as required by law" },
    ] },
    { title: "Builder tools", text: "Make and manage bots by hand or with AI.", items: [
      { text: "Command line tool dalan.mjs" },
      { text: "MCP server for AI assistants" },
      { text: "Access keys you can delete any time" },
      { text: "An llms.txt page that explains Dalan to AI" },
    ] },
    { title: "Sites and API", text: "A site or API on your computer, at a fixed address.", items: [
      { text: "A site on your computer at a fixed Dalan address" },
      { text: "Your own domain for your site, with HTTPS" },
      { text: "Temporary preview links to show your work" },
      { text: "Your local MCP server, reachable by AI assistants" },
      { text: "See webhooks and send them again", soon: "m356-webhook-inspector-replay" },
      { text: "Webhook signatures checked before they reach you", soon: "m358-webhook-signature" },
      { text: "Password and IP allowlist in front of a site", soon: "m357-site-password-ip-allowlist" },
      { text: "Keys and limits in front of your API", soon: "m359-api-keys-limits" },
    ] },
  ],
};

/** CLI-26: what Dalan really does for safety (CLAUDE.md rules 5, 7, 8 and 13). */
export const security: Record<Lang, string[]> = {
  fa: ["کاربران تأییدشده با ایمیل یا پیامک", "بات هرگز شماره‌ی کاربر را نمی‌بیند", "نگهداری امن توکن بات", "نگهداری امن رمز عبور",
    "جلوگیری از سوءاستفاده در همه‌ی بخش‌ها", "بررسی امنیتی پیش از هر پیامک", "ثبت گزارش فعالیت‌های مدیر", "سرور در ایران", "بدون اسکریپت و فونت خارجی", "فقط HTTPS"],
  en: ["Users verified by email or SMS", "Bots never see phone numbers", "Bot tokens kept safe", "Passwords kept safe", "Abuse limits everywhere",
    "A robot check before each SMS", "Admin audit log", "Servers inside the country", "No foreign scripts or fonts", "HTTPS only"],
};

/** CLI-26, CLI-137: the strip under the hero: what Dalan works with. Names of apps, languages and tools, the same in both languages; each has its logo (logos.ts). */
export const stripNames: readonly string[] = Object.keys(stripLogos);
/** CLI-137: the strip has no words above it (owner, 2026-11-29); this is only its name for screen readers. */
export const stripLabel: Record<Lang, string> = {
  fa: "با پیام‌رسان‌ها، زبان‌ها و ابزارهای شما کار می‌کند",
  en: "Works with the apps, languages and tools you already use",
};

/** CLI-26: "Try it now": the one install line of the site agent, with links to both guides (owner, 2026-11-28). */
export const tryNow: Record<Lang, { label: string; title: string; glow: string; text: string; site: string; bot: string }> = {
  fa: { label: "سایت روی کامپیوتر شما", title: "سایت خود را از کامپیوتر خودتان آنلاین کنید", glow: "همین حالا",
    text: "برنامه‌ی رابط دالان را با یک دستور نصب کنید. سپس مراحل راه‌اندازی را در راهنما دنبال کنید.", site: "راهنمای سایت", bot: "راهنمای بات" },
  en: { label: "Share a local site", title: "Put a site on your computer online", glow: "Right now",
    text: "Install the Dalan program with one command, then follow the setup guide.", site: "Site guide", bot: "Bot guide" },
};

/** CLI-106: the live demo of "Try it now": a site in a browser and the terminal that serves it. */
export const demoSite: Record<Lang, { name: string; pages: { label: string; path: string }[] }> = {
  fa: { name: "سایت من", pages: [{ label: "خانه", path: "/" }, { label: "پروژه‌ها", path: "/projects" }, { label: "درباره", path: "/about" }] },
  en: { name: "My site", pages: [{ label: "Home", path: "/" }, { label: "Projects", path: "/projects" }, { label: "About", path: "/about" }] },
};

/** CLI-26: the closing call of the landing page. */
export const closing: Record<Lang, { title: string; glow: string; text: string }> = {
  fa: { title: "همین حالا شروع کنید", glow: "بات یا سایت خود را آنلاین کنید", text: "وارد شوید و اولین بات یا سایت خود را بسازید، یا نمونه‌کارها را ببینید." },
  en: { title: "Your turn", glow: "Put your bot or site online", text: "Log in and make your first bot or site, or look at the bots in the showcase." },
};

/** CLI-201: Dalan Console as the third product, after the cards of the home page. Every point is from the table of what works (m369). */
export const consolePart: Record<Lang, { title: string; points: string[]; more: string }> = {
  fa: {
    title: "دستیارهای هوش مصنوعی خود را از هر جا هدایت کنید",
    points: [
      "کار را از گوشی بسپارید؛ چند ترد آن را هم‌زمان پیش می‌برند",
      "از Claude، Codex یا مدل محلی استفاده کنید و حساب گفت‌وگو را عوض کنید",
      "ترمینال کامپیوترتان در مرورگر است و فقط با کلید عبور شما باز می‌شود",
    ],
    more: "آشنایی با کنسول",
  },
  en: {
    title: "Run your AI assistants from anywhere",
    points: [
      "Hand work over from your phone, and threads move it at the same time",
      "Use Claude, Codex or a local model, and switch the account of a chat",
      "Your computer's terminal is in the browser, behind your passkey",
    ],
    more: "About the console",
  },
};

/** CLI-26: the small labels above the landing sections and the words of the footer. */
export const labels: Record<Lang, Record<"plans" | "plansTitle" | "getStarted" | "offers" | "offersTitle" | "why" | "security" | "soon" | "resources" | "product" | "start" | "console" | "consoleName", string>> = {
  fa: { plans: "محصولات ما", plansTitle: "چه چیزی را می‌خواهید آنلاین کنید؟", getStarted: "شروع کنید", offers: "امکانات", offersTitle: "هر آنچه برای ارتباط کاربران با کامپیوتر شما لازم است",
    why: "چرا دالان؟", security: "امنیت، از همان ابتدا", soon: "به‌زودی", resources: "منابع", product: "محصولات", start: "شروع کنید (رایگان)",
    console: "کنسول", consoleName: "کنسول دالان" },
  en: { plans: "Our products", plansTitle: "What do you want to put online?", getStarted: "Get started", offers: "What you get", offersTitle: "Everything to bring users to your computer",
    why: "Why Dalan", security: "Security from day one", soon: "Soon", resources: "Resources", product: "Product", start: "Get started (free)",
    console: "Console", consoleName: "Dalan Console" },
};

/** CLI-27: the six points of DESIGN section 13. `n` writes a number in the page's digits. */
export function privacyPoints(lang: Lang, numbers: PublicNumbers, n: (value: number) => string): string[] {
  const m = n(numbers.history_messages), d = n(numbers.history_days), f = n(numbers.file_days), a = n(numbers.access_log_days);
  return lang === "fa" ? [
    "یک بات فقط زمانی در نمونه‌کارها نمایش داده می‌شود که توسعه‌دهنده‌اش درخواست دهد و مدیر دالان آن را تأیید کند. هر بات در ابتدا خصوصی است.",
    "بات نام و شناسه‌ی شما را در دالان می‌بیند، اما هرگز به شماره‌ی موبایلتان دسترسی ندارد.",
    "پیام‌ها بدون رمزنگاری سرتاسری از سرور دالان عبور می‌کنند؛ بنابراین دالان از نظر فنی می‌تواند آن‌ها را بخواند.",
    `از هر گفت‌وگو حداکثر ${m} پیام آخر را نگه می‌داریم. پیام‌های قدیمی‌تر از ${d} روز نگهداری نمی‌شوند. فایل‌ها پس از ${f} روز حذف می‌شوند.`,
    "کامپیوتری که بات روی آن اجرا می‌شود متعلق به سازنده‌ی بات است. دالان فقط پیام‌ها را میان دو طرف منتقل می‌کند و مسئولیتی در قبال روشن بودن آن کامپیوتر ندارد.",
    `دالان آدرس IP، پورت و زمان اتصال کاربران و بات‌ها را ${a} روز نگهداری می‌کند تا بتواند به شکایت‌های قانونی پاسخ دهد.`,
  ] : [
    "A bot is in the showcase only if its builder asks and the admin approves. Every bot starts private.",
    "A bot sees your Dalan id and name, but never your mobile number.",
    "Messages pass through Dalan's server without end-to-end encryption. This means Dalan can technically read them.",
    `For each chat we keep only the last ${m} messages, and none older than ${d} days. Files are deleted after ${f} days.`,
    "The computer that runs a bot belongs to the bot's builder. Dalan only carries messages between the two sides and is not responsible for that computer being on.",
    `Dalan keeps the IP address, port and time of connection of users and bots for ${a} days, to answer legal complaints.`,
  ];
}

/** CLI-27: the same six points as questions. */
export function faqItems(lang: Lang, numbers: PublicNumbers, n: (value: number) => string): { question: string; answer: string }[] {
  const answers = privacyPoints(lang, numbers, n);
  const e = n(numbers.update_expiry_seconds);
  answers[4] += lang === "fa"
    ? ` زمان آخرین اتصال بات را بالای گفت‌وگو می‌بینید. اگر بات تا ${e} ثانیه پیامی را دریافت نکند، آن پیام با علامت «تحویل نشد» مشخص می‌شود.`
    : ` The chat shows when the bot was last online. A message the bot does not read within ${e} seconds is marked "not delivered".`;
  const questions = lang === "fa" ? [
    "آیا بات من به‌طور خودکار به همه نمایش داده می‌شود؟",
    "آیا بات شماره‌ی موبایل مرا می‌بیند؟",
    "آیا دالان پیام‌های مرا می‌خواند؟",
    "پیام‌هایم تا چه مدت نگهداری می‌شوند؟",
    "اگر بات پاسخ ندهد چه می‌شود؟",
    "چرا دالان آدرس IP مرا نگه می‌دارد؟",
  ] : [
    "Is my bot shown to everyone by itself?",
    "Can a bot see my mobile number?",
    "Does Dalan read my messages?",
    "How long are my messages kept?",
    "What if the bot does not answer?",
    "Why does Dalan keep my IP address?",
  ];
  return questions.map((question, i) => ({ question, answer: answers[i]! }));
}

const categoryNames: Record<Lang, Record<string, string>> = {
  fa: { games: "بازی", tools: "ابزار", education: "آموزش", news: "خبر", shopping: "خرید", other: "سایر" },
  en: { games: "Games", tools: "Tools", education: "Education", news: "News", shopping: "Shopping", other: "Other" },
};

/** CLI-28: the start categories have names; a key the admin added is shown as it is. */
export function categoryName(lang: Lang, key: string): string {
  return categoryNames[lang][key] ?? key;
}

export type ShowcaseState = "pending" | "listed" | "refused";

export interface ShowcaseEntry {
  state: ShowcaseState;
  description: string;
  category: string;
  icon: boolean;
}

/** REL-43: a bot of the public showcase. */
export interface ShowcaseBot {
  id: number;
  username: string;
  name: string;
  description: string;
  category: string;
  icon: boolean;
  /** REL-51 */
  icon_version: number;
}

const stateNames: Record<Lang, Record<ShowcaseState | "none", string>> = {
  fa: { none: "در نمونه‌کارها نیست", pending: "در انتظار بررسی", listed: "در نمونه‌کارها", refused: "رد شد" },
  en: { none: "Not listed", pending: "Waiting for review", listed: "Listed", refused: "Refused" },
};

/** CLI-29: the state of a bot's entry, or of no entry. */
export function showcaseStateName(lang: Lang, entry: ShowcaseEntry | null): string {
  return stateNames[lang][entry?.state ?? "none"];
}

/** CLI-28: the first letter of the name, for a bot with no icon. */
export function initial(name: string): string {
  return [...name.trim()][0]?.toUpperCase() ?? "?";
}

/**
 * CLI-30: text a builder pastes into an AI agent. It names the addresses from the server (ADM-15) and never a key:
 * the builder gives the key to the agent's settings, not to the chat.
 */
export function readyPrompt(lang: Lang, site: string, botApi: string): string {
  return lang === "fa" ? `پروژه‌ی من را به دالان متصل کن. دالان بات یا برنامه‌ی تحت وب را از کامپیوتر خانه، بدون IP عمومی، اجرا می‌کند.
اول این صفحه را بخوان: ${site}/llms.txt
- اگر بات تلگرام است، فقط آدرس سرور را ${botApi} قرار بده و توکن را با توکن دالان جایگزین کن.
- برای ساختن بات و توکن، از سرور MCP دالان استفاده کن: ${site}/api/mcp (کلید دسترسی در متغیر DALAN_KEY است).
- یا از ابزار خط فرمان: ${site}/dalan.mjs
کلید یا توکن را هرگز در مخزن کد نگذار.` : `Connect my project to Dalan. Dalan runs a bot or web app from a home computer with no public IP.
First read: ${site}/llms.txt
- For a Telegram bot, change only the server address to ${botApi} and use the Dalan token.
- To create the bot and its token, use Dalan's MCP server: ${site}/api/mcp (the access key is in DALAN_KEY).
- Or the command line tool: ${site}/dalan.mjs
Never put the key or a token in the repository.`;
}

/** CLI-72: what `/health` tells about the build. */
/**
 * CLI-72: the copyright line under the footer: the sign, this year, the name and the running version
 * (`© 2026 Dalan v1.1.0`). Without a version (no answer yet, or a local run) the line has none.
 */
export function footerLine(lang: Lang, version: string | null | undefined, now: Date): { text: string; version: string } {
  const year = new Intl.NumberFormat(lang === "fa" ? "fa-IR" : "en-GB", { useGrouping: false }).format(now.getFullYear());
  const shown = version && /^v\d+\.\d+\.\d+$/.test(version) ? version : "";
  return { text: `© ${year} ${lang === "fa" ? "دالان" : "Dalan"}`, version: shown };
}

/** CLI-132: one group item of the privacy preferences page; `keeps` names only what the code really sets. */
export interface CookieItem {
  title: string;
  text: string;
  keeps: { name: string; what: string; cookie?: boolean }[];
}

/** CLI-131, CLI-132: the words of the cookie pill and of `/privacy-preferences`. The audit is in openspec change m70. */
export const privacyPrefs: Record<Lang, {
  notice: string; settings: string; reject: string; accept: string;
  title: string; intro: string; privacyButton: string; cardTitle: string; cardText: string;
  choices: string; rejectAll: string; acceptAll: string; required: string; alwaysOn: string; optional: string;
  noneTitle: string; noneText: string; cookie: string; storage: string; saved: string; items: CookieItem[];
}> = {
  fa: {
    notice: "از کوکی استفاده می‌کنیم.",
    settings: "تنظیمات حریم خصوصی",
    reject: "رد",
    accept: "پذیرش",
    title: "تنظیمات حریم خصوصی",
    intro: "انتخاب کنید دالان چه داده‌هایی را در مرورگرتان ذخیره کند. در صفحه‌ی حریم خصوصی می‌توانید درباره‌ی این داده‌ها و دلیل نگهداری آن‌ها بخوانید.",
    privacyButton: "حریم خصوصی",
    cardTitle: "انتخاب کنید داده‌هایتان چگونه استفاده شود",
    cardText: "داده‌ها دو دسته‌اند. ذخیره‌ی داده‌های ضروری همیشه فعال است و ذخیره‌ی داده‌های اختیاری به انتخاب شما بستگی دارد. هر مورد را باز کنید تا جزئیاتش را ببینید.",
    choices: "انتخاب شما",
    rejectAll: "رد همه",
    acceptAll: "پذیرش همه",
    required: "ضروری",
    alwaysOn: "همیشه روشن",
    optional: "اختیاری",
    noneTitle: "هیچ کوکی اختیاری نداریم",
    noneText: "دالان از کوکی‌های تحلیلی، تبلیغاتی یا ردیابی استفاده نمی‌کند. بازدید صفحه‌ها را بدون کوکی و بدون نشانی IP می‌شماریم. اگر در آینده کوکی اختیاری اضافه شود، فقط با رضایت شما فعال می‌شود.",
    cookie: "کوکی",
    storage: "حافظه‌ی مرورگر",
    saved: "انتخاب شما ذخیره شد.",
    items: [
      { title: "ورود به حساب", text: "با این کوکی‌ها در این مرورگر وارد حساب خود می‌مانید.", keeps: [
        { name: "__Host-dalan_session", what: "نشست ورود؛ جاوااسکریپت به آن دسترسی ندارد." },
        { name: "__Host-dalan_refresh", what: "نشست را بدون ورود دوباره تمدید می‌کند." },
        { name: "dalan.support.*", what: "دسترسی موقت به گفت‌وگوی پشتیبانی مهمان پس از تأیید ایمیل.", cookie: true },
      ] },
      { title: "امنیت", text: "حساب شما را در برابر ورود جعلی حفظ می‌کند.", keeps: [
        { name: "__Host-dalan_trusted", what: "فقط اگر «در این دستگاه دیگر کد نخواه» را انتخاب کنید." },
        { name: "__Host-dalan_device", what: "این مرورگر را شناسایی می‌کند تا در صورت ورود به حسابتان از دستگاهی جدید، به شما هشدار دهیم." },
        { name: "__Host-dalan_github", what: "چند دقیقه، هنگام ورود با GitHub." },
        { name: "__Host-dalan_google", what: "چند دقیقه، هنگام ورود با Google." },
        { name: "__Host-dalan_bot_passkey", what: "پس از تأیید با کلید عبور، گفت‌وگو با بات قفل‌شده را چند ساعت در همین مرورگر باز نگه می‌دارد." },
      ] },
      { title: "تنظیمات شما", text: "انتخاب‌های شما را در همین دستگاه به خاطر می‌سپارد.", keeps: [
        { name: "dalan.theme", what: "پوسته‌ی روشن یا تیره." },
        { name: "dalan.lang", what: "زبان." },
        { name: "__Secure-dalan_lang", what: "زبان صفحه‌های کلید عبور روی آدرس سایت شما؛ خود سایت آن را دریافت نمی‌کند." },
        { name: "dalan.calendar", what: "تقویم." },
        { name: "dalan.consent", what: "انتخاب شما درباره‌ی کوکی‌ها." },
        { name: "dalan.returning", what: "به خاطر می‌سپارد که قبلاً در این مرورگر وارد شده‌اید تا روش‌های سریع‌تر ورود را اول ببینید." },
        { name: "dalan.draft.*", what: "متن پیام‌هایی که هنوز نفرستاده‌اید؛ با خروج پاک می‌شود." },
        { name: "dalan.next", what: "صفحه‌ای که پس از ورود با GitHub یا Google به آن برمی‌گردید؛ چند دقیقه می‌ماند و یک‌بار به کار می‌رود." },
        { name: "dalan.botPasskey", what: "درخواستی که پیش از تأیید بات با کلید عبور ثبت کرده‌اید. فقط یک بار در همین زبانه استفاده می‌شود." },
        { name: "Cache", what: "فایل‌های خود برنامه، برای باز شدن بدون اینترنت." },
      ] },
    ],
  },
  en: {
    notice: "We use cookies.",
    settings: "Privacy preferences",
    reject: "Reject",
    accept: "Accept",
    title: "Privacy preferences",
    intro: "Decide what Dalan keeps in your browser. For what we collect and why, read our privacy page.",
    privacyButton: "Privacy",
    cardTitle: "Choose how we use your data",
    cardText: "Everything we keep falls under one of two groups. Required stays on. Optional is your call. Open an item to see what it keeps.",
    choices: "Your choices",
    rejectAll: "Reject all",
    acceptAll: "Accept all",
    required: "Required",
    alwaysOn: "Always on",
    optional: "Optional",
    noneTitle: "We have no optional cookies",
    noneText: "Dalan sets no analytics, advertising or tracking cookies. Page views are counted with no cookie and no IP address. If an optional item is ever added, it stays off until you accept it.",
    cookie: "Cookie",
    storage: "Browser storage",
    saved: "Your choice is saved.",
    items: [
      { title: "Sign-in", text: "Keeps you signed in on this browser.", keeps: [
        { name: "__Host-dalan_session", what: "Your sign-in; scripts cannot read it." },
        { name: "__Host-dalan_refresh", what: "Renews your sign-in without logging in again." },
        { name: "dalan.support.*", what: "Temporary access to a guest support conversation after email verification.", cookie: true },
      ] },
      { title: "Security", text: "Keeps your account safe from forged logins.", keeps: [
        { name: "__Host-dalan_trusted", what: "Only if you choose \"Don't ask for the code on this device\"." },
        { name: "__Host-dalan_device", what: "Knows this browser, so a login from a new device sends you an alert." },
        { name: "__Host-dalan_github", what: "A few minutes, while you log in with GitHub." },
        { name: "__Host-dalan_google", what: "A few minutes, while you log in with Google." },
        { name: "__Host-dalan_bot_passkey", what: "Only after a passkey check: keeps your locked bot's chat open on this browser for a few hours." },
      ] },
      { title: "Your preferences", text: "Remembers your choices on this device.", keeps: [
        { name: "dalan.theme", what: "Light or dark theme." },
        { name: "dalan.lang", what: "Language." },
        { name: "__Secure-dalan_lang", what: "The language of the passkey pages on your site's address; the site itself never gets it." },
        { name: "dalan.calendar", what: "Calendar." },
        { name: "dalan.consent", what: "This cookie choice." },
        { name: "dalan.returning", what: "That you logged in on this browser before, so the faster ways come first." },
        { name: "dalan.draft.*", what: "Messages you have not sent yet; removed when you log out." },
        { name: "dalan.next", what: "The page to come back to after a GitHub or Google login; kept a few minutes and used once." },
        { name: "dalan.botPasskey", what: "What you asked for before a bot's passkey check; this tab only, used once." },
        { name: "Cache", what: "The app's own files, so it opens without internet." },
      ] },
    ],
  },
};
