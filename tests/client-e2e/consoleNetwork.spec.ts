// Rules: CON-338, CON-339, CON-340, CON-341
import { expect, test } from "@playwright/test";

for (const lang of ["fa", "en"]) for (const theme of ["dark", "light"]) {
  test(`CON-338 Network controls and consent fit ${lang} ${theme}`, async ({ page }) => {
    const calls: string[] = [];
    await page.setViewportSize({ width: 320, height: 740 });
    await page.addInitScript(([l, th]) => {
      localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", th);
    }, [lang, theme]);
    await page.route("**/api/network", route => {
      const action = route.request().postDataJSON()?.action;
      if (action) calls.push(action);
      if (action === "install") return route.fulfill({ json: { pending: "job" } });
      return route.fulfill({ json: action === "host" ? { id: "a", fingerprint: "SHA256:" + "a".repeat(43) }
        : action === "login" ? { id: "b", os: "debian", port: 443 }
        : { state: "orange", mode: "system", version: calls.includes("install") ? "1.14.10" : "" } });
    });
    await page.goto("/console/#settings/network");
    const mode = page.locator("#network-mode");
    await expect(mode).toHaveValue("system");
    await expect(page.locator("#network-indicator")).toBeVisible();
    await mode.selectOption("v2ray");
    await expect(page.locator("#network-scan")).toBeVisible();
    await page.evaluate(() => {
      const win = window as any;
      win.BarcodeDetector = class { async detect() { return [{ rawValue: "example" }]; } };
      const stream = new MediaStream();
      Object.defineProperty(stream, "getTracks", { value: () => [{ stop() { win.cameraStopped = true; } }] });
      Object.defineProperty(navigator, "mediaDevices", { value: { getUserMedia: async () => stream } });
      HTMLMediaElement.prototype.play = async () => {};
    });
    await page.locator("#network-scan").click();
    await expect(page.locator("#card-network textarea")).toHaveValue("example");
    await expect.poll(() => page.evaluate(() => (window as any).cameraStopped)).toBe(true);
    expect(calls).toEqual([]);
    await page.locator("#network-install").click();
    await expect.poll(() => calls.length).toBe(2);
    await expect(page.locator("#network-install")).toBeEnabled();
    await mode.selectOption("ssh");
    await page.locator("#network-address").fill("root@example.org");
    await page.locator("#network-apply").click();
    const dialog = page.locator("dialog[open]");
    await dialog.locator("input[type=password]").fill("example");
    await dialog.locator(".primary").click();
    await expect(dialog.locator("input")).toHaveCount(0);
    await expect(dialog).toContainText("Reality");
    expect(calls).toEqual(["install", "progress", "host", "login"]);
    await page.keyboard.press("Escape");
    await expect.poll(() => calls.at(-1)).toBe("cancel");
    for (const [width, height] of [[320, 740], [740, 360], [1280, 800]]) {
      await page.setViewportSize({ width, height });
      await expect(mode).toBeVisible();
      expect(await page.locator("#card-network").evaluate(e => e.scrollWidth <= e.clientWidth + 1)).toBe(true);
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    }
  });
}
