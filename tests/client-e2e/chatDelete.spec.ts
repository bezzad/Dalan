// Rules: CLI-224, CLI-225, CLI-226, CLI-52, CLI-07, CLI-88, CLI-115, CLI-143, CLI-184
// In a real browser, with a made-up chat: Delete in the message menu and "Clear all chat messages" in the bot's details.
import { devices, expect, test, type Locator, type Page } from "@playwright/test";
import { botName, ChatServer, openChat, type Lang } from "./chat-fixture";

const words = {
  en: { reply: "Reply", copy: "Copy", del: "Delete", cancel: "Cancel", start: "Start", deleted: "Deleted message", copied: "Copied.",
    deleteStep: "Delete message", messageDeleted: "Message deleted.", clear: "Clear all chat messages", cleared: "Messages cleared.",
    own: /may have its own copy/, forever: /cannot be undone/, stays: /stay/, failed: /./ },
  fa: { reply: "پاسخ", copy: "کپی", del: "حذف", cancel: "لغو", start: "شروع", deleted: "پیام حذف‌شده", copied: "کپی شد.",
    deleteStep: "حذف پیام", messageDeleted: "پیام حذف شد.", clear: "پاک‌کردن همه‌ی پیام‌ها", cleared: "پیام‌ها پاک شدند.",
    own: /نسخه‌ای نزد خودش/, forever: /برگشت ندارد/, stays: /می‌ماند/, failed: /./ },
};
const bubble = (page: Page, id: number) => page.locator(`.messages li[data-id="${id}"]`);
const menu = (page: Page) => page.locator(".message-menu");
const question = (page: Page) => page.locator("dialog.modal.ask");
const details = (page: Page) => page.locator("dialog.bot-info");
const clearButton = (page: Page, lang: Lang) => details(page).getByRole("button", { name: words[lang].clear, exact: true });

/** Right-click on the text of a message. */
const openMenu = (page: Page, id: number) => bubble(page, id).locator("p").click({ button: "right", position: { x: 4, y: 6 } });
/** The menu's Delete, found by its look, so a missing one fails here and not later. */
async function pickDelete(page: Page, id: number, lang: Lang): Promise<void> {
  await openMenu(page, id);
  await expect(menu(page).getByRole("menuitem")).toHaveText([words[lang].reply, words[lang].copy, words[lang].del]);
  await menu(page).getByRole("menuitem", { name: words[lang].del, exact: true }).click();
  await expect(question(page)).toBeVisible();
}
async function openDetails(page: Page): Promise<void> {
  await page.locator("header.bot button.bot-info").click();
  await expect(details(page)).toBeVisible();
}
/** Both buttons of the question are whole inside its padding: one that is too wide goes to a line of its own. */
const buttonsFit = async (page: Page) => {
  for (const button of await question(page).getByRole("button").all()) {
    const [text, box] = [(await question(page).locator("p").boundingBox())!, (await button.boundingBox())!];
    expect(box.x).toBeGreaterThanOrEqual(text.x - 1);
    expect(box.x + box.width).toBeLessThanOrEqual(text.x + text.width + 1);
  }
};
const inside = async (page: Page, target: Locator) => {
  const box = (await target.boundingBox())!, screen = page.viewportSize()!;
  expect(box.x).toBeGreaterThanOrEqual(0);
  expect(box.y).toBeGreaterThanOrEqual(0);
  expect(box.x + box.width).toBeLessThanOrEqual(screen.width);
  expect(box.y + box.height).toBeLessThanOrEqual(screen.height);
};

