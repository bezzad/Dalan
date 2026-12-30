import type { Page } from "@playwright/test";

export const ownerPath = "/dashboard/bots/mofidbot";
export const iconsPath = "/api/builder/bots/4/button-icons";

// Draw synthetic transparent PNGs in the browser, as returned by the converter.
export async function samples(page: Page) {
  const icons = await page.evaluate(() => ["star", "logo", "verified-user-account-status-bot"].map((name, i) => {
    const canvas = document.createElement("canvas");
    canvas.width = canvas.height = 96;
    const c = canvas.getContext("2d")!;
    c.fillStyle = "#148961";
    if (i === 0) c.fill(new Path2D("M48 1L62 32L95 36L70 60L77 94L48 77L19 94L26 60L1 36L34 32Z"));
    if (i === 1) {
      c.beginPath();
      c.arc(36, 55, 34, 0, Math.PI * 2);
      c.fill();
      c.fillStyle = "#e9a23b";
      c.beginPath();
      c.arc(66, 30, 25, 0, Math.PI * 2);
      c.fill();
    }
    if (i === 2) c.fill(new Path2D("M0 50L13 37L37 60L82 14L96 28L37 88Z"));
    return { name, tint: i !== 1, url: "/button-icons/4/" + String(i).repeat(22) + ".png", data: canvas.toDataURL().split(",")[1] };
  }));
  for (const { url, data } of icons) {
    await page.route("**" + url, route => route.fulfill({ contentType: "image/png", body: Buffer.from(data, "base64") }));
  }
  await page.route("**" + iconsPath, route => route.fulfill({ json: { version: 1, max: 50, max_kb: 50,
    icons: icons.map(({ name, tint, url }) => ({ name, tint, url })) } }));
  return Buffer.from(icons[1].data, "base64");
}
