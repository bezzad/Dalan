// Rule: CLI-221
import { expect, test, type Page } from "@playwright/test";
import { readFileSync } from "node:fs";

const chat = "/@mofidbot";
const box = (page: Page) => page.locator("form.compose textarea");
const dictate = (page: Page) => page.locator("form.compose button.dictate");

async function visit(page: Page, lang: "fa" | "en", standalone = false) {
  await page.setViewportSize({ width: 320, height: 640 });
  await page.addInitScript(({ lang, standalone }) => {
    localStorage.setItem("dalan.lang", lang);
    localStorage.setItem("dalan.theme", lang === "en" ? "light" : "dark");
    if (standalone) {
      const match = window.matchMedia.bind(window);
      window.matchMedia = query => query === "(display-mode: standalone)" ? match("all") : match(query);
    }
  }, { lang, standalone });
  await page.goto(chat);
  await expect(box(page)).toBeVisible();
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
}

test("CLI-221 no speech download offline keeps the draft and explains how to retry", async ({ page, context }) => {
  await visit(page, "fa");
  // Start with a controlled visit so this test isolates offline startup from shell installation.
  await page.reload();
  await expect(box(page)).toBeVisible();
  await box(page).fill("پیش‌نویس");
  await context.setOffline(true);
  await page.reload();
  await expect(box(page)).toHaveValue("پیش‌نویس");
  await dictate(page).click();
  await expect(page.getByRole("alert")).toHaveText("برای دانلود فایل‌های گفتار به اینترنت وصل شوید.");
  await expect(box(page)).toHaveValue("پیش‌نویس");
});

test("CLI-221 real TinyASR dictates offline after one visit and reconnect keeps the draft", async ({ page, context }) => {
  test.setTimeout(120_000);
  page.on("pageerror", error => console.log("CLI-221 page error", error.message));
  page.on("console", message => {
    if (message.type() === "error" && !message.text().includes("Failed to load resource")) console.log("CLI-221", message.text());
  });
  const bytes = [...readFileSync("fixtures/speech/en_us.wav")];
  await page.addInitScript(bytes => {
    const post = Worker.prototype.postMessage;
    Worker.prototype.postMessage = function (message, ...args: any[]) {
      if (message.t === "load") {
        this.addEventListener("message", event => {
          if (event.data.t === "error") console.error("Speech worker", event.data.reason);
        });
      }
      return Reflect.apply(post, this, [message, ...args]);
    };
    let clip: AudioBuffer;
    // Headless WebKit has no audio output device. Render the same graph with a deterministic clock.
    class FixtureContext extends OfflineAudioContext {
      constructor() { super(1, clip.length, 16000); }
      createMediaStreamSource() {
        const source = this.createBufferSource();
        source.buffer = clip;
        source.start();
        return source;
      }
      async resume() { await this.startRendering(); }
      async close() {}
    }
    Object.defineProperty(window, "AudioContext", { value: FixtureContext });
    // Keep the worker, model and worklet real. Supply public audio in place of a physical microphone.
    Object.defineProperty(navigator, "mediaDevices", { value: { getUserMedia: async () => {
      clip = await new OfflineAudioContext(1, 16000, 16000).decodeAudioData(Uint8Array.from(bytes).buffer);
      return { getTracks: () => [] };
    } } });
  }, bytes);
  const sends: string[] = [];
  const downloads: string[] = [];
  let offline = false;
  context.on("request", r => {
    if (offline && (r.url().includes("/speech/") || (r.serviceWorker() && /speech-(worker|mic)\.js/.test(r.url())))) downloads.push(r.url());
    if (r.method() === "POST" && /\/(messages|files)$/.test(r.url())) sends.push(r.url());
  });
  await visit(page, "en", true);
  await dictate(page).click();
  await expect(box(page)).toHaveValue(/when you/i, { timeout: 45_000 });
  await dictate(page).click();
  await expect(dictate(page)).toHaveAttribute("aria-busy", "false", { timeout: 45_000 }); // the last words decode slowly on CI
  await box(page).fill("Draft:");
  offline = true;
  await context.setOffline(true);
  await page.reload();
  await expect(box(page)).toHaveValue("Draft:");
  await expect(page.locator("header.bot .who .face.ring")).toBeVisible();
  await dictate(page).click();
  await expect(box(page)).toHaveValue(/^Draft: when you/i, { timeout: 45_000 });
  await expect(dictate(page)).toHaveAttribute("aria-pressed", "true");
  await dictate(page).click();
  await expect(dictate(page)).toHaveAttribute("aria-busy", "false", { timeout: 45_000 }); // the last words decode slowly on CI
  const kept = await box(page).inputValue();
  await page.goto("/");
  await expect(box(page)).toHaveValue(kept);
  await box(page).press("Enter");
  expect(downloads).toEqual([]);
  offline = false;
  await context.setOffline(false);
  await expect(page.locator(".messages li").first()).toBeVisible();
  await expect(box(page)).toHaveValue(kept);
  expect(sends).toEqual([]);
});
