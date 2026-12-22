// Rules: CLI-50
// In a real browser: the icon editor opens on the picked picture under a round frame, moves with a drag (the same way in a
// right-to-left page), zooms with the slider, the buttons and the wheel, and zoomed out gives a PNG with a transparent edge.
// Chromium on a computer and WebKit as an iPhone.
import { expect, test, type Page } from "@playwright/test";

async function open(page: Page, dir = "ltr"): Promise<void> {
  await page.goto(`/cropper.html?dir=${dir}`);
  await page.waitForFunction(() => (window as { ready?: boolean }).ready === true);
  await page.click("#choose");
  await expect(page.getByRole("dialog", { name: "Edit icon" })).toBeVisible();
}

const result = (page: Page) => page.evaluate(() => (window as { result?: unknown }).result);
const offset = (page: Page) => page.locator(".crop-stage canvas").evaluate(img => new DOMMatrix(getComputedStyle(img).transform).m41);

for (const dir of ["ltr", "rtl"]) {
  test(`CLI-50 ${dir}: the editor title and actions are reachable in landscape`, async ({ page }) => {
    await page.setViewportSize({ width: 740, height: 360 });
    await open(page, dir);
    const viewer = page.locator(".viewer.crop");
    await viewer.evaluate(node => { node.scrollTop = 0; });
    await expect(viewer.locator("h2")).toBeInViewport({ ratio: 1 });
    await viewer.evaluate(node => { node.scrollTop = node.scrollHeight; });
    await expect(viewer.locator(".crop-actions")).toBeInViewport({ ratio: 1 });
  });

  test(`CLI-50 ${dir}: the frame fits the screen, a drag moves the picture with the pointer`, async ({ page }) => {
    await open(page, dir);
    const stage = (await page.locator(".crop-stage").boundingBox())!;
    const screen = page.viewportSize()!;
    expect(stage.width).toBeCloseTo(stage.height, 0);
    expect(stage.x).toBeGreaterThanOrEqual(0);
    expect(stage.x + stage.width).toBeLessThanOrEqual(screen.width);
    await expect(page.getByRole("button", { name: "Set icon" })).toBeInViewport();

    // Zoomed in, a drag to the right moves the picture to the right, also in a right-to-left page.
    await page.getByRole("button", { name: "Zoom in" }).click();
    await page.getByRole("button", { name: "Zoom in" }).click();
    const before = await offset(page);
    const middle = { x: stage.x + stage.width / 2, y: stage.y + stage.height / 2 };
    await page.mouse.move(middle.x, middle.y);
    await page.mouse.down();
    await page.mouse.move(middle.x + 30, middle.y, { steps: 3 });
    await page.mouse.up();
    expect(await offset(page)).toBeGreaterThan(before);

    await page.getByRole("button", { name: "Set icon" }).click();
    await expect(page.locator(".viewer")).toHaveCount(0);
    await expect.poll(() => result(page)).toMatchObject({ width: 512, height: 512, corner: 255 });
  });
}

test("CLI-50 zoomed all the way out, the icon is a PNG with a transparent edge", async ({ page }) => {
  await open(page);
  const slider = page.getByRole("slider", { name: "Zoom" });
  await slider.evaluate((input: HTMLInputElement) => {
    input.value = input.min;
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });
  const width = await page.locator(".crop-stage canvas").evaluate(img => img.getBoundingClientRect().width);
  const side = await page.locator(".crop-stage").evaluate(stage => stage.clientWidth);
  expect(width).toBeCloseTo(side / 2, 0);
  await page.getByRole("button", { name: "Set icon" }).click();
  await expect.poll(() => result(page)).toMatchObject({ type: "image/png", width: 512, height: 512, corner: 0, middle: 255 });
});

test("CLI-50 the wheel zooms; Cancel and Esc give no icon", async ({ page, isMobile }) => {
  await open(page);
  const slider = page.getByRole("slider", { name: "Zoom" });
  if (!isMobile) {
    const before = Number(await slider.inputValue());
    await page.locator(".crop-stage").hover();
    await page.mouse.wheel(0, -200);
    await expect.poll(async () => Number(await slider.inputValue())).toBeGreaterThan(before);
  }
  await page.getByRole("button", { name: "Cancel" }).click();
  await expect(page.locator(".viewer")).toHaveCount(0);
  expect(await result(page)).toBeNull();

  await page.click("#choose");
  await expect(page.getByRole("dialog", { name: "Edit icon" })).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(page.locator(".viewer")).toHaveCount(0);
  expect(await result(page)).toBeNull();
});
