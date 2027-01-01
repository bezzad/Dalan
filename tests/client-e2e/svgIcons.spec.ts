// Rules: SEC-20, SEC-21, CLI-229, CLI-230, CLI-232, CLI-233, CLI-234, CLI-235, CLI-236
// The chat draws the SVG a bot sends with its message. Chromium and WebKit (playwright.config.ts).
import { createServer, type Server } from "node:http";
import type { AddressInfo } from "node:net";
import { expect, test, type Page } from "@playwright/test";
import { ChatServer } from "./chat-fixture";
import { area, count, difference, file, green, iconServer, key, openIcons, pixels, sampleIcons, sampleServer, setIcons, svg, textColour, written } from "./svgIcons-fixture";

test.use({ serviceWorkers: "block" });

const greenRgb = [0, 160, 80], red = [255, 0, 0], black = [0, 0, 0];
const warnings = (page: Page) => {
  const lines: string[] = [];
  page.on("console", line => { if (line.type() === "warning" || line.type() === "error") lines.push(line.text()); });
  return lines;
};
const shown = (page: Page, number: number) => expect(page.locator(".messages .button-icon")).toHaveCount(number);

// WebKit reports style-src-attr even for a detached SVG with a style attribute.
// Exercise the chat's actual reader, with the same policy as the standalone picture test.
test("SEC-04 CLI-232 a chat icon with both kinds of style causes no CSP violation", async ({ page }) => {
  // Observe a live edit after startup. Read pixels directly, so screenshot tooling
  // cannot inject its own style sheet while CSP violations are being collected.
  const server = iconServer({ styled: svg('<rect width="24" height="24" fill="red"/>') });
  await openIcons(page, server);
  await shown(page, 1);
  await page.evaluate(() => {
    const reports: string[] = (window as any).iconReports = [];
    document.addEventListener("securitypolicyviolation", event => reports.push(
      event.effectiveDirective + " " + event.sourceFile + " " + event.lineNumber));
  });
  const art = svg('<style>.a{fill:#00a050}</style><rect class="a" width="24" height="24" style="stroke:none"/>');
  server.messages[4] = { ...server.messages[4]!, icons: { styled: art }, version: 50 };
  server.live(server.messages[4]);
  const button = key(page, "styled");
  await expect.poll(() => written(button)).toContain("<style>");
  const greenPixels = await button.locator("img").evaluate(async (image: HTMLImageElement) => {
    await image.decode();
    const canvas = document.createElement("canvas");
    canvas.width = canvas.height = 20;
    const context = canvas.getContext("2d")!;
    context.drawImage(image, 0, 0, 20, 20);
    const { data } = context.getImageData(0, 0, 20, 20);
    let count = 0;
    for (let i = 0; i < data.length; i += 4)
      if (data[i] === 0 && data[i + 1] === 160 && data[i + 2] === 80 && data[i + 3] === 255) count++;
    await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    return count;
  });
  expect(greenPixels).toBeGreaterThan(300);
  expect(await page.evaluate(() => (window as any).iconReports)).toEqual([]);
});

test.describe("any usual file", () => {
  const sets = ["lucide-refresh-cw", "tabler-star", "bootstrap-heart-fill", "material-search", "heroicons-bell", "simple-github"];

  test("CLI-232 CLI-233 unchanged files of six icon sets show in the text's colour, in both themes", async ({ page }) => {
    await openIcons(page, iconServer(Object.fromEntries(sets.map(name => [name, file(name)]))));
    await shown(page, sets.length);
    for (const theme of ["light", "dark"]) {
      await page.evaluate(theme => { document.documentElement.dataset.theme = theme; }, theme);
      for (const name of sets) {
        const colour = await textColour(key(page, name));
        await expect.poll(async () => count(await pixels(page, key(page, name).locator(".button-icon")), colour), `${name} ${theme}`).toBeGreaterThan(8);
      }
    }
  });

  test("CLI-232 files of editors look like the file itself, at 20 and at 200 pixels", async ({ page }) => {
    const files: Record<string, string> = Object.fromEntries(["editor-figma", "editor-figma-shadow", "editor-illustrator", "editor-inkscape", "editor-gradient"].map(name => [name, file(name)]));
    files["no viewBox"] = file("editor-inkscape").replace(/viewBox="[^"]*"/, "").replaceAll("3.175", "12").replaceAll("6.35", "24");
    files.symbols = svg('<symbol id="s" viewBox="0 0 8 8"><circle cx="4" cy="4" r="4"/></symbol><use href="#s" width="12" height="12" fill="#d9480f"/><use href="#s" x="12" y="12" width="12" height="12" fill="#0b7a61"/>');
    files.pattern = svg('<pattern id="p" width="6" height="6" patternUnits="userSpaceOnUse"><path fill="#e9a23b" d="M0 0h3v6H0z"/></pattern><rect width="24" height="24" fill="url(#p)"/>');
    files.text = svg('<text x="12" y="17" font-size="14" text-anchor="middle" font-family="sans-serif" fill="#0b7a61">سلام</text>');
    files.styles = svg("<style>/* a */ .a, #b > path { fill: #d9480f } @media (min-width: 1px) { .c { fill: #0b7a61; opacity: .5 } }</style>" +
      '<path class="a" d="M0 0h8v24H0z"/><g id="b"><path d="M8 0h8v24H8z"/></g><path class="c" style="stroke: #000; stroke-width: 2" d="M16 0h8v24h-8z"/>');
    await openIcons(page, iconServer(files));
    await shown(page, Object.keys(files).length);
    for (const [name, text] of Object.entries(files)) {
      const clean = await written(key(page, name));
      for (const size of [20, 200]) expect(await difference(page, clean, text, size), `${name} at ${size}`).toBeLessThan(0.01);
    }
  });

  test("CLI-232 written by hand: no xmlns, no viewBox, a prefix, an embedded picture", async ({ page }) => {
    const png = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkWNDwHwAEgAJ/l8pJkgAAAABJRU5ErkJggg==";
    await openIcons(page, iconServer({
      owner: '<svg viewBox="0 0 24 24"><path d="M4 12h16"/></svg>',
      stroke: '\uFEFF \n<svg viewBox="0 0 24 24"><path stroke="currentColor" stroke-width="6" d="M4 12h16"/></svg>',
      wide: `<svg width="48px" height="24px" xmlns="http://www.w3.org/2000/svg"><rect width="48" height="24" fill="#00a050"/></svg>`,
      xlink: `<svg viewBox="0 0 24 24"><defs><path id="p" d="M0 0h24v24H0z"/></defs><use xlink:href="#p" fill="#00a050"/></svg>`,
      prefix: `<s:svg xmlns:s="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><s:rect width="24" height="24" fill="#00a050"/></s:svg>`,
      picture: `<svg viewBox="0 0 24 24"><image width="24" height="24" href="${png}"/></svg>`,
    }));
    await shown(page, 6);
    const see = (name: string) => pixels(page, key(page, name).locator(".button-icon"));
    expect(count(await see("stroke"), await textColour(key(page, "stroke")))).toBeGreaterThan(20);
    for (const name of ["xlink", "prefix"]) expect(count(await see(name), greenRgb), name).toBeGreaterThan(300);
    const wide = area(await see("wide"), greenRgb);
    // A subpixel position can blend a border pixel into the background in WebKit.
    expect(Math.abs(wide.width - 20)).toBeLessThanOrEqual(1);
    expect(Math.abs(wide.height - 10)).toBeLessThanOrEqual(1);
    expect(await written(key(page, "wide"))).toContain('viewBox="0 0 48 24"');
    expect(await written(key(page, "picture"))).toContain("data:image/png");
  });
});

