// Rules: CLI-83, CLI-207, CLI-208, CLI-184
// The admin settings in a real browser, with every real setting (settings-fixture.mjs): topics, search, a control for each
// kind, what is sent, risky questions, both languages, small screens. Nothing leaves the test server.
import { expect, test, type Page } from "@playwright/test";

type Lang = "en" | "fa";
type Sent = { method: string; key: string; value: string | null };

/** Opens an admin settings page and records what it sends; `fail` answers the saves with an error. */
async function open(page: Page, lang: Lang, topic = "", fail = false): Promise<Sent[]> {
  await page.context().addCookies([{ name: "persona", value: "admin", url: "http://localhost:4173" }]);
  await page.addInitScript(l => {
    localStorage.setItem("dalan.lang", l);
    localStorage.setItem("dalan.consent", "required");
  }, lang);
  const sent: Sent[] = [];
  await page.route("**/api/admin/settings/*", async route => {
    const request = route.request();
    sent.push({
      method: request.method(), key: decodeURIComponent(new URL(request.url()).pathname.split("/").pop()!),
      value: request.method() === "PUT" ? request.postDataJSON().value : null,
    });
    await (fail ? route.fulfill({ status: 500, json: { error: "failed", message: "failed" } }) : route.continue());
  });
  await page.goto(`/dashboard/admin/settings${topic && `/${topic}`}`);
  await expect(page.locator(".topic-list, .setting-list").first()).toBeVisible();
  await page.evaluate(async () => { await document.fonts.ready; });
  return sent;
}

/** The row of a setting, by its name. */
const row = (page: Page, name: string) => page.locator(".admin-setting").filter({ has: page.getByRole("heading", { name, exact: false }) }).first();

test("CLI-83 the page opens with the topics; one opens at its own address, and Back opens the list", async ({ page }) => {
  await open(page, "en");
  await expect(page.locator(".topic-list li")).toHaveCount(12);
  await expect(page.locator(".admin-setting")).toHaveCount(0);
  const data = page.locator(".topic-list a.line", { hasText: "Files, data and backup" });
  await expect(data).toContainText("1 changed");
  await expect(page.locator(".topic-list a.line", { hasText: "Bots and messages" })).not.toContainText("changed");
  await data.click();
  await expect(page).toHaveURL(/\/dashboard\/admin\/settings\/data$/);
  await expect(page.locator("h2.head")).toHaveText("Files, data and backup");
  const kept = row(page, "Access log kept for");
  await expect(kept).toContainText("Older rows of the access log are deleted.");
  await expect(kept.locator(".unit")).toHaveText("days");
  await expect(kept.locator(".setting-default")).toContainText("180 days");
  await page.reload();
  await expect(kept).toBeVisible();
  await page.locator("button.back:visible").click();
  await expect(page).toHaveURL(/\/dashboard\/admin\/settings$/);
  await expect(page.locator(".topic-list")).toBeVisible();
});

test("CLI-83 no code key, True or False is on any page of the settings", async ({ page }) => {
  await open(page, "fa");
  const paths = await page.locator(".topic-list a.line").evaluateAll(links => links.map(link => link.getAttribute("href")!));
  let shown = 0;
  for (const path of ["/dashboard/admin/settings", ...paths]) {
    await page.goto(path);
    await expect(page.locator(".topic-list, .setting-list").first()).toBeVisible();
    await page.locator("details.setting-advanced").evaluateAll(all => all.forEach(each => { (each as HTMLDetailsElement).open = true; }));
    const text = await page.locator("section.page").innerText();
    expect(text, path).not.toMatch(/\b(Identity|Relay|Sites|Notification|Admin|Dalan):\w/);
    expect(text, path).not.toMatch(/\b(true|false|seconds|minutes|days|characters)\b/i);
    shown += await page.locator(".admin-setting").count();
  }
  expect(shown).toBe(241); // Includes seven button icon settings.
});

for (const lang of ["en", "fa"] as const) test(`CLI-83 all seven button icon limits are together in Bots (${lang})`, async ({ page }) => {
  await open(page, lang, "bots");
  const name = lang === "en" ? "Button icons" : "آیکن‌های دکمه";
  const group = page.locator(".setting-group").filter({ has: page.getByRole("heading", { name, exact: true }) });
  await expect(group.locator(".admin-setting.is-number input")).toHaveCount(7);
});

test("CLI-216 CLI-220 dictation and transcription limits are in Bots and messages", async ({ page }) => {
  const sent = await open(page, "en", "bots");
  const enabled = row(page, "Dictation").getByRole("switch");
  await expect(enabled).toBeChecked();
  await enabled.click();
  await expect(page.locator(".toast.ok")).toBeVisible();
  expect(sent).toEqual([{ method: "PUT", key: "Relay:SpeechEnabled", value: "false" }]);
  await page.locator("details.setting-advanced > summary").click();
  for (const name of ["Speech download size", "Speech loading timeout", "Dictation timeout", "Transcription file size", "Transcription duration"])
    await expect(row(page, name)).toBeVisible();
});

