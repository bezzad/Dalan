// Temporary probe (m360): removed before the merge. How often does a Network name leave its icon, and at which width?
import { expect, test } from "@playwright/test";

const FIXED = `.net-list > .net-row { grid-template-columns: var(--console-size-32) minmax(0, 1fr) auto; }
.net-row .net-kind-icon { grid-column: 1; grid-row: 1; } .net-row .set-label { grid-row: 1; }
@media (max-width: 40em) { .net-list > .net-row { grid-template-columns: var(--console-size-32) minmax(0, 1fr); } }`;

for (const css of ["now", "fixed"]) for (let n = 0; n < 160; n++) {
  const lang = n % 2 ? "fa" : "en", theme = n % 4 < 2 ? "light" : "dark";
  test(`probe ${css} ${n} ${lang} ${theme}`, async ({ page }) => {
    await page.addInitScript(([l, th]) => { localStorage.setItem("dalan.lang", l); localStorage.setItem("dalan.theme", th); }, [lang, theme]);
    const profiles = [{ id: "a", name: "Home", type: "ssh" }, { id: "b", name: "Office".repeat(6), type: "v2ray", kind: "shadowsocks" }];
    await page.route("**/api/network", route => route.fulfill({ json: {
      mode: "ssh", state: "green", active: "a", profiles, version: "1", max: 0, pings: { a: { state: "ok", ms: 120, tone: "good" } }
    } }));
    await page.goto("/console/#settings/network");
    const rows = page.locator("#network-list .net-row");
    await expect(rows).toHaveCount(2);
    await expect(page.locator("#network-new")).toBeEnabled();
    if (css === "fixed") await page.addStyleTag({ content: FIXED });
    const measure = () => rows.evaluateAll(items => items.map(row => {
      const r = (s: string) => { const b = row.querySelector(s)!.getBoundingClientRect(); return [b.left, b.right, b.top, b.bottom].map(v => Math.round(v * 10) / 10); };
      const icon = r(".net-kind-icon"), name = r(".dev-name bdi"), rtl = document.dir === "rtl";
      return { beside: rtl ? icon[0] - name[1] : name[0] - icon[1], dir: document.dir, inner: innerWidth, narrow: matchMedia("(max-width: 40em)").matches,
        columns: getComputedStyle(row).gridTemplateColumns, gap: getComputedStyle(row).columnGap, icon, name, label: r(".set-label"), dev: r(".dev-name"), ping: r(".net-ping-one"), row: [row.getBoundingClientRect().left, row.getBoundingClientRect().right] };
    }));
    for (const [width, height] of [[320, 740], [390, 844], [740, 360], [1280, 900]]) {
      await page.setViewportSize({ width, height });
      const first = await measure();
      if (first.every(e => Math.abs(e.beside - 8) <= 1)) continue;
      await page.waitForTimeout(300);
      console.log(`PROBE ${css} ${n} ${width} first=${JSON.stringify(first)} later=${JSON.stringify((await measure()).map(e => [e.beside, e.columns]))}`);
    }
  });
}
