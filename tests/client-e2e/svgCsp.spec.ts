// Rule: SEC-04
// The first proof of m406: an SVG with its own <style> shows as a data: picture under the page's real CSP, in Chromium and WebKit.
import { expect, test } from "@playwright/test";

test.use({ serviceWorkers: "block" });

const proposed = "default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
const styled = "data:image/svg+xml," + encodeURIComponent(
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><style>.a{fill:#00a050}</style><rect class="a" width="24" height="24" style="stroke:none"/></svg>');

for (const real of [true, false]) {
  test(`SEC-04 an SVG with a style shows from data:, and no script, style or frame does (${real ? "served" : "proposed"})`, async ({ page }) => {
    if (!real) await page.route("**/@mofidbot", async route => {
      const response = await route.fetch();
      await route.fulfill({ response, headers: { ...response.headers(), "content-security-policy": proposed } });
    });
    const response = await page.goto("/@mofidbot");
    const colour = await page.evaluate(async address => {
      const image = new Image();
      const shown = new Promise(resolve => { image.onload = () => resolve(true); image.onerror = () => resolve(false); });
      image.src = address;
      if (!await shown) return "refused";
      const canvas = document.createElement("canvas");
      canvas.width = canvas.height = 24;
      const context = canvas.getContext("2d")!;
      context.drawImage(image, 0, 0, 24, 24);
      return [...context.getImageData(12, 12, 1, 1).data].join();
    }, styled);
    expect(colour).toBe("0,160,80,255");
    expect(response!.headers()["content-security-policy"]).toBe(proposed);

    const refused = await page.evaluate(async () => {
      const add = async (tag: string, props: Record<string, string>) => {
        const stopped = new Promise<string>(resolve => {
          document.addEventListener("securitypolicyviolation", () => resolve(tag), { once: true });
          setTimeout(() => resolve(`${tag} loaded`), 3000);
        });
        document.head.append(Object.assign(document.createElement(tag), props));
        return stopped;
      };
      return [await add("script", { src: "data:text/javascript,window.ran=1" }),
        await add("link", { rel: "stylesheet", href: "data:text/css,body{display:none}" }),
        await add("iframe", { src: "data:text/html,hi" }),
        await add("img", { src: "https://example.test/x.png" })];
    });
    expect(refused).toEqual(["script", "link", "iframe", "img"]);
    expect(await page.evaluate(() => "ran" in window)).toBe(false);
  });
}

test("SEC-04 reading an SVG apart from the page breaks no rule of the page", async ({ page }) => {
  await page.goto("/@mofidbot");
  const reports = await page.evaluate(async address => {
    const seen: string[] = [];
    document.addEventListener("securitypolicyviolation", event => seen.push(event.effectiveDirective));
    const root = new DOMParser().parseFromString(decodeURIComponent(address.slice(19)), "image/svg+xml").documentElement;
    const sheet = new CSSStyleSheet();
    sheet.replaceSync(root.querySelector("style")!.textContent!);
    new XMLSerializer().serializeToString(root);
    await new Promise(resolve => setTimeout(resolve, 500));
    return [...seen, sheet.cssRules.length];
  }, styled);
  expect(reports).toEqual([1]);
});
