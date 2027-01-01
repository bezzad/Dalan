// CLI-229 to CLI-236, SEC-20, SEC-21: a made-up chat whose messages carry their own SVGs (REL-82), as m406 design section 3.1 writes them.
import { readFileSync } from "node:fs";
import type { Locator, Page } from "@playwright/test";
import { ChatServer, type Lang } from "./chat-fixture";

export const file = (name: string) => readFileSync(new URL(`fixtures/icons/${name}.svg`, import.meta.url), "utf8");
export const svg = (body: string, root = 'viewBox="0 0 24 24"') => `<svg xmlns="http://www.w3.org/2000/svg" ${root}>${body}</svg>`;
export const green = '<path fill="#00a050" d="M0 0h24v24H0z"/>';

// A made-up shop mark with its own colours.
export const shopLogo = svg('<defs><linearGradient id="a"><stop stop-color="#e9a23b"/><stop offset="1" stop-color="#d9480f"/></linearGradient></defs>' +
  '<path fill="url(#a)" d="M4 8h16l-1.5 13h-13z"/><path fill="none" stroke="#0b7a61" stroke-width="2" d="M8 10V7a4 4 0 0 1 8 0v3"/>');

type Key = { text: string; icon?: string; icon_only?: boolean; url?: string; style?: string; callback_data?: string; switch_query?: string };

/** Message 5 gets the inline rows and the SVGs; message 1 the reply rows and theirs. */
export function setIcons(server: ChatServer, icons: Record<string, string>, inline: Key[][], reply?: Key[][], replyIcons = icons): void {
  server.messages[4] = { ...server.messages[4], text: "OK", icons,
    inline_keyboard: inline.map(row => row.map(key => key.url || key.switch_query ? key : { callback_data: key.text, ...key })) };
  if (!reply) return;
  server.messages[0] = { ...server.messages[0], icons: replyIcons, reply_keyboard: reply.map(row => row.map(key => key.text)),
    reply_keyboard_options: { resize: true, icons: reply.map(row => row.map(key => key.icon ?? null)),
      icon_only: reply.map(row => row.map(key => key.icon_only === true)) } };
}

/** A server whose message 5 has one button for each SVG, named like its key. */
export function iconServer(icons: Record<string, string>, keys: Partial<Key> = {}, lang: Lang = "en"): ChatServer {
  const server = new ChatServer(lang), names = Object.keys(icons);
  const rows: Key[][] = [];
  for (let i = 0; i < names.length; i += 3) rows.push(names.slice(i, i + 3).map(name => ({ text: name, icon: name, ...keys })));
  setIcons(server, icons, rows);
  return server;
}

export async function openIcons(page: Page, server: ChatServer, lang: Lang = "en", theme: "light" | "dark" = "light",
  ready = '.messages li[data-id="5"]'): Promise<void> {
  await server.attach(page);
  await page.addInitScript(({ lang, theme }) => {
    localStorage.setItem("dalan.lang", lang);
    localStorage.setItem("dalan.theme", theme);
    localStorage.setItem("dalan.consent", "required");
  }, { lang, theme });
  await page.goto("/@mofidbot");
  await page.locator(ready).first().waitFor();
}

export const key = (page: Page, name: string) => page.locator(".row.inline").getByRole("button", { name, exact: true });

/** The SVG text the browser was given. */
export async function written(button: Locator): Promise<string> {
  const address = await button.locator("img.button-icon").getAttribute("src");
  const head = "data:image/svg+xml,";
  if (!address?.startsWith(head)) throw new Error(`not an SVG picture: ${address?.slice(0, 60)}`);
  return decodeURIComponent(address.slice(head.length));
}

/** What the user sees: the pixels of an element, as [r, g, b] in rows. */
export async function pixels(page: Page, target: Locator): Promise<{ width: number; height: number; data: number[][] }> {
  const png = (await target.screenshot({ animations: "allow", scale: "css" })).toString("base64");
  return page.evaluate(async png => {
    const image = new Image();
    image.src = "data:image/png;base64," + png;
    await image.decode();
    const canvas = document.createElement("canvas");
    canvas.width = image.naturalWidth;
    canvas.height = image.naturalHeight;
    const context = canvas.getContext("2d")!;
    context.drawImage(image, 0, 0);
    const { data } = context.getImageData(0, 0, canvas.width, canvas.height);
    return { width: canvas.width, height: canvas.height,
      data: Array.from({ length: data.length / 4 }, (_, i) => [data[i * 4]!, data[i * 4 + 1]!, data[i * 4 + 2]!]) };
  }, png);
}

