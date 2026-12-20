// Rules: CON-338, CON-339, CON-340, CON-341, CON-345, CON-346, CON-347
import { expect, test } from "@playwright/test";

for (const lang of ["fa", "en"]) for (const theme of ["dark", "light"]) {
  test(`CON-345 Network connections, key-first SSH and clear reasons fit ${lang} ${theme}`, async ({ page }) => {
    const calls: string[] = [];
    const sent: any[] = [];
    let profiles = [{ id: "a", name: "Office", type: "v2ray" }, { id: "b", name: "Home VPS", type: "ssh" }];
    let active = "a", version = "", tries = 0;
    await page.setViewportSize({ width: 320, height: 740 });
    await page.addInitScript(([l, th]) => {
      localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", th);
    }, [lang, theme]);
    await page.route("**/api/network", route => {
      const body = route.request().postDataJSON();
      const action = body?.action;
      if (action) { calls.push(action); sent.push(body); }
      const status = () => ({ state: active ? "green" : "off", mode: profiles.find(p => p.id === active)?.type || "off",
        version, active, profiles, max: 10 });
      if (action === "install") return route.fulfill({ json: { pending: "job" } });
      if (action === "progress") { version = "1.14.10"; return route.fulfill({ json: status() }); }
      if (action === "host") return route.fulfill({ json: { id: "h", fingerprint: "SHA256:" + "a".repeat(43) } });
      if (action === "login") {
        tries++;
        // CON-346: the key first (no password), then a wrong password, then the right one
        if (tries === 1) return route.fulfill({ status: 400, json: { error: "net_key" } });
        if (tries === 2) return route.fulfill({ status: 400, json: { error: "net_password" } });
        return route.fulfill({ json: { id: "p", os: "debian", port: 443, sni: "www.microsoft.com", auth: "password" } });
      }
      if (action === "use") active = body.id;
      if (action === "delete") { profiles = profiles.filter(p => p.id !== body.id); if (active === body.id) active = ""; }
      if (action === "save" && !body.id) { profiles = [...profiles, { id: "c", name: body.name, type: body.type }]; active = "c"; }
      return route.fulfill({ json: status() });
    });
    await page.goto("/console/#settings/network");
    const rows = page.locator("#network-list li");
    await expect(rows).toHaveCount(2);
    await expect(rows.first()).toContainText("Office");
    await expect(rows.first().locator(".status-pill")).toHaveClass(/ok/);
    await expect(page.locator("#network-indicator")).toBeVisible();
    // Use moves the route; every action ends in a toast
    await rows.nth(1).locator("[data-act=use]").click();
    await expect.poll(() => sent.at(-1)).toEqual({ action: "use", id: "b" });
    await expect(page.locator(".toast.ok").last()).toBeVisible();
    // sing-box only by the owner's own button
    expect(calls).toEqual(["use"]);
    await page.locator("#network-install").click();
    await expect.poll(() => calls.includes("progress")).toBe(true);
    // New V2Ray with a QR scan
    await page.locator("#network-new").click();
    let dialog = page.locator("dialog[open]");
    await dialog.locator("#network-name").fill("Phone");
    await page.evaluate(() => {
      const win = window as any;
      win.BarcodeDetector = class { async detect() { return [{ rawValue: "trojan://x@example.org:443" }]; } };
      const stream = new MediaStream();
      Object.defineProperty(stream, "getTracks", { value: () => [{ stop() { win.cameraStopped = true; } }] });
      Object.defineProperty(navigator, "mediaDevices", { value: { getUserMedia: async () => stream } });
      HTMLMediaElement.prototype.play = async () => {};
    });
    await dialog.locator("#network-scan").click();
    await expect(dialog.locator("#network-link")).toHaveValue("trojan://x@example.org:443");
    await expect.poll(() => page.evaluate(() => (window as any).cameraStopped)).toBe(true);
    await dialog.locator(".actions .primary").click();
    await expect.poll(() => sent.at(-1)).toMatchObject({ action: "save", id: "", name: "Phone", type: "v2ray", profile: "trojan://x@example.org:443" });
    await expect(rows).toHaveCount(3);
    // New SSH: fingerprint, key first, then the password with each reason in words
    await page.locator("#network-new").click();
    dialog = page.locator("dialog[open]");
    await dialog.locator("#network-type").selectOption("ssh");
    await dialog.locator("#network-address").fill("root@203.0.113.7");
    await dialog.locator(".actions .primary").click();
    dialog = page.locator("dialog[open]");
    await expect(dialog).toContainText("SHA256:");
    await expect(dialog.locator("input")).toHaveCount(0);
    await dialog.locator(".actions .primary").click();
    await expect.poll(() => sent.filter(b => b.action === "login")).toEqual([{ action: "login", id: "h" }]);
    dialog = page.locator("dialog[open]");
    await expect(dialog.locator(".note.bad")).not.toBeEmpty();
    await dialog.locator("#network-password").fill("wrong");
    await dialog.locator(".actions .primary").click();
    await expect(page.locator(".toast.error").last()).toBeVisible();
    dialog = page.locator("dialog[open]");
    await dialog.locator("#network-password").fill("right");
    await dialog.locator(".actions .primary").click();
    dialog = page.locator("dialog[open]");
    await expect(dialog).toContainText("Reality");
    await expect(dialog.locator("input")).toHaveCount(0);
    for (const [width, height] of [[320, 740], [740, 360]]) {
      await page.setViewportSize({ width, height });
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    }
    await page.keyboard.press("Escape");
    await expect.poll(() => calls.at(-1)).toBe("cancel");
    expect(calls).not.toContain("confirm");
    // Delete asks first in Dalan's own box
    await rows.nth(0).locator(".net-delete").click();
    dialog = page.locator("dialog[open]");
    await expect(dialog).toContainText("Office");
    await dialog.locator(".actions .danger").click();
    await expect.poll(() => sent.at(-1)).toEqual({ action: "delete", id: "a" });
    await expect(rows).toHaveCount(2);
    for (const [width, height] of [[320, 740], [740, 360], [1280, 800]]) {
      await page.setViewportSize({ width, height });
      await expect(page.locator("#network-new")).toBeVisible();
      expect(await page.locator("#card-network").evaluate(e => e.scrollWidth <= e.clientWidth + 1)).toBe(true);
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    }
  });
}