for (const lang of ["en", "fa"] as const) {
  const w = words[lang];

  test(`CLI-224 CLI-52 the menu of a message ends with a red Delete and its bin icon (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    await openChat(page, server, lang);
    for (const id of [5, 6]) {
      await openMenu(page, id);
      const items = menu(page).getByRole("menuitem");
      await expect(items).toHaveText([w.reply, w.copy, w.del]);
      const last = items.last();
      await expect(last.locator("svg.glyph")).toBeVisible();
      const [color, danger] = await last.evaluate(element => {
        const probe = document.createElement("i");
        probe.style.color = "var(--danger)";
        element.append(probe);
        const found = [getComputedStyle(element).color, getComputedStyle(probe).color];
        probe.remove();
        return found;
      });
      expect(color).toBe(danger);
      // CLI-184: the three rows have one size and the words start on one edge.
      const starts = await items.evaluateAll(rows => rows.map(row => {
        const range = document.createRange();
        range.selectNodeContents(row.firstElementChild ?? row);
        const words = range.getBoundingClientRect(), box = row.getBoundingClientRect();
        return { edge: Math.round(document.documentElement.dir === "rtl" ? words.right : words.left), width: Math.round(box.width), height: Math.round(box.height) };
      }));
      expect(new Set(starts.map(row => JSON.stringify(row))).size, JSON.stringify(starts)).toBe(1);
      await page.keyboard.press("Escape");
      await expect(menu(page)).toBeHidden();
    }
    expect(server.deletes).toEqual([]);
  });

  test(`CLI-224 CLI-226 a message of the bot and one of the user are deleted, and stay away after a reload (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    server.pinned = 3;
    await openChat(page, server, lang);
    await expect(page.locator("button.pinned")).toBeVisible();

    await pickDelete(page, 3, lang);
    await expect(question(page).locator("p")).toHaveText(w.own);
    await expect(question(page).locator("p")).toHaveText(w.forever);
    await question(page).getByRole("button", { name: w.deleteStep, exact: true }).click();
    await expect(bubble(page, 3)).toHaveCount(0);
    await expect(page.locator(".toast")).toHaveText(w.messageDeleted);
    await expect(page.locator("button.pinned")).toBeHidden();
    // REL-76: the quote of it has no text any more.
    await expect(bubble(page, 4).locator(".quote")).toContainText(w.deleted);

    await pickDelete(page, 6, lang);
    await question(page).getByRole("button", { name: w.deleteStep, exact: true }).click();
    await expect(bubble(page, 6)).toHaveCount(0);
    expect(server.deletes).toEqual(["/api/bots/4/messages/3", "/api/bots/4/messages/6"]);

    await page.reload();
    await expect(page.locator(".messages li")).toHaveCount(4);
    await expect(bubble(page, 3)).toHaveCount(0);
    await expect(bubble(page, 6)).toHaveCount(0);
  });

  test(`CLI-224 CLI-143 Cancel and Escape send nothing, and the message stays (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    await openChat(page, server, lang);
    await pickDelete(page, 5, lang);
    await expect(question(page).getByRole("button", { name: w.cancel, exact: true })).toBeFocused();
    await question(page).getByRole("button", { name: w.cancel, exact: true }).click();
    await expect(question(page)).toHaveCount(0);
    await pickDelete(page, 5, lang);
    await page.keyboard.press("Escape");
    await expect(question(page)).toHaveCount(0);
    await expect(page.locator(".messages li")).toHaveCount(6);
    expect(server.deletes).toEqual([]);
  });

  test(`CLI-224 a failed delete keeps the message and says so; one that is gone already leaves (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    await openChat(page, server, lang);
    for (const failure of [{ status: 500, error: "server_error" }, "offline"] as const) {
      server.failure = failure;
      await pickDelete(page, 5, lang);
      await question(page).getByRole("button", { name: w.deleteStep, exact: true }).click();
      await expect(page.locator(".toast.error")).toBeVisible();
      await expect(bubble(page, 5)).toBeVisible();
      await expect(bubble(page, 5)).not.toHaveAttribute("aria-busy", "true");
      await page.locator(".toast.error").click();
    }
    server.failure = { status: 404, error: "message_not_found" };
    await pickDelete(page, 5, lang);
    await question(page).getByRole("button", { name: w.deleteStep, exact: true }).click();
    await expect(bubble(page, 5)).toHaveCount(0);
  });

  test(`CLI-224 while the delete is on its way the message is marked and is not deleted twice (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    let release = () => {};
    server.hold = new Promise(resolve => { release = resolve; });
    await openChat(page, server, lang);
    await pickDelete(page, 5, lang);
    await question(page).getByRole("button", { name: w.deleteStep, exact: true }).click();
    await expect(bubble(page, 5)).toHaveAttribute("aria-busy", "true");
    await openMenu(page, 5);
    await expect(menu(page).getByRole("menuitem", { name: w.del, exact: true })).toBeDisabled();
    await page.keyboard.press("Escape");
    release();
    await expect(bubble(page, 5)).toHaveCount(0);
    expect(server.deletes).toEqual(["/api/bots/4/messages/5"]);
  });

  test(`CLI-52 Reply and Copy work as before; the reply bar closes when its message is deleted (${lang})`, async ({ page, context }) => {
    await context.grantPermissions(["clipboard-read", "clipboard-write"]);
    const server = new ChatServer(lang);
    await openChat(page, server, lang);
    await openMenu(page, 5);
    await menu(page).getByRole("menuitem", { name: w.copy, exact: true }).click();
    await expect(page.locator(".toast")).toHaveText(w.copied);
    expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(server.messages[4]!.text);

    await openMenu(page, 5);
    await menu(page).getByRole("menuitem", { name: w.reply, exact: true }).click();
    await expect(page.locator(".reply-bar")).toBeVisible();
    await expect(page.locator("form.compose textarea")).toBeFocused();
    await page.locator("form.compose textarea").fill("half");

    await pickDelete(page, 6, lang);
    await question(page).getByRole("button", { name: w.deleteStep, exact: true }).click();
    await expect(bubble(page, 6)).toHaveCount(0);
    await expect(page.locator(".reply-bar")).toBeVisible();
    await pickDelete(page, 5, lang);
    await question(page).getByRole("button", { name: w.deleteStep, exact: true }).click();
    await expect(page.locator(".reply-bar")).toBeHidden();
    await expect(page.locator("form.compose textarea")).toHaveValue("half");
  });

  test(`CLI-224 with only the keyboard: reach a message, open its menu, walk it, cancel and delete (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    await openChat(page, server, lang);
    // The newest message is one stop of the Tab key; the arrows walk to the others.
    await expect(bubble(page, 6)).toHaveAttribute("tabindex", "0");
    await expect(page.locator('.messages li[tabindex="0"]')).toHaveCount(1);
    await bubble(page, 6).focus();
    await page.keyboard.press("ArrowUp");
    await expect(bubble(page, 5)).toBeFocused();
    await page.keyboard.press("Enter");
    const items = menu(page).getByRole("menuitem");
    await expect(items.first()).toBeFocused();
    await page.keyboard.press("ArrowUp");
    await expect(items.last()).toBeFocused();
    await page.keyboard.press("Home");
    await expect(items.first()).toBeFocused();
    await page.keyboard.press("Escape");
    await expect(menu(page)).toBeHidden();
    await expect(bubble(page, 5)).toBeFocused();

    await page.keyboard.press("Shift+F10");
    await page.keyboard.press("End");
    await page.keyboard.press("Enter");
    await expect(question(page).getByRole("button", { name: w.cancel, exact: true })).toBeFocused();
    await page.keyboard.press("Enter");
    await expect(question(page)).toHaveCount(0);
    await expect(bubble(page, 5)).toBeFocused();
    expect(server.deletes).toEqual([]);

    await page.keyboard.press("Enter");
    await page.keyboard.press("End");
    await page.keyboard.press("Enter");
    await page.keyboard.press("Tab");
    await page.keyboard.press("Enter");
    await expect(bubble(page, 5)).toHaveCount(0);
    // The focus goes to the message that took its place, never back to the top of the page.
    await expect(bubble(page, 6)).toBeFocused();
  });

  test(`CLI-225 CLI-07 CLI-88 clearing keeps the bot, the message box, the keyboard and the draft, also after a reload (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    server.pinned = 3;
    await openChat(page, server, lang);
    await page.locator("form.compose textarea").fill("half");
    await openDetails(page);
    const clear = clearButton(page, lang);
    await expect(clear).toBeEnabled();
    await expect(clear.locator("svg.glyph")).toBeVisible();
    await clear.click();
    const text = question(page).locator("p");
    await expect(text).toContainText(botName[lang]);
    for (const part of [w.own, w.forever, w.stays]) await expect(text).toHaveText(part);
    await question(page).getByRole("button", { name: w.clear, exact: true }).click();
    await expect(details(page)).toHaveCount(0);
    await expect(page.locator(".toast")).toHaveText(w.cleared);
    expect(server.deletes).toEqual(["/api/bots/4/messages?up_to=6"]);

    for (const round of ["now", "after a reload"]) {
      if (round !== "now") {
        await page.waitForTimeout(400);  // the draft is kept after a short quiet
        await page.reload();
      }
      await expect(page.locator("header.bot .name"), round).toHaveText(botName[lang]);
      await expect(page.locator("form.compose"), round).toBeVisible();
      await expect(page.locator("form.compose textarea"), round).toHaveValue("half");
      await expect(page.locator(".keyboard .keys button"), round).toHaveCount(3);
      await expect(page.locator(".messages li"), round).toHaveCount(0);
      await expect(page.locator("button.pinned"), round).toBeHidden();
      await expect(page.locator("button.start"), round).toBeHidden();
    }
    // Nothing is left to clear.
    await openDetails(page);
    await expect(clearButton(page, lang)).toBeDisabled();
  });

  test(`CLI-225 an active chat whose messages were all swept shows the message box, not Start (${lang})`, async ({ page }) => {
    await openChat(page, new ChatServer(lang, []), lang);
    await expect(page.locator("form.compose")).toBeVisible();
    await expect(page.locator("button.start")).toBeHidden();
  });

  test(`CLI-225 Cancel sends nothing; a failure keeps the details and the messages (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    await openChat(page, server, lang);
    await openDetails(page);
    await clearButton(page, lang).click();
    await question(page).getByRole("button", { name: w.cancel, exact: true }).click();
    await expect(details(page)).toBeVisible();
    await expect(clearButton(page, lang)).toBeFocused();
    expect(server.deletes).toEqual([]);

    let release = () => {};
    server.hold = new Promise(resolve => { release = resolve; });
    server.failure = { status: 500, error: "server_error" };
    await clearButton(page, lang).click();
    await question(page).getByRole("button", { name: w.clear, exact: true }).click();
    await expect(clearButton(page, lang)).toHaveAttribute("aria-busy", "true");
    await expect(clearButton(page, lang)).toBeDisabled();
    release();
    await expect(page.locator(".toast.error")).toBeVisible();
    // The page behind an open dialog is dim and silent, so the details say it too.
    await expect(details(page).getByRole("alert")).toHaveText(w.failed);
    await expect(clearButton(page, lang)).toBeEnabled();
    await expect(page.locator(".messages li")).toHaveCount(6);
    server.failure = server.hold = null;
    await clearButton(page, lang).click();
    await question(page).getByRole("button", { name: w.clear, exact: true }).click();
    await expect(details(page)).toHaveCount(0);
    await expect(page.locator(".messages li")).toHaveCount(0);
  });

  test(`CLI-225 a message that comes while the question is open stays (${lang})`, async ({ page }) => {
    const server = new ChatServer(lang);
    await openChat(page, server, lang);
    await expect(bubble(page, 6)).toBeVisible();
    await openDetails(page);
    await clearButton(page, lang).click();
    await expect(question(page)).toBeVisible();
    server.botWrites(lang === "fa" ? "پیام تازه" : "A new message");
    await expect(bubble(page, 7)).toHaveCount(1);
    await question(page).getByRole("button", { name: w.clear, exact: true }).click();
    await expect(details(page)).toHaveCount(0);
    expect(server.deletes).toEqual(["/api/bots/4/messages?up_to=6"]);
    await expect(page.locator(".messages li")).toHaveCount(1);
    await expect(bubble(page, 7)).toBeVisible();
  });

  test(`CLI-226 another device follows a delete and a clear without a reload (${lang})`, async ({ page, context }) => {
    const server = new ChatServer(lang);
    server.pinned = 5;
    const other = await context.newPage();
    await openChat(other, server, lang);
    await openChat(page, server, lang);
    await expect(bubble(other, 6)).toBeVisible();
    await pickDelete(page, 3, lang);
    await question(page).getByRole("button", { name: w.deleteStep, exact: true }).click();
    await expect(bubble(page, 3)).toHaveCount(0);
    server.live();
    await expect(bubble(other, 3)).toHaveCount(0);
    await expect(bubble(other, 4).locator(".quote")).toContainText(w.deleted);

    await openDetails(page);
    await clearButton(page, lang).click();
    await question(page).getByRole("button", { name: w.clear, exact: true }).click();
    await expect(page.locator(".messages li")).toHaveCount(0);
    server.live();
    await expect(other.locator(".messages li")).toHaveCount(0);
    await expect(other.locator("button.pinned")).toBeHidden();
    await expect(other.locator("form.compose")).toBeVisible();
  });

  for (const viewport of [{ width: 320, height: 740 }, { width: 740, height: 360 }, { width: 1280, height: 800 }]) {
    for (const theme of ["light", "dark"] as const) {
      test(`CLI-224 CLI-225 CLI-184 the menu, the details and both questions fit ${viewport.width}×${viewport.height} (${lang}, ${theme})`, async ({ page }) => {
        await page.setViewportSize(viewport);
        await openChat(page, new ChatServer(lang), lang, theme);
        await expect(bubble(page, 6)).toBeVisible();
        await page.evaluate(() => document.fonts.ready);
        // The press is in the corner of the newest message, near the bottom of the list.
        const box = (await bubble(page, 6).boundingBox())!;
        await page.mouse.click(box.x + box.width - 4, box.y + box.height - 4, { button: "right" });
        await expect(menu(page).getByRole("menuitem")).toHaveText([w.reply, w.copy, w.del]);
        await inside(page, menu(page));
        await menu(page).getByRole("menuitem").last().click();
        await inside(page, question(page));
        await buttonsFit(page);
        await page.keyboard.press("Escape");

        await openDetails(page);
        await inside(page, details(page));
        const clear = clearButton(page, lang);
        await clear.scrollIntoViewIfNeeded();
        await inside(page, clear);
        const [row, button] = [(await details(page).locator(".link").boundingBox())!, (await clear.boundingBox())!];
        expect(Math.abs(row.x - button.x)).toBeLessThanOrEqual(1);
        expect(Math.abs(row.width - button.width)).toBeLessThanOrEqual(1);
        expect(button.height).toBeGreaterThanOrEqual(40);
        expect(button.y - (row.y + row.height), "room between the link and the clear").toBeGreaterThanOrEqual(16);
        await clear.click();
        await inside(page, question(page));
        await buttonsFit(page);
        for (const each of [details(page), question(page)]) expect(await each.evaluate(e => e.scrollWidth <= e.clientWidth)).toBe(true);
        expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
      });
    }
  }
}

