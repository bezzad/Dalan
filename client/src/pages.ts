// Pure logic and long texts of the public pages (CLI-26 to CLI-29), kept apart so tests run without a browser.
// The owner may change these texts; a lawyer should read them before the public launch (DESIGN section 13).

import { dashboardAddress, dashboardPath } from "./settings/model.ts";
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
  /** CLI-72: the running version, like v1.1.3 (OPS-17); "dev" on a local run. */
  version?: string;
  /** CLI-97: the sites domain (empty: sites are off), for the guide of Login with Dalan. */
  sites_domain?: string;
}

/** CLI-26: which screen an address shows. Unknown addresses never reach the page: the server answers 404. */
export type Page = "landing" | "privacy" | "privacyPreferences" | "faq" | "showcase" | "guide" | "about" | "contact" | "changelog" | "guideBot" | "guideSite" | "guideDomain" | "guideConsole" | "guideLogin" | "login"
  | "verifyEmail" | "revoke"
  | "authorize"
  | "dashboard" | "chat" | "notFound";


/** CLI-49: the username of a bot's own page (`/bots/<username>`), or null. */
export function botPageUsername(path: string): string | null {
  // A bot username starts with a letter (REL-36), so "/bots/7" is no bot page.
  const name = /^\/bots\/([A-Za-z][A-Za-z0-9_]*)$/.exec(path)?.[1];
  return name && name !== "new" ? name : null;
}

export function pageFor(path: string, loggedIn: boolean): Page {
  // CLI-56, CLI-57: about and contact are public too.
  // CLI-145: the changelog is public too.
  if (["/privacy", "/faq", "/showcase", "/guide", "/about", "/contact", "/changelog"].includes(path)) return path.slice(1) as Page;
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
  // CLI-160, NTF-16: the revoke link of a security alert works logged in or not.
  if (path === "/revoke") return "revoke";
  // CLI-132: the privacy preferences of the cookie pill.
  if (path === "/privacy-preferences") return "privacyPreferences";
  if (path === "/oauth/authorize") return loggedIn ? "authorize" : "login";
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
    { title: "اجرا روی کامپیوتر خودتان", text: "بات یا سایت را روی کامپیوتر خانه یا محل کارتان اجرا کنید. دالان کاربران را به آن وصل می‌کند. به خرید سرور یا تنظیم مودم نیازی ندارید." },
    { title: "کاربران تأییدشده با ایمیل یا پیامک", text: "دالان ایمیل یا شماره‌ی موبایل کاربران را تأیید می‌کند. برای بات خود به ساخت صفحه‌ی ورود نیاز ندارید." },
    { title: "دسترسی در زمان قطعی اینترنت بین‌الملل", text: "سرورهای دالان در ایران هستند. وقتی اینترنت بین‌الملل قطع است، بات و کاربران داخل کشور همچنان می‌توانند با هم ارتباط داشته باشند." },
  ],
  en: [
    { title: "Run on your own computer", text: "Run your bot or site on a computer at home or at work. Dalan connects your users to it. You do not need to rent a server or configure your router." },
    { title: "Users verified by email or SMS", text: "Dalan verifies users by email or SMS. You do not need to build a sign-in page for your bot." },
    { title: "Stay reachable when outside links are down", text: "Dalan's servers are inside the country. Users inside the country can still reach your bot when international connectivity is down." },
  ],
};