test.describe("colours", () => {
  const icons = {
    current: svg('<path fill="currentColor" d="M0 0h24v24H0z"/>'),
    logo: svg('<path fill="#EA4335" d="M0 0h12v12H0z"/><path fill="#4285F4" d="M12 0h12v12H12z"/><path d="M0 12h12v12H0z"/><path fill="black" d="M12 12h12v12H12z"/>'),
    none: svg('<path fill="none" d="M0 0h24v24H0z"/><path d="M0 0h24v24H0z"/>'),
    two: svg('<path fill="none" stroke="currentColor" stroke-width="8" d="M0 6h24"/><circle cx="12" cy="18" r="6" fill="#f00"/>'),
    mask: svg('<mask id="m"><path fill="#fff" d="M0 0h24v24H0z"/><path d="M0 0h12v24H0z"/></mask><g mask="url(#m)"><path d="M0 0h24v24H0z"/></g>'),
  };

  test("CLI-233 currentColor follows the theme and forced colours with no request, a logo stays as it is", async ({ page, browserName }) => {
    await openIcons(page, iconServer(icons));
    await shown(page, 5);
    const requests: string[] = [];
    page.on("request", request => { if (!request.url().startsWith("data:")) requests.push(request.url()); });
    const button = await key(page, "current").elementHandle();
    const check = async (look: string) => {
      const text = await textColour(key(page, "current"));
      const see = (name: string) => pixels(page, key(page, name).locator(".button-icon"));
      await expect.poll(async () => count(await see("current"), text), look).toBeGreaterThan(300);
      expect(count(await see("none"), text), look).toBeGreaterThan(300);
      const two = await see("two");
      expect(count(two, text), look).toBeGreaterThan(60);
      expect(count(two, red), look).toBeGreaterThan(40);
      const logo = await see("logo");
      for (const rgb of [[234, 67, 53], [66, 133, 244]]) expect(count(logo, rgb), look).toBeGreaterThan(60);
      expect(count(logo, black), look).toBeGreaterThan(160);
      const mask = area(await see("mask"), text);
      expect(Math.abs(mask.width - 10), look).toBeLessThanOrEqual(1);
      expect(Math.abs(mask.height - 20), look).toBeLessThanOrEqual(1);
      return text.join();
    };
    const light = await check("light");
    await page.evaluate(() => { document.documentElement.dataset.theme = "dark"; });
    const dark = await check("dark");
    expect(dark).not.toBe(light);
    if (browserName === "chromium") { // WebKit has no forced colours to turn on here.
      await page.emulateMedia({ forcedColors: "active" });
      await check("forced");
    }
    expect(await button!.evaluate(node => node.isConnected)).toBe(true);
    expect(requests).toEqual([]);
  });

  test("CLI-229 an icon has the text colour of every style, and hover, focus and waiting keep it", async ({ page }) => {
    const server = new ChatServer("en");
    setIcons(server, icons, [[{ text: "plain", icon: "current" }, { text: "success", icon: "current", style: "success" }],
      [{ text: "danger", icon: "current", style: "danger" }, { text: "primary", icon: "current", style: "primary" }]]);
    await page.route("**/api/bots/4/callbacks", route => route.fulfill({ json: { id: "cb" } }));
    await openIcons(page, server, "en", "dark");
    await shown(page, 4);
    for (const name of ["plain", "success", "danger", "primary"]) {
      const button = key(page, name), text = await textColour(button);
      await expect.poll(async () => count(await pixels(page, button.locator(".button-icon")), text), name).toBeGreaterThan(300);
      await button.hover();
      await button.focus();
      expect(await textColour(button), name).toEqual(text);
    }
    const plain = await textColour(key(page, "plain"));
    await key(page, "plain").click();
    await expect(page.locator(".inline .waiting")).toBeVisible();
    expect(await textColour(page.locator(".inline .waiting"))).toEqual(plain);
  });
});