test("CLI-83 the search looks in every topic by name, help and key, and names the topic; Changed only", async ({ page }) => {
  await open(page, "en");
  const find = page.getByRole("searchbox");
  await find.fill("AccessLogRetention");
  await expect(page.locator(".admin-setting")).toHaveCount(1);
  await expect(page.locator(".setting-group > h2")).toHaveText(["Files, data and backup"]);
  await find.fill("confirm words");
  await expect(page.locator(".setting-group > h2")).toHaveText(["Users and accounts"]);
  await find.fill("no such setting");
  await expect(page.locator(".admin-setting")).toHaveCount(0);
  await find.fill("");
  await expect(page.locator(".topic-list")).toBeVisible();
  await page.getByRole("button", { name: "Changed only" }).click();
  await expect(page.locator(".admin-setting")).toHaveCount(3);
});

test("CLI-207 CLI-208 a switch saves at once, and goes back when the save fails", async ({ page }) => {
  const sent = await open(page, "en", "accounts");
  const builder = row(page, "Builder without approval");
  const box = builder.getByRole("switch");
  await expect(box).toBeChecked();
  // On is its default: no default line, no Save, no Cancel.
  await expect(builder.locator("button:visible")).toHaveCount(0);
  await box.focus();
  await page.keyboard.press("Space");
  await expect(page.locator(".toast.ok")).toBeVisible();
  expect(sent).toEqual([{ method: "PUT", key: "Identity:AutoBuilder", value: "false" }]);
  await expect(box).not.toBeChecked();
  await expect(box).toBeFocused();
  await expect(builder.locator(".setting-default")).toContainText("Default: On");
  await builder.getByRole("button", { name: "Back to default" }).click();
  await expect(box).toBeChecked();
  expect(sent[1]).toEqual({ method: "DELETE", key: "Identity:AutoBuilder", value: null });

  await page.unrouteAll();
  await open(page, "en", "accounts", true);
  await box.click();
  await expect(page.locator(".toast.error")).toBeVisible();
  await expect(box).toBeChecked();
});

test("CLI-207 CLI-208 a number: page digits, both digit kinds, the range, Save and Cancel only while it differs", async ({ page }) => {
  const sent = await open(page, "fa", "sms-email");
  const digits = row(page, "رقم‌های کد پیامک");
  const input = digits.getByRole("textbox");
  const buttons = digits.locator("button:visible");
  await expect(input).toHaveValue(/^[۰-۹]$/);
  await expect(digits.locator(".unit")).toHaveText("رقم");
  await expect(buttons).toHaveCount(0);
  await expect(digits.locator(".control p:visible")).toHaveCount(0);
  const before = await input.inputValue();

  await input.fill("۸");
  await expect(digits.locator(".control .note:visible")).toHaveText("بازه‌ی مجاز: ۴ تا ۱۰");
  await expect(buttons).toHaveText(["ذخیره", "لغو"]);
  await digits.getByRole("button", { name: "لغو" }).click();
  await expect(input).toHaveValue(before);
  await expect(buttons).toHaveCount(0);

  await input.fill("99");
  await expect(digits.locator(".error")).toHaveText("یک عدد از ۴ تا ۱۰ وارد کنید.");
  await expect(digits.locator(".error")).toHaveCSS("color", await digits.locator(".amount").evaluate(el => getComputedStyle(el).borderTopColor));
  await expect(digits.getByRole("button", { name: "ذخیره" })).toBeDisabled();
  await input.press("Enter");
  await input.fill("abc");
  await expect(digits.getByRole("button", { name: "ذخیره" })).toBeDisabled();
  expect(sent).toEqual([]);

  await input.fill("۸");
  await input.press("Enter");
  await expect(page.locator(".toast.ok")).toBeVisible();
  expect(sent).toEqual([{ method: "PUT", key: "Identity:SmsCodeDigits", value: "8" }]);
  await expect(input).toHaveValue("۸");
  await expect(digits.getByRole("button", { name: "بازگشت به پیش‌فرض" })).toBeVisible();
});

test("CLI-207 a list is chips, saved in its stored form; the sign-up fields are check boxes", async ({ page }) => {
  const sent = await open(page, "en", "accounts");
  const words = row(page, "Account delete confirm words");
  await expect(words.locator(".chip bdi")).toHaveText(["DELETE", "حذف"]);
  await words.getByRole("textbox").fill("remove");
  await words.getByRole("textbox").press("Enter");
  await words.getByRole("button", { name: "Remove DELETE" }).click();
  expect(sent).toEqual([]);
  await words.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page.locator(".toast.ok")).toBeVisible();
  expect(sent).toEqual([{ method: "PUT", key: "Identity:DeleteConfirmWords", value: "حذف,remove" }]);
  await expect(words.locator(".setting-default")).toContainText("DELETE, حذف");

  const fields = row(page, "Sign-up fields");
  await fields.getByRole("checkbox", { name: "Password" }).uncheck();
  await fields.getByRole("button", { name: "Save", exact: true }).click();
  await expect.poll(() => sent.length).toBe(2);
  expect(sent[1]).toEqual({ method: "PUT", key: "Identity:SignupFields", value: "username,contact" });
});

