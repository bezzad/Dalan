import type { Page } from "@playwright/test";
import { ChatServer, type Lang } from "./chat-fixture";
import { samples } from "./ownerIcons-fixture";

export const picture = (i: number) => "/button-icons/4/" + String(i).repeat(22) + ".png";
export const star = { name: "star", tint: true, url: picture(0) };
export const logo = { name: "logo", tint: false, url: picture(1) };

export async function iconChat(page: Page, lang: Lang) {
  await samples(page);
  const fa = lang === "fa";
  const server = new ChatServer(lang);
  server.messages[4] = { ...server.messages[4],
    inline_keyboard: [
      [{ text: fa ? "فروشگاه" : "Shop", icon: "logo", url: "https://example.test/" },
       { text: fa ? "ویرایش" : "Edit", icon: "star", style: "primary", switch_query: "order" }],
      [{ text: fa ? "پسندیدن" : "Like", icon: "star", icon_only: true, style: "success", callback_data: "fav" },
       { text: fa ? "لغو" : "Cancel", icon: "star", style: "danger", callback_data: "del" }],
      // Icon-only buttons after the owner has removed their pictures.
      [{ text: "پسندیدن", icon: "removed", icon_only: true, callback_data: "like" },
       { text: "Refresh", icon: "removed", icon_only: true, callback_data: "refresh" },
       { text: fa ? "راهنما" : "Help", callback_data: "help" }],
    ] };
  server.messages[0] = { ...server.messages[0],
    reply_keyboard: [[fa ? "سفارش‌ها" : "Orders", fa ? "نشان‌شده‌ها" : "Saved", "♻️"], ["Shop", "خرید"]],
    reply_keyboard_options: { resize: true, icons: [["logo", "star", null], ["star", "logo"]],
      icon_only: [[false, true, false], [false, false]] } };
  await server.attach(page, false);
  await page.route("**/api/bots/4/button-icons", r => r.fulfill({ json: { version: 1, icons: [logo, star] } }));
  await page.route("**/api/bots/4/status", r => r.fulfill({ json: { online: true, button_icons_version: 1 } }));
  return server;
}