test.describe("on the buttons", () => {
  test("CLI-229 CLI-230 both keyboards use their own message's drawing, and an icon alone keeps its name", async ({ page }) => {
    const server = new ChatServer("en");
    setIcons(server, { r: svg(green) }, [[{ text: "Inline", icon: "r" }]], [[{ text: "Reply", icon: "r", icon_only: true }, { text: "Plain" }]],
      { r: svg('<path fill="#f00" d="M0 0h24v24H0z"/>') });
    await openIcons(page, server);
    const reply = page.locator(".keys").getByRole("button", { name: "Reply", exact: true });
    await expect(reply.locator("img.button-icon.alone")).toBeVisible();
    await expect(reply).toHaveAttribute("title", "Reply");
    expect(await reply.innerText()).toBe("");
    expect(count(await pixels(page, reply.locator("img")), red)).toBeGreaterThan(400);
    expect(count(await pixels(page, key(page, "Inline").locator("img")), greenRgb)).toBeGreaterThan(300);
    await expect(key(page, "Inline").locator("img")).toHaveAttribute("aria-hidden", "true");
    const sent = page.waitForRequest(r => r.method() === "POST" && r.url().endsWith("/4/messages"));
    await reply.press("Enter");
    expect((await sent).postDataJSON()).toEqual({ text: "Reply" });
  });

  test("CLI-229 a live edit brings another SVG, then no icon, and the button keeps the focus", async ({ page }) => {
    const server = iconServer({ r: svg(green) }, { text: "Refresh" });
    await openIcons(page, server);
    const button = key(page, "Refresh");
    await expect(button.locator("img")).toBeVisible();
    const original = await written(button);
    await button.focus();
    const edit = (change: object) => {
      server.messages[4] = { ...server.messages[4]!, ...change, version: server.messages[4]!.version + 10 };
      server.live(server.messages[4]);
    };
    edit({ icons: { r: svg('<path fill="#f00" d="M0 0h24v24H0z"/>') } });
    // The edit replaces the old image. A stream reconnect can also redraw the row during capture.
    await expect.poll(() => written(button)).not.toBe(original);
    await expect(async () => {
      expect(count(await pixels(page, button.locator("img")), red)).toBeGreaterThan(300);
    }).toPass({ timeout: 5000 });
    await expect(button).toBeFocused();
    edit({ icons: undefined, inline_keyboard: [[{ text: "Refresh", callback_data: "r" }]] });
    await expect(page.locator(".messages .button-icon")).toHaveCount(0);
    await expect(button).toHaveText("Refresh");
    await expect(button).toBeFocused();
  });

  test("CLI-229 a wide and a tall SVG are whole, in their own shape, in the middle", async ({ page }) => {
    await openIcons(page, iconServer({ wide: svg('<rect width="72" height="24" fill="#00a050"/>', 'viewBox="0 0 72 24"'),
      tall: svg('<rect width="24" height="72" fill="#00a050"/>', 'viewBox="0 0 24 72"') }));
    await shown(page, 2);
    for (const name of ["wide", "tall"]) {
      const image = key(page, name).locator("img");
      // Check exact CSS dimensions separately. Screenshots round fractional edges outwards.
      const box = (await image.boundingBox())!;
      expect([box.width, box.height]).toEqual([20, 20]);
      const ink = area(await pixels(page, image), greenRgb);
      const [long, short] = name === "wide" ? [ink.width, ink.height] : [ink.height, ink.width];
      expect(Math.abs(long - 20)).toBeLessThanOrEqual(1);
      expect(Math.abs(short - 20 / 3)).toBeLessThanOrEqual(1.5);
    }
  });

  test("CLI-229 rows of five, four and three keep one size at 320 and 1280 pixels", async ({ page }) => {
    const server = new ChatServer("en");
    const rows = [5, 4, 3].map(n => Array.from({ length: n }, (_, i) => ({ text: `${n}${i}`, ...(i % 2 ? {} : { icon: "r", icon_only: i === 0 }) })));
    setIcons(server, { r: file("lucide-refresh-cw") }, rows, rows);
    await openIcons(page, server);
    await expect(page.locator(".button-icon")).toHaveCount(14);
    for (const width of [320, 1280]) {
      await page.setViewportSize({ width, height: 740 });
      const wrong = await page.locator(".row.keys, .row.inline").evaluateAll(rows => rows.flatMap(row => {
        const first = row.firstElementChild!.getBoundingClientRect();
        return [...row.children].filter(button => {
          const box = button.getBoundingClientRect();
          return Math.abs(box.width - first.width) > 1 || Math.abs(box.height - first.height) > 1 || button.scrollWidth > button.clientWidth + 1 ||
            [...button.children].some(part => {
              const inner = part.getBoundingClientRect();
              return Math.abs(inner.top + inner.height / 2 - box.top - box.height / 2) > 1 || inner.left < box.left || inner.right > box.right;
            });
        }).map(button => button.outerHTML.slice(0, 200));
      }));
      expect(wrong, `${width}px`).toEqual([]);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
    }
  });

  test("CLI-229 three buttons have the same room for their texts when the pictures are broken", async ({ page }) => {
    const server = new ChatServer("en");
    const row = [{ text: "Refresh", icon: "r", icon_only: true }, { text: "پسندیدن", icon: "r", icon_only: true }, { text: "Help" }];
    setIcons(server, { r: file("lucide-refresh-cw") }, [row]);
    await openIcons(page, server);
    await shown(page, 2);
    await page.evaluate(() => document.fonts.ready);
    const widths = async () => {
      const all = [];
      for (const width of [320, 1280]) {
        await page.setViewportSize({ width, height: 740 });
        all.push(await page.locator(".row.inline").evaluate(el => el.clientWidth));
      }
      return all;
    };
    const before = await widths();
    server.messages[4] = { ...server.messages[4]!, icons: { r: "<svg><path" }, version: 50 };
    server.live(server.messages[4]);
    await shown(page, 0);
    await expect(page.locator(".row.inline button")).toHaveText(["Refresh", "پسندیدن", "Help"]);
    expect(await widths()).toEqual(before);
    for (const width of [320, 1280]) {
      await page.setViewportSize({ width, height: 740 });
      expect(await page.locator(".row.inline button").evaluateAll(buttons => buttons.map(button => {
        const range = document.createRange();
        range.selectNodeContents(button);
        return new Set(Array.from(range.getClientRects(), rect => rect.top)).size;
      }))).toEqual([1, 1, 1]);
    }
  });
});

