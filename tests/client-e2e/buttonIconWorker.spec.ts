// CLI-231: exercise the installed service worker and real Cache Storage as well as the isolated worker tests.
import { expect, test } from "@playwright/test";
import { star } from "./buttonIcons-fixture";

test("CLI-231 one PNG download for 30 uses, then read the same bytes offline", async ({ page, context }) => {
  const png = await (await page.request.get("/icons/icon-192.png")).body();
  let requests = 0;
  await context.route("**" + star.url, r => {
    requests++;
    return r.fulfill({ contentType: "image/png", body: png });
  });
  await page.goto("/@mofidbot");
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  const sizes = (count: number) => page.evaluate(({ url, count }) => Promise.all(Array.from({ length: count },
    async () => (await (await fetch(url)).blob()).size)), { url: star.url, count });
  expect(await sizes(30)).toEqual(Array(30).fill(png.length));
  expect(requests).toEqual(1);
  await context.setOffline(true);
  expect(await sizes(1)).toEqual([png.length]);
  expect(requests).toEqual(1);
});