const { defaultBrowserType: _, ...phone } = devices["Pixel 7"];
test.describe("on a phone", () => {
  test.use(phone);
  for (const lang of ["en", "fa"] as const) {
    test(`CLI-52 CLI-224 a long press opens the menu with Delete; a scroll does not (${lang})`, async ({ page }) => {
      const server = new ChatServer(lang);
      await openChat(page, server, lang);
      const touch = (type: string, dy = 0) => bubble(page, 5).evaluate((item, { type, dy }) => {
        const box = item.getBoundingClientRect();
        const at = new Touch({ identifier: 1, target: item, clientX: box.left + 12, clientY: box.top + 12 + dy });
        const ended = type === "touchend";
        item.dispatchEvent(new TouchEvent(type, { bubbles: true, cancelable: true, touches: ended ? [] : [at], changedTouches: [at] }));
      }, { type, dy });
      await touch("touchstart");
      await touch("touchmove", 30);
      await page.waitForTimeout(700);
      await touch("touchend", 30);
      await expect(menu(page)).toBeHidden();

      await touch("touchstart");
      await expect(menu(page)).toBeVisible();
      await touch("touchend");
      await expect(menu(page).getByRole("menuitem")).toHaveText([words[lang].reply, words[lang].copy, words[lang].del]);
      await menu(page).getByRole("menuitem").last().tap();
      await question(page).getByRole("button", { name: words[lang].deleteStep, exact: true }).tap();
      await expect(bubble(page, 5)).toHaveCount(0);
      expect(server.deletes).toEqual(["/api/bots/4/messages/5"]);
      // A message takes no focus on a touch screen, so a tap never closes the phone's keyboard.
      await expect(page.locator(".messages li[tabindex]")).toHaveCount(0);
    });
  }
});
