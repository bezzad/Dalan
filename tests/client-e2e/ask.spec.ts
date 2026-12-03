// Rules: CLI-143
// In a real browser: deleting a key asks in Dalan's own box, never in the browser's "… says" box. Cancel and Esc send
// nothing; the red Delete in the box sends the delete.
import { expect, test } from "@playwright/test";

for (const lang of ["en", "fa"] as const) {
  test(`CLI-143 a delete asks in Dalan's own box (${lang})`, async ({ page }) => {
    const native: string[] = [];
    page.on("dialog", dialog => { native.push(dialog.message()); void dialog.dismiss(); });
    const deletes: string[] = [];
    page.on("request", request => { if (request.method() === "DELETE") deletes.push(request.url()); });
    await page.addInitScript(value => localStorage.setItem("dalan.lang", value), lang);
    await page.context().addCookies([{ name: "full", value: "1", url: "http://localhost:4173" }]);
    await page.goto("/dashboard/keys");

    const remove = page.locator("button.small", { hasText: lang === "en" ? "Delete" : "حذف" }).first();
    const box = page.locator("dialog.modal.ask");
    await remove.click();
    await expect(box).toBeVisible();
    await expect(box.locator("p")).toHaveText(lang === "en" ? /stops working at once/ : /بلافاصله/);
    // Cancel has the focus, so a stray Enter never deletes.
    await expect(box.locator("button", { hasText: lang === "en" ? "Cancel" : "لغو" })).toBeFocused();
    await box.locator("button", { hasText: lang === "en" ? "Cancel" : "لغو" }).click();
    await expect(box).toHaveCount(0);

    await remove.click();
    await expect(box).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(box).toHaveCount(0);
    expect(deletes).toEqual([]);

    await remove.click();
    await box.locator("button.danger").click();
    await expect(box).toHaveCount(0);
    await expect.poll(() => deletes.length).toBe(1);
    expect(deletes[0]).toMatch(/\/api\/account\/keys\/1$/);
    expect(native).toEqual([]);
  });
}
