// Rules: CLI-40, CLI-173
// The tunnel 404 page: one approved local picture; the address page and the bot page both use it.
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const source = (name: string) => readFileSync(new URL(`../src/${name}`, import.meta.url), "utf8");

test("CLI-40 uses the approved local tunnel image and localized accessible digits", () => {
  const tunnel = source("tunnel.ts");
  assert.match(tunnel, /image\.alt = code/);
  const texts = source("i18n.ts");
  assert.match(texts, /notFoundCode: "۴۰۴"/);
  assert.match(texts, /notFoundCode: "404"/);
  assert.match(tunnel, /createElement\("img"\)/);
  assert.match(tunnel, /image\.src = "\/dalan-tunnel\.webp"/);
  assert.doesNotMatch(tunnel, /createElementNS|https?:\/\//);
  const image = readFileSync(new URL("../public/dalan-tunnel.webp", import.meta.url));
  assert.equal(image.toString("ascii", 0, 4), "RIFF");
  assert.equal(image.toString("ascii", 8, 12), "WEBP");
  assert.equal(createHash("sha256").update(image).digest("hex"), "3974de91c902de7ae9b248ad9ab1d33c6537e13ac21aa846ab59394916c5217a");
});

test("CLI-40 the not-found page of an address shows the tunnel and a home button", () => {
  const pub = source("public.ts");
  assert.match(pub, /case "notFound":\n\s*body\.append\(notFoundSection\(t, context\.go\)\)/);
  assert.match(pub, /tunnel\(t\("notFoundCode"\)\),[\s\S]*?go\("\/"\)/);
});

test("CLI-173 a bot name that is not found is the same page, not an error line", () => {
  const chat = source("chat.ts");
  assert.match(chat, /code === "bot_not_found"\) header\.element\.parentElement\?\.replaceChildren\(header\.element, notFoundSection\(t, app\.go, "botNotFound"\)\)/);
});