test("CLI-208 a risky setting asks with both values in words, a switch too; Cancel sends nothing", async ({ page }) => {
  const sent = await open(page, "en", "sites");
  const own = row(page, "Own domains for sites").getByRole("switch");
  await own.click();
  const question = page.locator("dialog.ask");
  await expect(question).toContainText("Own domains for sites");
  await expect(question).toContainText(/from \u2068On\u2069 to \u2068Off\u2069/);
  await question.getByRole("button", { name: "Cancel" }).click();
  await expect(own).toBeChecked();
  expect(sent).toEqual([]);
  await own.click();
  await question.getByRole("button", { name: "Continue" }).click();
  await expect(page.locator(".toast.ok")).toBeVisible();
  await expect(own).not.toBeChecked();
  expect(sent).toEqual([{ method: "PUT", key: "Sites:CustomDomainsEnabled", value: "false" }]);

  await page.locator("details.setting-advanced > summary").click();
  await row(page, "Site address scheme").getByRole("radio", { name: "http", exact: true }).click();
  await expect(question).toContainText(/from \u2068https\u2069 to \u2068http\u2069/);
  await question.getByRole("button", { name: "Cancel" }).click();
  await expect(row(page, "Site address scheme").getByRole("radio", { name: "https", exact: true })).toBeChecked();
  expect(sent).toHaveLength(1);
});

for (const lang of ["en", "fa"] as const) {
  for (const [width, height] of [[320, 740], [390, 844], [740, 360], [1280, 800]] as const) {
    test(`CLI-83 CLI-184 the settings fit and line up (${lang}, ${width}×${height})`, async ({ page }) => {
      await page.setViewportSize({ width, height });
      await open(page, lang);
      for (const topic of ["", "/accounts", "/sites", "/sms-email", "/login", "/bots"]) {
        await page.goto(`/dashboard/admin/settings${topic}`);
        await expect(page.locator(".topic-list, .setting-list").first()).toBeVisible();
        await page.locator("details.setting-advanced").evaluateAll(all => all.forEach(each => { (each as HTMLDetailsElement).open = true; }));
        const found = await page.evaluate(() => {
          const out: string[] = [];
          const rtl = document.documentElement.dir === "rtl";
          const off = (a: number, b: number) => Math.abs(a - b) > 1;
          const box = (el: Element) => el.getBoundingClientRect();
          const end = (r: DOMRect) => rtl ? r.left : r.right;
          const start = (r: DOMRect) => rtl ? r.right : r.left;
          if (document.documentElement.scrollWidth > document.documentElement.clientWidth) out.push("the page scrolls sideways");
          for (const list of document.querySelectorAll(".setting-list, .topic-list")) {
            const all = [...list.children].map(el => box(el));
            for (const r of all) if (off(r.left, all[0]!.left) || off(r.right, all[0]!.right)) out.push(`row edges ${r.left}..${r.right}`);
          }
          // The words of a topic keep the most of its row, also beside "1 changed"; Back is as wide as its words.
          for (const line of document.querySelectorAll(".topic-list a.line"))
            if (box(line.querySelector(".who")!).width < box(line).width * .55) out.push(`${line.textContent}: no room for its words`);
          const back = document.querySelector(".to-topics");
          if (back && box(back).width > 200) out.push("Back is as wide as the page");
          for (const input of document.querySelectorAll(".chips-add input"))
            if (getComputedStyle(input).direction !== document.documentElement.dir) out.push("the empty chip field is not in the page's direction");
          for (const each of document.querySelectorAll(".admin-setting")) {
            const name = each.querySelector("h3")!.textContent!;
            const outer = box(each);
            for (const el of each.querySelectorAll("input, .amount, .chip, .radio-card, button")) {
              const r = box(el);
              if (r.width > 0 && (r.left < outer.left - 1 || r.right > outer.right + 1)) out.push(`${name}: a control leaves the row`);
            }
            const toggle = each.querySelector("input.switch");
            if (toggle) {
              const r = box(toggle), title = [...each.querySelector("h3 label")!.getClientRects()][0]!;
              if (off(end(r), end(outer))) out.push(`${name}: the switch is not at the row's end`);
              if (Math.abs((r.top + r.bottom) / 2 - (title.top + title.bottom) / 2) > 3) out.push(`${name}: the switch is not on the title's line`);
            }
            const amount = each.querySelector(".amount");
            if (amount && (innerWidth < 760 ? off(start(box(amount)), start(outer)) : off(end(box(amount)), end(outer)))) out.push(`${name}: the number is off its edge`);
          }
          return out;
        });
        expect(found, topic).toEqual([]);
      }
    });
  }
}
