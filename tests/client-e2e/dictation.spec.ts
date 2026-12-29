// Rule: CLI-215
// Rule: CLI-216
// Rule: CLI-217
// Rule: CLI-222
import { expect, test, type Page } from "@playwright/test";

test.use({ serviceWorkers: "block" });

const box = (page: Page) => page.locator("form.compose textarea");
const button = (page: Page) => page.locator("form.compose button.dictate");
const speak = (page: Page, words: string[], commit = false) => page.evaluate(({ words, commit }) => {
  (window as any).fake.say(words, commit);
}, { words, commit });

async function chat(page: Page, lang = "en", theme = "light") {
  await page.setViewportSize({ width: 320, height: 640 });
  await page.addInitScript(({ lang, theme }) => {
    localStorage.setItem("dalan.lang", lang);
    localStorage.setItem("dalan.theme", theme);
    // A standalone app changes chat without a document reload. Inspect the old track after navigation.
    const media = window.matchMedia.bind(window);
    window.matchMedia = query => query === "(display-mode: standalone)" ? media("all") : media(query);
    const w = window as any;
    const fake = w.fake = { tracks: 0, workers: 0, ends: 0, loads: 0, pcm: 0, stall: false };
    Object.defineProperty(navigator, "mediaDevices", { value: { getUserMedia: async () => {
      fake.tracks++;
      const track = { stop: () => fake.tracks-- };
      return { getTracks: () => [track] };
    } } });
    w.AudioContext = class {
      audioWorklet = { addModule: async () => {} };
      createMediaStreamSource() { return { connect() {} }; }
      async resume() {}
      async close() {}
    };
    w.AudioWorkletNode = class {
      port: any = {};
      connect() { this.port.onmessage({ data: new Float32Array(640) }); }
    };
    w.Worker = class {
      onmessage: any;
      constructor() { fake.workers++; }
      terminate() { fake.ends++; }
      postMessage(m: any) {
        const reply = (data: any) => queueMicrotask(() => this.onmessage?.({ data: { n: m.n, ...data } }));
        if (m.t === "load") {
          fake.loads++;
          reply({ t: "progress", percent: 37 });
          if (!fake.stall) reply({ t: "ready" });
        }
        if (m.t === "start") {
          fake.lang = m.lang;
          fake.say = (words: string[], commit: boolean) => {
            const timed = words.map((text, i) => ({ text, start: i, end: i + 0.8 }));
            reply({ t: "words", events: [commit ? { type: "commit", words: timed } : { type: "partial", open: timed, tail: [] }] });
          };
        }
        if (m.t === "pcm") {
          fake.pcm += m.pcm.length;
          reply({ t: "words", events: [], samples: m.pcm.length });
        }
        if (m.t === "stop") reply({ t: "end", events: [{ type: "commit", words: [{ text: "done", start: 5, end: 6 }] }] });
      }
    };
  }, { lang, theme });
  const sends: string[] = [];
  page.on("request", r => {
    if (r.method() === "POST" && /\/(messages|files)$/.test(r.url())) sends.push(r.url());
  });
  await page.goto("/@mofidbot");
  await expect(box(page)).toBeVisible();
  await expect(button(page)).toBeVisible();
  return sends;
}

async function start(page: Page) {
  await button(page).click();
  await expect.poll(() => page.evaluate(() => (window as any).fake.pcm)).toBeGreaterThan(0);
  await expect(button(page)).toHaveAttribute("aria-pressed", "true");
}

