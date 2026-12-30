// CLI-224, CLI-225, CLI-226: a made-up chat of @mofidbot that keeps its state outside the page, like the server: a reload or a
// second page reads what is left. It answers the history (REL-16), a delete (REL-74), a clear (REL-75) and the live stream.
import type { Page, Route } from "@playwright/test";

export type Lang = "en" | "fa";
type Message = Record<string, unknown> & { id: number; version: number; from: "user" | "bot"; text: string };

export const botName = { en: "Shop bot", fa: "بات فروشگاه" };

const words = {
  en: {
    hello: "Hello! What are you looking for?", ask: "Do you have running shoes in size 42?",
    answer: "Yes, two pairs are in stock.\nBlue: 1,200,000\nBlack: 1,350,000", blue: "The blue one, please.",
    done: "Order 1042 is saved. It arrives on Saturday.", thanks: "Thank you!", keys: [["My orders", "Search"], ["Support"]],
  },
  fa: {
    hello: "سلام! دنبال چه چیزی هستید؟", ask: "کفش ورزشی سایز ۴۲ دارید؟",
    answer: "بله، دو جفت موجود است.\nآبی: ۱٬۲۰۰٬۰۰۰\nمشکی: ۱٬۳۵۰٬۰۰۰", blue: "آبی را می‌خواهم.",
    done: "سفارش ۱۰۴۲ ثبت شد. شنبه می‌رسد.", thanks: "ممنون!", keys: [["سفارش‌های من", "جست‌وجو"], ["پشتیبانی"]],
  },
};

/** Six messages, 1 to 6: the bot wrote 1, 3 and 5. Message 4 quotes 3, and message 1 carries the reply keyboard. */
function sample(lang: Lang): Message[] {
  const w = words[lang];
  const at = (minute: number) => `2026-12-03T16:${minute}:00Z`;
  return [
    { id: 1, version: 1, from: "bot", text: w.hello, date: at(10), reply_keyboard: w.keys, reply_keyboard_options: { resize: true } },
    { id: 2, version: 2, from: "user", text: w.ask, date: at(11), received: true },
    { id: 3, version: 3, from: "bot", text: w.answer, date: at(12) },
    { id: 4, version: 4, from: "user", text: w.blue, date: at(13), received: true, reply_to: { id: 3, from: "bot", text: w.answer } },
    { id: 5, version: 5, from: "bot", text: w.done, date: at(14) },
    { id: 6, version: 6, from: "user", text: w.thanks, date: at(15), received: true },
  ];
}

export class ChatServer {
  messages: Message[];
  pinned: number | null = null;
  /** Every DELETE the pages sent, as path and query. */
  readonly deletes: string[] = [];
  /** What the next deletes answer in place of the work: a status with its code, or no network. */
  failure: { status: number; error: string } | "offline" | null = null;
  /** Set to keep the deletes on their way until it resolves. */
  hold: Promise<void> | null = null;
  private version: number;
  private readonly lang: Lang;
  private readonly waiting = new Set<(body: string) => void>();
  /** How many times live() ran: a page that was between two streams then is answered as soon as it connects again. */
  private beats = 0;

  constructor(lang: Lang, messages = sample(lang)) {
    this.lang = lang;
    this.messages = messages;
    this.version = messages.reduce((last, message) => Math.max(last, message.version), 0);
  }

  /** `events` false: the test server answers the live stream itself (its cookie `live=1` keeps it open and quiet). */
  async attach(page: Page, events = true): Promise<void> {
    await page.route("**/api/settings", async route => route.fulfill({ json: { ...await (await route.fetch()).json(),
      sync_page_size: 50, reconnect_min_seconds: 0.2, reconnect_max_seconds: 1, press_wait_seconds: 15, status_refresh_seconds: 60 } }));
    await page.route("**/api/bots/by-username/mofidbot", route => route.fulfill({ json:
      { id: 4, username: "mofidbot", name: botName[this.lang], icon_version: 0, started: true, suspended: false } }));
    await page.route(/\/api\/bots\/4\/messages(\/\d+)?(\?|$)/, route => this.answer(route));
    let seen = this.beats;
    if (events) await page.route("**/api/events", async route => {
      const body = seen < this.beats ? ": open\n\n" : await new Promise<string>(resolve => this.waiting.add(resolve));
      const beat = this.beats;
      await route.fulfill({ status: 200, contentType: "text/event-stream", body }).then(() => { seen = beat; }, () => {});
    });
  }