const near = (a: number[], b: number[]) => a.every((part, i) => Math.abs(part - b[i]!) <= 8);

/** How many pixels have this colour. */
export const count = (seen: { data: number[][] }, rgb: number[]) => seen.data.filter(pixel => near(pixel, rgb)).length;

/** The box of this colour, in pixels. */
export function area(seen: { width: number; data: number[][] }, rgb: number[]): { width: number; height: number } {
  const at = seen.data.flatMap((pixel, i) => near(pixel, rgb) ? [[i % seen.width, Math.floor(i / seen.width)]] : []);
  const size = (axis: 0 | 1) => at.length ? Math.max(...at.map(p => p[axis]!)) - Math.min(...at.map(p => p[axis]!)) + 1 : 0;
  return { width: size(0), height: size(1) };
}

export const textColour = (button: Locator) =>
  button.evaluate(node => getComputedStyle(node).color.match(/\d+/g)!.slice(0, 3).map(Number));

/** The part of pixels that are not the same when the browser draws two SVG texts at this size. */
export function difference(page: Page, a: string, b: string, size: number): Promise<number> {
  return page.evaluate(async ([a, b, size]) => {
    const draw = async (text: string) => {
      const image = new Image();
      image.src = "data:image/svg+xml," + encodeURIComponent(text);
      await new Promise((resolve, reject) => { image.onload = resolve; image.onerror = () => reject(new Error("not drawn: " + text.slice(0, 200))); });
      const canvas = document.createElement("canvas");
      canvas.width = canvas.height = size;
      const context = canvas.getContext("2d")!;
      context.fillStyle = "#fff";
      context.fillRect(0, 0, size, size);
      context.drawImage(image, 0, 0, size, size);
      return context.getImageData(0, 0, size, size).data;
    };
    const [one, two] = [await draw(a), await draw(b)];
    let other = 0;
    for (let i = 0; i < one.length; i += 4) if ([0, 1, 2].some(c => Math.abs(one[i + c]! - two[i + c]!) > 24)) other++;
    return other / (size * size);
  }, [a, b, size] as const);
}

const chatWords = {
  en: { shop: "Shop", code: "Code", refresh: "Refresh", like: "Like", cancel: "Cancel", search: "Search", bell: "Alerts", help: "Help", orders: "Orders" },
  fa: { shop: "فروشگاه", code: "کد", refresh: "به‌روزرسانی", like: "پسندیدن", cancel: "لغو", search: "جست‌وجو", bell: "هشدارها", help: "راهنما", orders: "سفارش‌ها" },
};

/** The sample chat of the pictures, the alignment test and the report: every kind of button, both keyboards, 9 icons. */
export function sampleServer(lang: Lang): ChatServer {
  const server = new ChatServer(lang), w = chatWords[lang];
  const icons = { shop: shopLogo, github: file("simple-github"), r: file("lucide-refresh-cw"), heart: file("bootstrap-heart-fill"),
    star: file("tabler-star"), search: file("material-search"), bell: file("heroicons-bell"), bad: "<svg><path" };
  const text = server.messages[4]!.text;
  setIcons(server, icons, [
    [{ text: w.shop, icon: "shop", url: "https://example.test/" }, { text: w.refresh, icon: "r", style: "primary", callback_data: "r" }],
    [{ text: w.like, icon: "heart", icon_only: true, style: "success", callback_data: "fav" }, { text: w.cancel, icon: "star", style: "danger", callback_data: "del" }],
    [{ text: w.code, icon: "github", callback_data: "code" }, { text: w.help, icon: "bad", icon_only: true, callback_data: "help" }],
  ], [
    [{ text: w.orders, icon: "shop" }, { text: w.search, icon: "search", icon_only: true }, { text: "♻️" }],
    [{ text: "Alerts", icon: "bell" }, { text: "خرید", icon: "shop" }],
  ]);
  server.messages[4]!.text = text;
  return server;
}
export const sampleIcons = 9;
