// Rule: SEC-04
// The first proof of m406: an SVG with its own <style> shows as a data: picture under the page's real CSP, in Chromium and WebKit.
import { expect, test } from "@playwright/test";

test.use({ serviceWorkers: "block" });

const policy = "default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
const styled = "data:image/svg+xml," + encodeURIComponent(
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><style>.a{fill:#00a050}</style><rect class="a" width="24" height="24" style="stroke:none"/></svg>');

test("SEC-04 the served CSP allows a styled SVG picture from data:, but no script, stylesheet or frame", async ({ page }) => {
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
  expect(response!.headers()["content-security-policy"]).toBe(policy);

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
