// CLI-198, CLI-199: the product pictures of Dalan Console, in a phone frame or a window frame (docs/UI.md, "Product pictures").
// The list is client/public/console-shots/shots.json in code, so a page draws a picture's place at once; a test keeps the two equal.
import { h } from "./dom.ts";
import type { Lang } from "./pages.ts";

export const sizes = { phone: { width: 780, height: 1688 }, desktop: { width: 1920, height: 1200 } } as const;

export const shots = {
  sessions: { device: "phone", en: "The chats of Dalan Console on a phone, each with its state, model and account",
    fa: "گفت‌وگوهای کنسول دالان روی گوشی، هرکدام با وضعیت، مدل و حساب" },
  chat: { device: "phone", en: "A chat on a phone: the assistant fixed a bug and ran the tests",
    fa: "یک گفت‌وگو روی گوشی: دستیار یک خطا را رفع و تست‌ها را اجرا کرده است" },
  threads: { device: "phone", en: "One request split into threads that work at the same time",
    fa: "یک درخواست که بین چند ترد تقسیم شده است و هم‌زمان پیش می‌روند" },
  "threads-list": { device: "phone", en: "The threads of a project with their model, progress and steps",
    fa: "تردهای یک پروژه با مدل، پیشرفت و مرحله‌های هرکدام" },
  accounts: { device: "phone", en: "Choosing the account of a chat, with what is used of each limit",
    fa: "انتخاب حساب گفت‌وگو، همراه با مصرف هر حساب" },
  models: { device: "phone", en: "Choosing the model of a chat: Claude, Codex or a local model",
    fa: "انتخاب مدل گفت‌وگو: Claude، Codex یا مدل محلی" },
  usage: { device: "phone", en: "Token history of the last 30 days for Claude and Codex",
    fa: "تاریخچه‌ی توکن ۳۰ روز گذشته برای Claude و Codex" },
  projects: { device: "phone", en: "The projects of a computer with their threads at work",
    fa: "پروژه‌های یک کامپیوتر با تردهای در حال کار" },
  terminal: { device: "phone", en: "The terminal of a home computer on a phone",
    fa: "ترمینال کامپیوتر خانه روی گوشی" },
  network: { device: "phone", en: "Secure Connection: the connections Claude and Codex can use",
    fa: "اتصال امن: اتصال‌هایی که Claude و Codex می‌توانند از آن‌ها استفاده کنند" },
  "passkey-login": { device: "phone", en: "Logging in to a console with a passkey",
    fa: "ورود به کنسول با کلید عبور" },
  "passkey-register": { device: "phone", en: "Making a passkey for a console on a new device",
    fa: "ساختن کلید عبور کنسول روی دستگاه جدید" },
  "my-consoles": { device: "phone", en: "My consoles: open a console or add a device",
    fa: "کنسول‌های من: باز کردن کنسول یا افزودن دستگاه" },
  "ai-accounts": { device: "phone", en: "The Claude and Codex accounts of a console",
    fa: "حساب‌های Claude و Codex یک کنسول" },
  "add-account": { device: "phone", en: "Adding a Claude account to a console with its token",
    fa: "افزودن حساب Claude به کنسول با توکن آن" },
  "add-phone": { device: "phone", en: "Adding a phone to a console with a one-time QR code",
    fa: "افزودن گوشی به کنسول با کد QR یک‌بارمصرف" },
  "new-project": { device: "phone", en: "Making the first project: a name, a goal and a folder",
    fa: "ساختن اولین پروژه: نام، هدف و پوشه" },
  "desktop-threads": { device: "desktop", en: "A project on a computer: the chat in the middle, its threads beside it",
    fa: "یک پروژه روی کامپیوتر: گفت‌وگو در میان و تردهایش در کنار آن" },
  "desktop-usage": { device: "desktop", en: "Token history on a computer, by app and by model",
    fa: "تاریخچه‌ی توکن روی کامپیوتر، به تفکیک برنامه و مدل" },
  "desktop-terminal": { device: "desktop", en: "The terminal of a home computer in the browser",
    fa: "ترمینال کامپیوتر خانه در مرورگر" },
} as const;

export type ShotName = keyof typeof shots;

/**
 * One picture as two <img>, light and dark. The style sheet shows the one of the page's theme (`.only-light`, `.only-dark`), so the
 * theme button changes it at once, and a browser never downloads a lazy picture that is not shown. The size is known before it loads.
 */
function pictures(name: ShotName, lang: Lang): HTMLImageElement[] {
  const shot = shots[name];
  const { width, height } = sizes[shot.device];
  return (["light", "dark"] as const).map(theme => h("img", {
    class: `only-${theme}`, src: `/console-shots/${name}-${lang}-${theme}.webp`, alt: shot[lang],
    width: String(width), height: String(height), loading: "lazy", decoding: "async",
  }));
}

/** A product picture in its frame: a phone, or a window with its bar. */
export function deviceFrame(name: ShotName, lang: Lang): HTMLElement {
  const device = shots[name].device;
  return h("figure", { class: `device ${device}` },
    ...(device === "desktop" ? [h("div", { class: "device-bar", "aria-hidden": "true" }, h("i"), h("i"), h("i"))] : []),
    h("div", { class: "device-screen" }, ...pictures(name, lang)));
}