for (const lang of ["en", "fa"]) for (const theme of ["light", "dark"]) {
  test(`CLI-215 CLI-184 live words and edits before Stop at 320px, ${lang} ${theme}`, async ({ page }) => {
    const sends = await chat(page, lang, theme);
    await expect(button(page)).toHaveAccessibleName(lang === "en" ? /Dictate/ : /گفتار/);
    const row = await page.locator("form.compose > button:visible, form.compose textarea").evaluateAll(nodes =>
      nodes.map(n => { const r = n.getBoundingClientRect(); return r.y + r.height / 2; }));
    expect(Math.max(...row) - Math.min(...row)).toBeLessThanOrEqual(1);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
    expect(await page.evaluate(() => (window as any).fake.workers)).toBe(0);
    await box(page).fill("typed");
    await start(page);
    expect(await page.evaluate(() => (window as any).fake.lang)).toBe(lang);
    await speak(page, ["سلم"]);
    await expect(box(page)).toHaveValue("typed سلم");
    await box(page).fill("typed سلم end");
    await speak(page, ["سلام", "دنیا"]);
    await expect(box(page)).toHaveValue("typed سلام دنیا end");
    await box(page).fill("first typed سلام دنیا end");
    await speak(page, ["سلام", "دنیا"], true);
    await speak(page, ["next"]);
    await expect(box(page)).toHaveValue("first typed سلام دنیا next end");
    await button(page).click();
    await expect(box(page)).toHaveValue("first typed سلام دنیا done end");
    expect(await page.evaluate(() => (window as any).fake.tracks)).toBe(0);
    await expect.poll(() => page.evaluate(() => localStorage.getItem("dalan.draft.1.4"))).toBe("first typed سلام دنیا done end");
    expect(sends).toEqual([]);
  });
}

test("CLI-215 editing inside a partial protects it and long speech scrolls", async ({ page }) => {
  await chat(page);
  await start(page);
  await speak(page, ["one", "two"]);
  await expect(box(page)).toHaveValue("one two");
  await box(page).fill("one 2");
  await speak(page, ["one", "two", "three"]);
  await expect(box(page)).toHaveValue("one 2 three");
  await speak(page, Array(60).fill("words"));
  await expect.poll(() => box(page).evaluate(b => b.scrollTop)).toBeGreaterThan(0);
  await expect(page.locator("button.expand")).toBeVisible();
});

for (const end of ["send", "hide", "leave"]) {
  test(`CLI-215 ${end} releases capture and ignores late words`, async ({ page }) => {
    await chat(page);
    await start(page);
    await speak(page, ["now"]);
    await expect(box(page)).toHaveValue("now");
    if (end === "send") await box(page).press("Enter");
    if (end === "hide") await page.evaluate(() => {
      Object.defineProperty(document, "hidden", { value: true });
      document.dispatchEvent(new Event("visibilitychange"));
    });
    if (end === "leave") await page.evaluate(() => { history.pushState(null, "", "/dashboard"); dispatchEvent(new PopStateEvent("popstate")); });
    await expect.poll(() => page.evaluate(() => (window as any).fake.tracks)).toBe(0);
    await speak(page, ["late"]);
    if (end !== "leave") await expect(box(page)).not.toHaveValue(/late/);
  });
}

for (const lang of ["en", "fa"]) {
  test(`CLI-215 CLI-116 one microphone, and Send stays with an empty box (${lang})`, async ({ page }) => {
    const sends = await chat(page, lang);
    const send = page.locator("form.compose button[type=submit]");
    await expect(page.locator("form.compose .mic, .recording")).toHaveCount(0);
    await expect(send).toBeVisible();
    for (const text of ["", "  "]) {
      await box(page).fill(text);
      await send.click();
    }
    await box(page).press("Enter");
    expect(sends).toEqual([]);
  });
}

test("CLI-215 CLI-116 with dictation off the bar has no microphone", async ({ page }) => {
  await page.route("**/api/settings", async route => {
    const response = await route.fetch();
    await route.fulfill({ response, json: { ...await response.json(), speech_enabled: false } });
  });
  await page.goto("/@mofidbot");
  await expect(page.locator("form.compose button[type=submit]")).toBeVisible();
  await expect(page.locator("form.compose .mic, form.compose .dictate")).toHaveCount(0);
});

test("CLI-216 CLI-217 stalled progress frees the button and permits retry", async ({ page }) => {
  await chat(page);
  await page.clock.install();
  await page.evaluate(() => { (window as any).fake.stall = true; });
  await button(page).click();
  await expect(page.getByRole("progressbar")).toHaveAttribute("aria-valuenow", "37");
  await page.clock.fastForward(91_000);
  await expect(button(page)).toBeEnabled();
  expect(await page.evaluate(() => (window as any).fake.tracks)).toBe(0);
  await page.evaluate(() => { (window as any).fake.stall = false; });
  await start(page);
});