/** CLI-56: what Dalan does, for the about page. One language is shown at a time; no owner name. */
export const about: Record<Lang, { title: string; text: string }[]> = {
  fa: [
    { title: "دالان چیست؟", text: "دالان سرویسی ایرانی برای انتشار بات‌ها و سایت‌هایی است که روی کامپیوتر خودتان اجرا می‌شوند. کاربران از طریق دالان با بات شما گفت‌وگو می‌کنند یا سایتتان را باز می‌کنند." },
    { title: "بات‌ها و سایت‌ها", text: "دالان پیام کاربران را به بات شما می‌رساند و پاسخ بات را به آن‌ها برمی‌گرداند. برای اتصال بات تلگرام، آدرس سرور و توکن را عوض کنید. وب‌سایتی که روی کامپیوترتان اجرا می‌شود هم می‌تواند یک آدرس ثابت در دالان داشته باشد." },
    { title: "دسترسی و حریم خصوصی", text: "سرورهای دالان در ایران هستند تا کاربران داخل کشور هنگام قطعی اینترنت بین‌الملل هم به بات‌ها و سایت‌ها دسترسی داشته باشند. دالان ایمیل یا شماره‌ی موبایل کاربران را تأیید می‌کند و شماره‌ی آن‌ها را در اختیار بات‌ها نمی‌گذارد." },
    { title: "دالان برای چه کسانی است؟", text: "برای برنامه‌نویسان، کسب‌وکارهای کوچک و هر کسی که می‌خواهد بات یا سایتی را بدون خرید سرور در دسترس کاربران قرار دهد." },
  ],
  en: [
    { title: "What is Dalan?", text: "Dalan makes bots and sites on your own computer accessible online. Visitors can chat with your bot or open your site through Dalan." },
    { title: "Bots and sites", text: "Dalan delivers users' messages to your bot and sends its replies back. To connect a Telegram bot, change its server address and token. You can also give a website on your computer a fixed Dalan address." },
    { title: "Availability and privacy", text: "Dalan's servers are inside the country, so local users can still reach bots and sites when international connectivity is down. Dalan verifies users by email or SMS and keeps their phone numbers private from bots." },
    { title: "Who Dalan is for", text: "Dalan is for developers, small businesses and anyone who wants to share a bot or site without renting a server." },
  ],
};

/** CLI-26, CLI-136: `glow` is drawn in the accent on its own line. */
export const hero: Record<Lang, { title: string; glow: string; text: string }> = {
  fa: {
    title: "بات و سایت‌تان را",
    glow: "آنلاین کنید",
    text: "رایگان، از روی کامپیوتر خودتان. بدون خرید سرور یا تنظیم مودم.",
  },
  en: {
    title: "Bring your bots",
    glow: "and sites online",
    text: "Free to run from your computer. No server rental or router setup.",
  },
};

/** `branches`: the traffic splits in two below Dalan; `frame` names the place both branches run in. */
export interface Product {
  label: string; title: string; text: string; soon: boolean; from: string; guards: string[];
  /** CLI-26: "Get started" opens the guide of this plan (CLI-38). */
  guide: "/guide/bot" | "/guide/site";
  branches: { via: string; to: string }[]; frame: string;
}

/** CLI-26: the plans: the product cards and the words of their traffic pictures. Both are built (CLI-39). */
export const products: Record<Lang, Product[]> = {
  fa: [
    { label: "بات", title: "اتصال کاربران به بات شما", text: "کاربران در دالان پیام می‌فرستند و بات روی کامپیوتر شما پاسخ می‌دهد. برای اتصال بات تلگرام، آدرس سرور و توکن را در تنظیمات بات عوض کنید. این کار بدون تغییر در کد بات انجام می‌شود.", soon: false, guide: "/guide/bot",
      from: "کاربران تأییدشده", branches: [{ via: "پیام", to: "@shop_bot" }, { via: "پیام", to: "@game_bot" }], frame: "کامپیوتر شما · در خانه", guards: ["جلوگیری از سوءاستفاده", "بررسی امنیتی پیش از ارسال پیامک", "ثبت گزارش ورودها"] },
    { label: "سایت‌ها", title: "یک آدرس ثابت برای سایت شما", text: "برنامه‌ی رابط دالان را روی همان کامپیوتر اجرا کنید تا بازدیدکنندگان بتوانند سایت شما را با یک آدرس ثابت باز کنند.", soon: false, guide: "/guide/site",
      from: "بازدیدکنندگان", branches: [{ via: "/", to: "localhost:3000" }, { via: "/api", to: "localhost:8080" }], frame: "کامپیوتر شما", guards: ["آدرس امن (HTTPS)", "آدرس ثابت", "ثبت گزارش ورودها"] },
  ],
  en: [
    { label: "Bots", title: "Connect users to your bot", text: "Users send messages in Dalan and the bot on your computer replies. To move a Telegram bot with no code change, update its server address and token in your bot settings.", soon: false, guide: "/guide/bot",
      from: "Verified users", branches: [{ via: "messages", to: "@shop_bot" }, { via: "messages", to: "@game_bot" }], frame: "Your computer · at home", guards: ["Abuse limits", "Abuse check before SMS", "Login log"] },
    { label: "Sites", title: "Give your site a fixed address", text: "Run the Dalan app on your computer so visitors can open your site at a fixed address.", soon: false, guide: "/guide/site",
      from: "Visitors", branches: [{ via: "/", to: "localhost:3000" }, { via: "/api", to: "localhost:8080" }], frame: "Your computer", guards: ["HTTPS", "Fixed address", "Login log"] },
  ],
};