test.describe("a bad icon", () => {
  test("CLI-234 broken SVGs, a path and an unknown key show the text, also alone, and a press reaches the bot", async ({ page }) => {
    const bad: Record<string, string> = { cut: file("lucide-refresh-cw").slice(0, 300), html: "<div><p>hi</p></div>", open: '<svg viewBox="0 0 24 24"><g></svg>',
      other: '<svg xmlns="http://www.w3.org/1999/xhtml"></svg>', empty: "<" };
    const server = iconServer(bad, { icon_only: true });
    const keys = server.messages[4]!.inline_keyboard as object[][];
    keys.push(["icons/refresh.svg", "missing", "constructor"].map(name => ({ text: name, icon: name, icon_only: true, callback_data: name })),
      [{ text: "__proto__", icon: "__proto__", icon_only: true, callback_data: "__proto__" }]);
    const lines = warnings(page), pressed: string[] = [];
    await page.route("**/api/bots/4/callbacks", route => {
      pressed.push(route.request().postDataJSON().data);
      return route.fulfill({ json: { id: "cb" } });
    });
    await openIcons(page, server);
    const names = [...Object.keys(bad), "icons/refresh.svg", "missing", "constructor", "__proto__"];
    await expect(page.locator(".row.inline button")).toHaveText(names);
    await expect(page.locator(".button-icon")).toHaveCount(0);
    await key(page, "cut").click();
    await expect.poll(() => pressed).toEqual(["cut"]);
    await expect(page.locator(".toast, .error:not(:empty)")).toHaveCount(0);
    await expect.poll(() => lines.filter(line => line.includes("button")).length).toBe(Object.keys(bad).length);
  });

  test("CLI-234 one line in the console for a broken SVG on ten buttons, drawn five times", async ({ page }) => {
    const server = new ChatServer("en");
    setIcons(server, { r: svg("<g>") }, Array.from({ length: 10 }, (_, i) => [{ text: `Key ${i}`, icon: "r" }]));
    const lines = warnings(page);
    await openIcons(page, server);
    for (let i = 0; i < 5; i++) {
      server.botWrites(`more ${i}`);
      await expect(page.locator(".messages")).toContainText(`more ${i}`);
    }
    const ours = lines.filter(line => /Key \d/.test(line));
    expect(ours).toHaveLength(1);
    expect(ours[0]).toMatch(/icon.*"Key 0".*[a-z]{4}/);
  });
});