  /** The live streams of every page open, give this message when there is one, and end; the page syncs and connects again. */
  live(message?: Message): void {
    const body = message ? `data: ${JSON.stringify({ bot_id: 4, message })}\n\n` : ": open\n\n";
    this.beats++;
    for (const resolve of this.waiting) resolve(body);
    this.waiting.clear();
  }

  /** The bot writes one more message. */
  botWrites(text: string): void {
    const id = Math.max(...this.messages.map(message => message.id)) + 1;
    const message: Message = { id, version: ++this.version, from: "bot", text, date: "2026-12-03T16:30:00Z" };
    this.messages.push(message);
    this.live(message);
  }

  private async answer(route: Route): Promise<void> {
    const url = new URL(route.request().url());
    if (route.request().method() === "GET") return route.fulfill({ json: this.page(url.searchParams) });

    this.deletes.push(url.pathname + url.search);
    const failure = this.failure;
    if (this.hold) await this.hold;
    if (failure === "offline") return route.abort("internetdisconnected");
    if (failure) return route.fulfill({ status: failure.status, json: { error: failure.error } });

    const id = /\/messages\/(\d+)$/.exec(url.pathname)?.[1];
    if (!id) return route.fulfill({ json: this.clear(Number(url.searchParams.get("up_to"))) });
    const stub = this.remove(Number(id));
    return stub ? route.fulfill({ json: stub }) : route.fulfill({ status: 404, json: { error: "message_not_found" } });
  }

  private page(query: URLSearchParams): object {
    const after = Number(query.get("after") ?? 0), before = Number(query.get("before") ?? Infinity);
    // REL-25: the pinned message says so itself, in the list too.
    const messages = this.messages.map(message => message.id === this.pinned && !message.deleted ? { ...message, pinned: true } : message);
    return { pinned: messages.find(message => "pinned" in message) ?? null, oldest: messages[0]?.id ?? 0,
      messages: messages.filter(message => message.version > after && message.id < before).slice(-50) };
  }

  /** REL-74, REL-76. */
  remove(id: number): Message | null {
    const old = this.messages.find(message => message.id === id);
    if (!old) return null;
    const stub: Message = { id, version: ++this.version, from: old.from, text: "", date: old.date, deleted: true,
      ...(old.reply_keyboard ? { reply_keyboard: old.reply_keyboard, reply_keyboard_options: old.reply_keyboard_options } : {}) };
    this.messages = this.messages.map(message => message.id === id ? stub
      : (message.reply_to as { id: number } | undefined)?.id === id
        ? { ...message, version: ++this.version, reply_to: { id, from: old.from, text: "", deleted: true } } : message);
    return stub;
  }

  /** REL-75: one stub is left, with the newest keyboard. */
  clear(upTo: number): object {
    const removed = this.messages.filter(message => message.id <= upTo);
    const highest = removed.at(-1);
    if (!highest || removed.every(message => message.deleted)) return { id: upTo, cleared: true };
    const keys = removed.findLast(message => message.reply_keyboard);
    const stub: Message = { id: highest.id, version: ++this.version, from: "bot", text: "", date: highest.date as string, deleted: true,
      ...(keys ? { reply_keyboard: keys.reply_keyboard, reply_keyboard_options: keys.reply_keyboard_options } : {}) };
    this.messages = [stub, ...this.messages.filter(message => message.id > upTo)];
    return { ...stub, cleared: true };
  }
}

/** Opens the chat of a new made-up server. */
export async function openChat(page: Page, server: ChatServer, lang: Lang, theme: "light" | "dark" = "light"): Promise<void> {
  await server.attach(page);
  await page.addInitScript(({ lang, theme }) => {
    localStorage.setItem("dalan.lang", lang);
    localStorage.setItem("dalan.theme", theme);
    localStorage.setItem("dalan.consent", "required");
  }, { lang, theme });
  await page.goto("/@mofidbot");
  await page.locator("header.bot .name").filter({ hasText: botName[lang] }).waitFor();
}
