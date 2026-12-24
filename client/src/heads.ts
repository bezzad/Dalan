// CLI-203: the title and description of each public page. The build writes the Persian ones to dist/heads.json, where the host reads
// them for the page source, the sitemap and link previews; the client sets the title in the page's language on each move.
import type { Lang } from "./pages.ts";

export interface PageHead {
  fa: { title: string; description: string };
  en: { title: string };
  /** The picture of a link preview, a file of this site; without one, the app icon. */
  image?: string;
}

export const heads: Record<string, PageHead> = {
  "/": {
    fa: { title: "دالان | بات، سایت و کنسول روی کامپیوتر خودتان", description: "بات و سایت خود را از کامپیوتر خانه آنلاین کنید و با کنسول دالان دستیارهای هوش مصنوعی‌تان را از گوشی هدایت کنید." },
    en: { title: "Dalan | Bots, sites and a console on your own computer" },
  },
  "/console": {
    fa: { title: "کنسول دالان | هوش مصنوعی و ترمینال کامپیوترتان روی گوشی", description: "از مرورگر گوشی کار را به Claude، Codex یا مدل محلی بسپارید، چند پروژه را هم‌زمان پیش ببرید و با ترمینال، خطای برنامه‌های روی کامپیوتر خودتان را رفع کنید." },
    en: { title: "Dalan Console | Your computer's AI and terminal on your phone" },
    image: "/console-shots/desktop-threads-fa-light.webp",
  },
  "/showcase": {
    fa: { title: "نمونه‌کارها | دالان", description: "سایت‌ها، بازی‌ها و بات‌هایی که کاربران دالان ساخته‌اند، و کنسول دالان با یک نمونه‌ی نمایشی که خودتان امتحان می‌کنید." },
    en: { title: "Built by our customers | Dalan" },
  },
  "/guide": {
    fa: { title: "راهنمای شروع | دالان", description: "انتخاب کنید چه چیزی را آنلاین می‌کنید: بات، سایت یا کنسول. هر کدام راهنمای قدم‌به‌قدم خود را دارد." },
    en: { title: "Get started | Dalan" },
  },
  "/guide/bot": {
    fa: { title: "راهنمای اتصال بات | دالان", description: "بات خود را بسازید، توکن بگیرید و با عوض کردن آدرس سرور، بات تلگرامتان را روی دالان اجرا کنید." },
    en: { title: "Bot guide | Dalan" },
  },
  "/guide/site": {
    fa: { title: "راهنمای اتصال سایت | دالان", description: "با یک دستور، سایتی را که روی کامپیوترتان اجرا می‌شود با آدرس ثابت در اینترنت باز کنید." },
    en: { title: "Site guide | Dalan" },
  },
  "/guide/domain": {
    fa: { title: "راهنمای دامنه‌ی اختصاصی | دالان", description: "دامنه‌ی خودتان را به سایت روی دالان وصل کنید: رکوردهای DNS، بررسی خودکار و HTTPS." },
    en: { title: "Own domain guide | Dalan" },
  },
  "/guide/console": {
    fa: { title: "نصب کنسول دالان | راهنما", description: "راهنمای قدم‌به‌قدم و تصویری کنسول دالان: نصب روی Linux، Raspberry Pi، macOS یا Windows، ساخت کلید عبور، افزودن حساب Claude یا Codex، باز کردن روی گوشی و رفع خطاها." },
    en: { title: "Install Dalan Console | Guide" },
    image: "/console-shots/desktop-threads-fa-light.webp",
  },
  "/guide/login": {
    fa: { title: "راهنمای ورود با دالان | OpenID Connect", description: "ورود با دالان را به برنامه‌ی خود اضافه کنید: شروع سریع، نمونه‌کدهای آماده و مرجع کامل OpenID Connect." },
    en: { title: "Login with Dalan guide | OpenID Connect" },
  },
  "/faq": {
    fa: { title: "پرسش‌های متداول | دالان", description: "پاسخ پرسش‌های رایج درباره‌ی نمایش بات‌ها، شماره‌ی موبایل، نگهداری پیام‌ها و آدرس IP در دالان." },
    en: { title: "Questions and answers | Dalan" },
  },
  "/about": {
    fa: { title: "درباره‌ی دالان", description: "دالان چیست، چه خدماتی می‌دهد و برای چه کسانی ساخته شده است." },
    en: { title: "About Dalan" },
  },
  "/contact": {
    fa: { title: "تماس با دالان", description: "سؤال یا مشکل خود را برای پشتیبانی دالان بنویسید و پاسخ را در همان گفت‌وگو ببینید." },
    en: { title: "Contact Dalan" },
  },
  "/privacy": {
    fa: { title: "حریم خصوصی | دالان", description: "دالان چه داده‌هایی را نگه می‌دارد، تا چه مدت، و بات‌ها چه چیزی از شما می‌بینند." },
    en: { title: "Privacy | Dalan" },
  },
  "/changelog": {
    fa: { title: "تغییرات نسخه‌ها | دالان", description: "فهرست نسخه‌های دالان، از جدیدترین: قابلیت‌های جدید و مشکل‌هایی که رفع شده‌اند." },
    en: { title: "Changelog | Dalan" },
  },
};

/** The browser's title of an address, or null when it is not a public page with a head of its own. */
export function pageTitle(path: string, lang: Lang): string | null {
  return Object.hasOwn(heads, path) ? heads[path]![lang].title : null;
}