test.describe("hostile files", () => {
  let server: Server, port = 0, hits: string[] = [];
  test.beforeAll(async () => {
    server = createServer((request, response) => { hits.push(request.url!); response.writeHead(200, { "Access-Control-Allow-Origin": "*" }).end("x"); });
    await new Promise<void>(resolve => server.listen(0, "localhost", resolve));
    port = (server.address() as AddressInfo).port;
  });
  test.afterAll(() => { server.close(); });
  test.beforeEach(() => { hits = []; });

  const active = (run: string): Record<string, string> => ({
    script: svg(`<script>${run}</script><script href="data:text/javascript,${run}"/>${green}`),
    onload: svg(`<g onload="${run}">${green}</g><path d="M0 0" onclick="${run}" ONERROR="${run}"/>`, `viewBox="0 0 24 24" onload="${run}"`),
    foreign: svg(`<foreignObject width="24" height="24"><body xmlns="http://www.w3.org/1999/xhtml"><img src="x" onerror="${run}"/><iframe src="javascript:${run}"/></body></foreignObject>${green}`),
    html: svg(`<h:script xmlns:h="http://www.w3.org/1999/xhtml">${run}</h:script><h:img xmlns:h="http://www.w3.org/1999/xhtml" src="x" onerror="${run}"/>${green}`),
    link: svg(`<a href="javascript:${run}" xlink:href="javascript:${run}">${green}</a>`, 'viewBox="0 0 24 24" xmlns:xlink="http://www.w3.org/1999/xlink"'),
    animate: svg(`<a>${green}<animate attributeName="href" values="javascript:${run}"/><set attributeName="xlink:href" to="javascript:${run}"/></a><g><set attributeName="onclick" to="${run}"/>${green}</g>`),
    entityText: svg(`<title>&lt;script&gt;${run}&lt;/script&gt;</title>${green}`),
    svgImage: svg(`<image width="24" height="24" href="data:image/svg+xml,${encodeURIComponent(svg(`<script>${run}</script>`))}"/>${green}`),
  });
  const outside = (host: string): Record<string, string> => {
    const xlink = 'viewBox="0 0 24 24" xmlns:xlink="http://www.w3.org/1999/xlink"';
    const all: Record<string, string> = {
      imageHref: svg(`<image width="24" height="24" href="${host}/a"/><image width="9" height="9" xlink:href="${host}/b"/>${green}`, xlink),
      useHref: svg(`<use href="${host}/c#a"/><use xlink:href="/api/me#a"/><use href="file:///etc/passwd#a"/>${green}`, xlink),
      plainUrl: svg(`<path fill="url(${host}/d#a)" d="M0 0h1v1z"/><g style="mask:url('${host}/e#a');filter:url(//${host.slice(7)}/f#a)"/>${green}`),
      cssUrl: svg(`<style>.a{fill:url(${host}/g#a)} .b{background:url(${host}/h);cursor:url("${host}/i"),auto;mask-image:image-set("${host}/j" 1x)}</style><g class="a b"/>${green}`),
      cssEscape: svg(`<style>.a{fill:\\75 rl(${host}/k#a);--x:\\75 rl(${host}/l);background:var(--x)}</style><path class="a" fill="\\75 rl(${host}/m#a)" d="M0 0h1"/>${green}`),
      cssImport: svg(`<style>@import "${host}/n";@import url(${host}/o);@font-face{font-family:F;src:url(${host}/p)}.a{font-family:F}</style><text class="a">x</text>${green}`),
      base: svg(`<g xml:base="${host}/q/"><use href="#z"/></g>${green}`),
      feImage: svg(`<filter id="f"><feImage href="${host}/r"/></filter><path filter="url(#f)" d="M0 0h1"/>${green}`),
      sheet: `<?xml-stylesheet href="${host}/s" type="text/css"?>` + svg(green),
      sheetInside: svg(`<?xml-stylesheet href="${host}/t"?>${green}<!-- ${host}/u -->`),
      dtd: `<!DOCTYPE svg SYSTEM "${host}/v">` + svg(green),
      animateUrl: svg(`<path d="M0 0h1"><set attributeName="fill" to="url(${host}/w#a)"/><animate attributeName="mask" values="url(${host}/x#a);none" dur="1s"/></path>${green}`),
    };
    return all;
  };

  async function arm(page: Page) {
    await page.addInitScript(() => { (window as any).ran = []; window.alert = () => (window as any).ran.push("alert"); });
    const requests: string[] = [];
    page.on("request", request => { if (!/^(data|blob):|localhost:4173\/(?!api\/me#)/.test(request.url())) requests.push(request.url()); });
    return requests;
  }
  const run = "(top.ran||parent.ran||ran).push(1)";

  test("SEC-20 active content never runs, is not in the page or the written text, and the shape beside it shows", async ({ page }) => {
    await arm(page);
    const files = active(run);
    await openIcons(page, iconServer(files));
    await shown(page, Object.keys(files).length);
    for (const name of Object.keys(files)) {
      const text = await written(key(page, name));
      expect(text, name).not.toMatch(/script|foreignObject|\son\w+\s*=|"on|javascript|xhtml|ran|svg\+xml/i);
      expect(count(await pixels(page, key(page, name).locator("img")), greenRgb), name).toBeGreaterThan(300);
    }
    expect(await page.evaluate(() => document.querySelectorAll(".inline svg, .inline script, .inline path, .inline style, .inline iframe").length)).toBe(0);
    expect(await page.evaluate(() => (window as any).ran)).toEqual([]);
  });

  test("SEC-20 no outside address is asked for or stays in the written text", async ({ page }) => {
    const requests = await arm(page), host = `http://localhost:${port}`;
    expect(await (await page.request.get(host + "/control")).text()).toBe("x");
    expect(hits).toEqual(["/control"]);
    const files = outside(host);
    await openIcons(page, iconServer(files));
    await shown(page, Object.keys(files).length);
    for (const name of Object.keys(files)) {
      const text = await written(key(page, name));
      expect(text, name).not.toMatch(new RegExp(`:${port}|/api/me|file:|@import|@font-face|xml-stylesheet|xml:base|DOCTYPE`));
      expect(count(await pixels(page, key(page, name).locator("img")), greenRgb), name).toBeGreaterThan(250);
    }
    await page.waitForTimeout(500);
    expect(hits).toEqual(["/control"]);
    expect(requests).toEqual([]);
  });

  test("SEC-20 the second wall: the same files with no cleaning still run nothing and ask for nothing", async ({ page }) => {
    const requests = await arm(page);
    await openIcons(page, iconServer({ ok: svg(green) }));
    await shown(page, 1);
    const files = [...Object.values(active(run)), ...Object.values(outside(`http://localhost:${port}`))];
    await page.evaluate(async files => {
      const list = document.querySelector(".messages")!;
      await Promise.all(files.map(text => new Promise(resolve => {
        const image = document.createElement("img");
        image.className = "button-icon";
        image.onload = image.onerror = resolve;
        image.src = "data:image/svg+xml," + encodeURIComponent(text);
        list.append(image);
      })));
    }, files);
    await page.waitForTimeout(500);
    expect(await page.evaluate(() => (window as any).ran)).toEqual([]);
    expect(hits).toEqual([]);
    expect(requests).toEqual([]);
  });

  test("SEC-20 the same class and id in two SVGs and in the page do not meet", async ({ page }) => {
    const one = (colour: string) => svg(`<style>.a{fill:url(#b)}</style><linearGradient id="b"><stop stop-color="${colour}"/></linearGradient><path class="a" d="M0 0h24v24H0z"/>`);
    await openIcons(page, iconServer({ one: one("#00a050"), two: one("#f00") }));
    await shown(page, 2);
    await page.evaluate(() => document.body.append(Object.assign(document.createElement("i"), { id: "b", className: "a" })));
    expect(count(await pixels(page, key(page, "one").locator("img")), greenRgb)).toBeGreaterThan(300);
    expect(count(await pixels(page, key(page, "two").locator("img")), red)).toBeGreaterThan(300);
    expect(await page.evaluate(() => getComputedStyle(document.getElementById("b")!).fill)).not.toContain("url");
  });

  test("SEC-21 entities, copies of copies, circles and huge drawings are refused at once, and the chat answers a press", async ({ page }) => {
    const levels = (next: (i: number) => string) => Array.from({ length: 30 }, (_, i) => next(i)).join("");
    const entity = Array.from({ length: 9 }, (_, i) => `<!ENTITY e${i + 1} "${`&e${i};`.repeat(10)}">`).join("");
    const bombs: Record<string, string> = {
      laughs: `<!DOCTYPE svg [<!ENTITY e0 "lol">${entity}]>` + svg(`<text>&e9;</text>${green}`),
      fileEntity: `<!DOCTYPE svg [<!ENTITY x SYSTEM "file:///etc/passwd">]>` + svg(`<text>&x;</text>${green}`),
      parameter: `<!DOCTYPE svg [<!ENTITY % p SYSTEM "http://localhost:${port}/dtd"> %p;]>` + svg(green),
      copies: svg(`<defs><path id="u0" d="M0 0h1v1z"/>${levels(i => `<g id="u${i + 1}"><use href="#u${i}"/><use href="#u${i}"/></g>`)}</defs><use href="#u30"/>${green}`),
      masks: svg(`<style>${levels(i => `.m${i}{mask:url(#k${i})}`)}</style><mask id="k0"><path fill="#fff" d="M0 0h9v9z"/></mask>` +
        `${levels(i => `<mask id="k${i + 1}"><path class="m${i}" d="M0 0h9v9z"/><path class="m${i}" d="M0 0h9v9z"/></mask>`)}<path mask="url(#k30)" d="M0 0h9v9z"/>${green}`),
      circle: svg(`<g id="g"><use href="#g"/></g>${green}`),
      twoCircles: svg(`<pattern id="p" width="1" height="1"><rect fill="url(#q)" width="9" height="9"/></pattern><pattern id="q" width="1" height="1"><rect fill="url(#p)" width="9" height="9"/></pattern><rect fill="url(#p)" width="9" height="9"/>`),
      many: svg("<path d='M0 0h1'/>".repeat(20000)),
      deep: svg("<g>".repeat(4000) + green + "</g>".repeat(4000)),
      markers: svg(`<marker id="m">${"<path d='M0 0h1'/>".repeat(50)}</marker><path marker-mid="url(#m)" d="M0 0${"h1".repeat(5000)}"/>`),
      inherited: svg(`<pattern id="p" width="1" height="1">${"<path d='M0 0h1'/>".repeat(100)}</pattern><g fill="url(#p)">${"<path d='M0 0h1v1z'/>".repeat(1000)}</g>`),
    };
    const requests = await arm(page);
    await page.route("**/api/bots/4/callbacks", route => route.fulfill({ json: { id: "cb" } }));
    const server = iconServer({ ...bombs, usual: svg(
      `<defs>${[1, 2, 3, 4, 5].map(i => `<linearGradient id="g${i}"><stop stop-color="#00a050"/><stop offset="1" stop-color="#00a050"/></linearGradient>`).join("")}` +
      `<symbol id="s"><path d="M0 0h1v1z"/></symbol></defs>${Array.from({ length: 40 }, (_, i) => `<path fill="url(#g${i % 5 + 1})" d="M0 0h24v24H0z"/>`).join("")}` +
      `${'<use href="#s"/>'.repeat(20)}`) });
    await page.addInitScript(() => {
      const parse = DOMParser.prototype.parseFromString;
      (window as any).slow = 0;
      addEventListener("DOMContentLoaded", () => {
        let last = performance.now();
        setInterval(() => { const now = performance.now(); (window as any).slow = Math.max((window as any).slow, now - last); last = now; }, 20);
      });
      DOMParser.prototype.parseFromString = function (text, type) {
        if (/<!ENTITY/.test(text)) (window as any).ran.push("parsed an entity");
        return parse.call(this, text, type);
      };
    });
    await openIcons(page, server);
    await expect(key(page, "usual").locator("img")).toBeVisible();
    await shown(page, 1);
    for (const name of Object.keys(bombs)) await expect(key(page, name)).toHaveText(name);
    const press = page.waitForRequest("**/api/bots/4/callbacks", { timeout: 1000 });
    await key(page, "copies").click();
    await press;
    expect(await page.evaluate(() => (window as any).slow), "the longest time the page did not answer, in ms").toBeLessThan(1000);
    expect(await page.evaluate(() => (window as any).ran)).toEqual([]);
    expect(hits).toEqual([]);
    expect(requests).toEqual([]);
  });
});

test.describe("prepared once", () => {
  const twelve = Object.fromEntries(Array.from({ length: 12 }, (_, i) => [`k${i}`, svg(`<circle cx="12" cy="12" r="${i + 1}"/>`)]));
  const countCleanings = (page: Page) => page.addInitScript(() => {
    const parse = DOMParser.prototype.parseFromString;
    (window as any).cleanings = 0;
    DOMParser.prototype.parseFromString = function (text, type) {
      if (type === "image/svg+xml") (window as any).cleanings++;
      return parse.call(this, text, type);
    };
  });
  const cleanings = (page: Page) => page.evaluate(() => (window as any).cleanings);
  // CLI-55: an installed app goes from one chat to another with no new load of the page.
  const standalone = (page: Page) => page.evaluate(() => {
    const match = window.matchMedia.bind(window);
    window.matchMedia = query => query === "(display-mode: standalone)" ? match("all") : match(query);
  });
  const navigate = (page: Page, path: string) => page.evaluate(path => {
    history.pushState(null, "", path);
    window.dispatchEvent(new PopStateEvent("popstate"));
  }, path);

  test("CLI-235 a hundred buttons sharing one file clean it once", async ({ page }) => {
    const server = new ChatServer("en");
    const rows = Array.from({ length: 20 }, (_, row) =>
      Array.from({ length: 5 }, (_, col) => ({ icon: "r", text: String(row * 5 + col) })));
    setIcons(server, { r: file("lucide-refresh-cw") }, rows);
    await countCleanings(page);
    await openIcons(page, server);
    await shown(page, 100);
    expect(await cleanings(page)).toBe(1);
  });

  test("CLI-235 a hundred messages with the same twelve icons clean each one once", async ({ page }) => {
    const server = new ChatServer("en");
    setIcons(server, twelve, [0, 3, 6, 9].map(from => [0, 1, 2].map(i => ({ text: `k${from + i}`, icon: `k${from + i}` }))));
    const sample = server.messages[4]!;
    server.messages.push(...Array.from({ length: 94 }, (_, i) => ({ ...sample, id: i + 7, version: i + 7 })));
    await countCleanings(page);
    await openIcons(page, server, "en", "light", ".messages li"); // Message 5 is on an older page.
    await standalone(page);
    await shown(page, 50 * 12);
    await page.locator(".scroller > button").click();
    await expect.poll(() => page.locator(".messages .button-icon").count()).toBeGreaterThan(90 * 12);
    server.botWrites("one more");
    await expect(page.locator(".messages")).toContainText("one more");
    await navigate(page, "/@pcbot");
    await expect(page.locator(".messages")).toContainText("/start");
    await navigate(page, "/@mofidbot");
    await expect.poll(() => page.locator(".messages .button-icon").count()).toBeGreaterThan(90 * 12);
    await page.evaluate(() => { document.documentElement.dataset.theme = "dark"; });
    await page.waitForTimeout(300);
    expect(await cleanings(page)).toBe(12);
  });

  test("CLI-235 two open chats without a network: every icon shows, in the new theme's colour", async ({ page }) => {
    const icons = { r: svg('<path d="M0 0h24v24H0z"/>') };
    const server = iconServer(icons);
    await page.route("**/api/bots/5/messages*", route => route.fulfill({ json: { pinned: null, oldest: 1, messages: [{ id: 1, version: 1, from: "bot", text: "PC",
      date: "2026-12-03T16:10:00Z", icons, inline_keyboard: [[{ text: "pc", icon: "r", callback_data: "pc" }]] }] } }));
    await openIcons(page, server);
    await shown(page, 1);
    await standalone(page);
    await navigate(page, "/@pcbot");
    await expect(key(page, "pc").locator("img")).toBeVisible();
    await page.context().setOffline(true);
    await page.route("**/api/**", route => route.abort("internetdisconnected"));
    await page.evaluate(() => { document.documentElement.dataset.theme = "dark"; });
    for (const [path, name] of [["/@mofidbot", "r"], ["/@pcbot", "pc"]] as const) {
      await navigate(page, path);
      const text = await textColour(key(page, name));
      await expect.poll(async () => count(await pixels(page, key(page, name).locator("img")), text), path).toBeGreaterThan(300);
    }
  });

  test("CLI-235 what is kept stays under its limit, the oldest leaves first, and an end drops all", async ({ page }) => {
    await openIcons(page, iconServer({ r: svg(green) }));
    const kept = await page.evaluate(async () => {
      const name = "/svgIcons.js";
      const module = await import(name).catch(() => null);
      if (!module) return null;
      const draw = (i: number) => `<svg viewBox="0 0 24 24"><path d="M0 0h${i}v9z"/></svg>`;
      const icons = new module.SvgIcons(6000);
      const sizes = [];
      let all = true;
      for (let i = 0; i < 60; i++) {
        icons.get(draw(0), "red", false);
        all &&= !!await icons.get(draw(i), "rgb(1, 2, 3)", false).ready;
        sizes.push(icons.size);
      }
      const before = icons.has(draw(0)) && !icons.has(draw(1)) && icons.has(draw(59));
      icons.clear();
      return { all, under: Math.max(...sizes) <= 6000, before, after: icons.size };
    });
    expect(kept).toEqual({ all: true, under: true, before: true, after: 0 });
  });

  test("CLI-235 a logout drops every drawing and nothing is in a store of the browser", async ({ page }) => {
    await page.addInitScript(() => {
      const clear = Map.prototype.clear;
      (window as any).dropped = 0;
      Map.prototype.clear = function () {
        if ([...this.keys()].some(key => typeof key === "string" && key.startsWith("<svg"))) (window as any).dropped++;
        return clear.call(this);
      };
    });
    await page.route("**/api/logout", route => route.fulfill({ status: 204 }));
    await openIcons(page, iconServer({ r: svg(green) }));
    await shown(page, 1);
    const stored = await page.evaluate(async () => JSON.stringify([{ ...localStorage }, { ...sessionStorage }, await caches.keys()]));
    expect(stored).not.toMatch(/<svg|svg\+xml|button-icons/);
    await page.locator("header.bot details.menu.user summary").click();
    await page.getByRole("button", { name: "Log out" }).click();
    await expect.poll(() => page.evaluate(() => (window as any).dropped)).toBe(1);
  });
});

test("CLI-236 an icon that moves stands still when the visitor asks for reduced motion, and moves again after", async ({ page }) => {
  const icons = {
    timed: svg('<rect width="12" height="24" fill="#00a050"><animateTransform attributeName="transform" type="translate" values="0;12;0" dur="1s" repeatCount="indefinite"/></rect>'),
    styled: svg('<style>@keyframes go { 50% { transform: translateX(12px) } } .a { animation: go 1s infinite; fill: #00a050 }</style><rect class="a" width="12" height="24"/>'),
  };
  await openIcons(page, iconServer(icons));
  await shown(page, 2);
  const see = async (name: string) => JSON.stringify((await pixels(page, key(page, name).locator("img"))).data);
  const moves = async (name: string) => {
    // A media change replaces the still image once the moving one has loaded.
    await expect.poll(async () => /animateTransform|@keyframes/.test(await written(key(page, name)))).toBe(true);
    const first = await see(name);
    await expect.poll(async () => await see(name) !== first, { message: `${name} moves`, intervals: [150] }).toBe(true);
  };
  for (const name of Object.keys(icons)) await moves(name);
  await page.emulateMedia({ reducedMotion: "reduce" });
  for (const name of Object.keys(icons)) {
    await expect.poll(async () => /animateTransform|@keyframes/.test(await written(key(page, name)))).toBe(false);
    await page.waitForTimeout(200);
    const first = await see(name);
    for (let i = 0; i < 3; i++) {
      await page.waitForTimeout(170);
      expect(await see(name), name).toBe(first);
    }
    expect(count(await pixels(page, key(page, name).locator("img")), greenRgb), name).toBeGreaterThan(150);
  }
  await page.emulateMedia({ reducedMotion: "no-preference" });
  for (const name of Object.keys(icons)) await moves(name);
});

for (const lang of ["en", "fa"] as const) for (const theme of ["light", "dark"]) {
  test(`CLI-184 CLI-229 SVG chat icon centres, equal cells and direction (${lang}, ${theme})`, async ({ page }) => {
    await sampleServer(lang).attach(page, false);
    await page.context().addCookies([{ name: "live", value: "1", url: "http://localhost:4173" }]);
    await page.addInitScript(({ lang, theme }) => {
      localStorage.setItem("dalan.lang", lang);
      localStorage.setItem("dalan.theme", theme);
    }, { lang, theme });
    await page.goto("/@mofidbot");
    await expect(page.locator(".button-icon")).toHaveCount(sampleIcons);
    await page.evaluate(() => document.fonts.ready);
    for (const [width, height] of [[320, 740], [390, 844], [740, 360], [1280, 900]]) {
      await page.setViewportSize({ width, height });
      const issues = await page.locator(".row.keys, .row.inline").evaluateAll(rows => {
        const errors: string[] = [];
        for (const row of rows) {
          const first = row.firstElementChild!.getBoundingClientRect();
          for (const button of row.children) {
            const box = button.getBoundingClientRect();
            const check = (ok: boolean, what: string) => { if (!ok) errors.push(what + " " + button.outerHTML); };
            check(Math.abs(box.width - first.width) <= 1 && Math.abs(box.height - first.height) <= 1, "equal");
            check(button.scrollWidth <= button.clientWidth + 1, "overflow");
            const icon = button.querySelector(".button-icon");
            if (!icon) continue;
            const glyph = icon.getBoundingClientRect(), style = getComputedStyle(icon);
            check(Math.abs(glyph.top + glyph.height / 2 - box.top - box.height / 2) <= 1, "centre");
            check(style.transform === "none", "mirror");
            const label = button.querySelector(".button-label");
            check(glyph.width === (label ? 20 : 24), "size");
            if (!label) continue;
            const text = label.getBoundingClientRect();
            const range = document.createRange();
            range.selectNodeContents(label);
            check(new Set(Array.from(range.getClientRects(), part => part.top)).size === 1, "short label wraps");
            check(Math.abs(text.top + text.height / 2 - box.top - box.height / 2) <= 1, "label centre");
            const gap = /[آ-ی]/.test(label.textContent!) ? glyph.left - text.right : text.left - glyph.right;
            check(Math.abs(gap - 8) <= 1, "start");
          }
        }
        return errors;
      });
      expect(issues, String(width)).toEqual([]);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
    }
    await page.emulateMedia({ forcedColors: "active" });
    await expect(page.locator(".inline .button-icon").first()).toBeVisible();
  });
}