test("CLI-215 CLI-217 choose the session language without changing the page", async ({ page }) => {
  await chat(page);
  await button(page).click({ button: "right" });
  await page.getByRole("button", { name: "Persian" }).click();
  await start(page);
  expect(await page.evaluate(() => (window as any).fake.lang)).toBe("fa");
  await expect(page.locator("html")).toHaveAttribute("lang", "en");
});

test("CLI-216 the admin can turn off dictation", async ({ page }) => {
  await page.route("**/api/settings", route => route.fulfill({ json: { max_text_length: 4096, speech_enabled: false } }));
  await page.goto("/@mofidbot");
  await expect(box(page)).toBeVisible();
  await expect(button(page)).toHaveCount(0);
});

test("CLI-215 CLI-87 CLI-52 a reply and live text survive the big editor", async ({ page }) => {
  const sends = await chat(page);
  await page.locator('.messages li[data-id="2"]').dispatchEvent("dblclick");
  const reply = page.locator(".reply-bar");
  await expect(reply).toBeVisible();
  await box(page).fill("a\nb\nc\nd");
  await start(page);
  await speak(page, ["hello"], true);
  await page.locator("form.compose button.expand").click();
  const editor = page.locator("dialog.editor textarea");
  await expect(editor).toHaveValue("a\nb\nc\nd hello");
  await speak(page, ["world"]);
  await expect(editor).toHaveValue("a\nb\nc\nd hello world");
  await editor.press("Escape");
  await expect(box(page)).toHaveValue("a\nb\nc\nd hello world");
  await expect(reply).toBeVisible();
  await expect(button(page)).toHaveAttribute("aria-pressed", "true");
  await button(page).click();
  await expect(box(page)).toHaveValue("a\nb\nc\nd hello done");
  expect(sends).toEqual([]);
});

const fake = (page: Page) => page.evaluate(() => {
  const { workers, loads, ends, tracks } = (window as any).fake;
  return { workers, loads, ends, tracks };
});
const open = (page: Page, path: string) => page.evaluate(path => {
  history.pushState(null, "", path);
  dispatchEvent(new PopStateEvent("popstate"));
}, path);
const hide = (page: Page, hidden: boolean) => page.evaluate(hidden => {
  Object.defineProperty(document, "hidden", { value: hidden, configurable: true });
  document.dispatchEvent(new Event("visibilitychange"));
}, hidden);

test("CLI-222 one engine over two chats, hide and show; no old words", async ({ page }) => {
  await chat(page);
  await start(page);
  await speak(page, ["first"]);
  await expect(box(page)).toHaveValue("first");
  await open(page, "/@pcbot");
  await expect(page.locator("header.bot")).toContainText("PC bot");
  await expect.poll(async () => (await fake(page)).tracks).toBe(0);
  await speak(page, ["late"]);
  await expect(box(page)).toHaveValue("");
  await start(page);
  await speak(page, ["second"]);
  await expect(box(page)).toHaveValue("second");
  await hide(page, true);
  await expect.poll(async () => (await fake(page)).tracks).toBe(0);
  await hide(page, false);
  await start(page);
  await speak(page, ["third"]);
  await expect(box(page)).toHaveValue("second third");
  expect(await fake(page)).toEqual({ workers: 1, loads: 1, ends: 0, tracks: 1 });
});

test("CLI-222 the idle time frees the engine, a running session does not count", async ({ page }) => {
  await page.route("**/api/settings", async route => {
    const json = await (await route.fetch()).json();
    await route.fulfill({ json: { ...json, speech_idle_seconds: 5 } });
  });
  await chat(page);
  await page.clock.install();
  await start(page);
  await page.clock.fastForward(8_000);
  expect((await fake(page)).ends).toBe(0);
  await button(page).click();
  await expect(button(page)).toHaveAttribute("aria-pressed", "false");
  await page.clock.fastForward(6_000);
  expect((await fake(page)).ends).toBe(1);
  await start(page);
  expect(await fake(page)).toEqual({ workers: 2, loads: 2, ends: 1, tracks: 1 });
});

test("CLI-222 logout ends the engine", async ({ page }) => {
  await chat(page);
  await start(page);
  await button(page).click();
  await expect(button(page)).toHaveAttribute("aria-pressed", "false");
  await page.locator("header.bot details.menu.user summary").click();
  await page.getByRole("button", { name: "Log out" }).click();
  await expect.poll(async () => (await fake(page)).ends).toBe(1);
});