export interface OfferGroup { title: string; text: string; items: { text: string; soon?: boolean }[] }

/** CLI-37: what you get. The first three groups are built today; in the last one only the local site is built (CLI-39), the rest says "soon". */
export const offers: Record<Lang, OfferGroup[]> = {
  fa: [
    { title: "پیام‌رسانی بات", text: "انتقال پیام میان کاربران و باتی که روی کامپیوتر شما اجرا می‌شود.", items: [
      { text: "بات‌های تلگرام کار می‌کنند؛ کافی است آدرس سرور را در Bot API تغییر دهید" },
      { text: "با اینترنت معمولی خانه کار می‌کند؛ تنظیم مودم لازم نیست" },
      { text: "پشتیبانی از دکمه، منوی دستورات، فایل، پیام سنجاق‌شده و ویرایش پیام" },
      { text: "نمایش وضعیت آنلاین بودن بات و علامت «تحویل نشد»" },
      { text: "اعلان پیام تازه برای کاربران" },
      { text: "ویترین بات‌ها، تا کاربران جدید بات شما را پیدا کنند" },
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
      { text: "کلید دسترسی که هر زمان بخواهید قابل حذف است" },
      { text: "فایل llms.txt برای معرفی دالان به هوش مصنوعی" },
    ] },
    { title: "سایت‌ها و API", text: "سایت یا API روی کامپیوتر شما، با یک آدرس ثابت.", items: [
      { text: "سایت روی کامپیوتر شما با یک آدرس ثابت در دالان" },
      { text: "دامنه‌ی اختصاصی شما", soon: true },
      { text: "لینک پیش‌نمایش برای نمایش کار به دیگران", soon: true },
      { text: "مشاهده و ارسال دوباره‌ی وب‌هوک‌ها", soon: true },
      { text: "بررسی امضای وب‌هوک پیش از رسیدن به شما", soon: true },
      { text: "محافظت از سایت با رمز عبور و فهرست IPهای مجاز", soon: true },
      { text: "محافظت از API با کلید دسترسی و محدودیت تعداد درخواست", soon: true },
      { text: "سرور MCP محلی شما، در دسترس دستیارهای هوش مصنوعی", soon: true },
    ] },
  ],
  en: [
    { title: "Bots", text: "Messages between users and the bot on your computer.", items: [
      { text: "Telegram bots work: change only the server address in the Bot API" },
      { text: "Works on a normal home internet; no modem setup" },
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
      { text: "IP, port and time of every connection logged, as the law asks" },
    ] },
    { title: "Builder tools", text: "Make and manage bots by hand or with AI.", items: [
      { text: "Command line tool dalan.mjs" },
      { text: "MCP server for AI assistants" },
      { text: "Access keys you can delete any time" },
      { text: "An llms.txt page that explains Dalan to AI" },
    ] },
    { title: "Sites and API", text: "A site or API on your computer, at a fixed address.", items: [
      { text: "A site on your computer at a fixed Dalan address" },
      { text: "Your own domain", soon: true },
      { text: "Preview links to show your work", soon: true },
      { text: "See webhooks and send them again", soon: true },
      { text: "Webhook signatures checked before they reach you", soon: true },
      { text: "Password and IP allowlist in front of a site", soon: true },
      { text: "Keys and limits in front of your API", soon: true },
      { text: "Your local MCP server, reachable by AI assistants", soon: true },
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
  fa: { label: "سایت روی کامپیوتر شما", title: "سایت خود را منتشر کنید", glow: "همین حالا",
    text: "برنامه‌ی رابط دالان را با یک دستور نصب کنید و مراحل بعد را در راهنمای سایت ببینید.", site: "راهنمای سایت", bot: "راهنمای بات" },
  en: { label: "Share a local site", title: "Publish a site from your computer", glow: "Right now",
    text: "Install the Dalan app with one command, then follow the site guide.", site: "Site guide", bot: "Bot guide" },
};

/** CLI-106: the live demo of "Try it now": a site in a browser and the terminal that serves it. */
export const demoSite: Record<Lang, { name: string; pages: { label: string; path: string }[] }> = {
  fa: { name: "سایت من", pages: [{ label: "خانه", path: "/" }, { label: "پروژه‌ها", path: "/projects" }, { label: "درباره", path: "/about" }] },
  en: { name: "My site", pages: [{ label: "Home", path: "/" }, { label: "Projects", path: "/projects" }, { label: "About", path: "/about" }] },
};

/** CLI-26: the closing call of the landing page. */
export const closing: Record<Lang, { title: string; glow: string; text: string }> = {
  fa: { title: "همین حالا شروع کنید", glow: "بات یا سایت خود را آنلاین کنید", text: "وارد شوید و اولین بات یا سایت خود را بسازید، یا بات‌های ویترین را ببینید." },
  en: { title: "Your turn", glow: "Put your bot or site online", text: "Log in and make your first bot or site, or look at the bots in the showcase." },
};

/** CLI-26: the small labels above the landing sections and the words of the footer. */
export const labels: Record<Lang, Record<"plans" | "plansTitle" | "getStarted" | "offers" | "offersTitle" | "why" | "security" | "soon" | "resources" | "product" | "start", string>> = {
  fa: { plans: "محصولات ما", plansTitle: "چه چیزی را می‌خواهید آنلاین کنید؟", getStarted: "شروع کنید", offers: "امکانات", offersTitle: "ابزارهای اتصال بات‌ها و سایت‌ها",
    why: "چرا دالان؟", security: "امنیت و حریم خصوصی", soon: "به‌زودی", resources: "منابع", product: "محصولات", start: "شروع کنید (رایگان)" },
  en: { plans: "Our products", plansTitle: "What do you want to put online?", getStarted: "Get started", offers: "What you get", offersTitle: "Tools for connecting bots and sites",
    why: "Why Dalan", security: "Security and privacy", soon: "Soon", resources: "Resources", product: "Product", start: "Get started (free)" },
};

/** CLI-27: the six points of DESIGN section 13. `n` writes a number in the page's digits. */
export function privacyPoints(lang: Lang, numbers: PublicNumbers, n: (value: number) => string): string[] {
  const m = n(numbers.history_messages), d = n(numbers.history_days), f = n(numbers.file_days), a = n(numbers.access_log_days);
  return lang === "fa" ? [
    "یک بات فقط زمانی در ویترین نمایش داده می‌شود که توسعه‌دهنده‌اش درخواست دهد و مدیر دالان آن را تأیید کند. هر بات در ابتدا خصوصی است.",
    "بات شناسه و نام شما در دالان را می‌بیند، اما هرگز شماره‌ی موبایل شما را نمی‌بیند.",
    "پیام‌ها بدون رمزنگاری سرتاسری از سرور دالان عبور می‌کنند؛ بنابراین دالان از نظر فنی می‌تواند آن‌ها را بخواند.",
    `از هر گفت‌وگو حداکثر ${m} پیام آخر را نگه می‌داریم. پیام‌های قدیمی‌تر از ${d} روز و فایل‌های قدیمی‌تر از ${f} روز حذف می‌شوند.`,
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
    ? ` در بالای گفت‌وگو می‌بینید بات آخرین بار چه زمانی آنلاین بوده است. پیامی که بات در ${e} ثانیه دریافت نکند، با علامت «تحویل نشد» مشخص می‌شود.`
    : ` The chat shows when the bot was last online. A message the bot does not read within ${e} seconds is marked "not delivered".`;
  const questions = lang === "fa" ? [
    "آیا بات من خودکار در ویترین نمایش داده می‌شود؟",
    "آیا بات شماره‌ی موبایل مرا می‌بیند؟",
    "آیا دالان پیام‌های مرا می‌خواند؟",
    "پیام‌هایم تا چه مدت نگهداری می‌شوند؟",
    "اگر بات پیامم را دریافت نکند چه می‌شود؟",
    "چرا دالان آدرس IP مرا نگه می‌دارد؟",
  ] : [
    "Will my bot appear in the showcase automatically?",
    "Can a bot see my mobile number?",
    "Does Dalan read my messages?",
    "How long are my messages kept?",
    "What if the bot does not receive my message?",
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
  fa: { none: "در ویترین نیست", pending: "در انتظار بررسی", listed: "در ویترین", refused: "رد شد" },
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
  keeps: { name: string; what: string }[];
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
    intro: "انتخاب کنید دالان چه داده‌هایی را در مرورگر شما ذخیره کند. جزئیات را در صفحه‌ی حریم خصوصی بخوانید.",
    privacyButton: "حریم خصوصی",
    cardTitle: "انتخاب کنید داده‌هایتان چگونه استفاده شود",
    cardText: "هر چیزی که نگه می‌داریم در یکی از دو گروه است. گروه ضروری همیشه روشن است و گروه اختیاری به انتخاب شماست. هر مورد را باز کنید تا ببینید چه چیزی را نگه می‌دارد.",
    choices: "انتخاب شما",
    rejectAll: "رد همه",
    acceptAll: "پذیرش همه",
    required: "ضروری",
    alwaysOn: "همیشه روشن",
    optional: "اختیاری",
    noneTitle: "هیچ کوکی اختیاری نداریم",
    noneText: "دالان هیچ کوکی تحلیلی، تبلیغاتی یا ردیابی ندارد. بازدید صفحه‌ها بدون کوکی و بدون نشانی IP شمرده می‌شود. اگر روزی مورد اختیاری اضافه شود، فقط با پذیرش شما روشن می‌شود.",
    cookie: "کوکی",
    storage: "حافظه‌ی مرورگر",
    saved: "انتخاب شما ذخیره شد.",
    items: [
      { title: "ورود به حساب", text: "شما را در این مرورگر وارد نگه می‌دارد.", keeps: [
        { name: "__Host-dalan_session", what: "نشست ورود؛ جاوااسکریپت به آن دسترسی ندارد." },
        { name: "__Host-dalan_refresh", what: "نشست را بدون ورود دوباره تمدید می‌کند." },
      ] },
      { title: "امنیت", text: "به شناسایی ورود از مرورگر یا دستگاه جدید کمک می‌کند.", keeps: [
        { name: "__Host-dalan_trusted", what: "فقط اگر «در این دستگاه دیگر کد نخواه» را انتخاب کنید." },
        { name: "__Host-dalan_device", what: "این مرورگر را می‌شناسد تا ورود از دستگاهی تازه به شما هشدار داده شود." },
        { name: "__Host-dalan_github", what: "چند دقیقه، هنگام ورود با GitHub." },
        { name: "__Host-dalan_google", what: "چند دقیقه، هنگام ورود با Google." },
      ] },
      { title: "تنظیمات شما", text: "انتخاب‌های شما را در همین دستگاه به خاطر می‌سپارد.", keeps: [
        { name: "dalan.theme", what: "پوسته‌ی روشن یا تیره." },
        { name: "dalan.lang", what: "زبان." },
        { name: "dalan.calendar", what: "تقویم." },
        { name: "dalan.consent", what: "همین انتخاب کوکی." },
        { name: "dalan.returning", what: "اینکه پیش‌تر در این مرورگر وارد شده‌اید، تا راه‌های سریع‌تر ورود اول بیایند." },
        { name: "dalan.draft.*", what: "متن پیام‌هایی که هنوز نفرستاده‌اید؛ با خروج پاک می‌شود." },
        { name: "dalan.next", what: "صفحه‌ای که پس از ورود به آن برمی‌گردید." },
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
    intro: "Choose what Dalan can store in your browser. Read the privacy page to see what we keep and why.",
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
      ] },
      { title: "Security", text: "Helps Dalan recognize a browser or detect a sign-in from a new device.", keeps: [
        { name: "__Host-dalan_trusted", what: "Only if you choose \"Don't ask for the code on this device\"." },
        { name: "__Host-dalan_device", what: "Knows this browser, so a login from a new device sends you an alert." },
        { name: "__Host-dalan_github", what: "A few minutes, while you log in with GitHub." },
        { name: "__Host-dalan_google", what: "A few minutes, while you log in with Google." },
      ] },
      { title: "Your preferences", text: "Remembers your choices on this device.", keeps: [
        { name: "dalan.theme", what: "Light or dark theme." },
        { name: "dalan.lang", what: "Language." },
        { name: "dalan.calendar", what: "Calendar." },
        { name: "dalan.consent", what: "This cookie choice." },
        { name: "dalan.returning", what: "That you logged in on this browser before, so the faster ways come first." },
        { name: "dalan.draft.*", what: "Messages you have not sent yet; removed when you log out." },
        { name: "dalan.next", what: "The page to come back to after login." },
        { name: "Cache", what: "The app's own files, so it opens without internet." },
      ] },
    ],
  },
};
