// Rules: CLI-40, CLI-173
// The tunnel 404 page: one picture, drawn in code; the address page and the bot page both use it.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const source = (name: string) => readFileSync(new URL(`../src/${name}`, import.meta.url), "utf8");

test("CLI-40 the picture is a tunnel with 404 in the digits of the page language and no image file", () => {
  const tunnel = source("tunnel.ts");
  assert.match(tunnel, /code\)\);/);
  const texts = source("i18n.ts");
  assert.match(texts, /notFoundCode: "۴۰۴"/);
  assert.match(texts, /notFoundCode: "404"/);
  assert.match(tunnel, /createElementNS/);
  assert.doesNotMatch(tunnel, /<img|\.png|\.jpg|https?:\/\/(?!www\.w3\.org)/);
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

test("CLI-40 the closed tunnel has shaded arches, a door and a reflected mint light", () => {
  const tunnel = source("tunnel.ts");
  assert.match(tunnel, /linearGradient/);
  assert.match(tunnel, /arch-surface/);
  assert.match(tunnel, /floor-reflection/);
  assert.match(tunnel, /closed-door/);
  assert.match(tunnel, /currentColor/);
  const css = readFileSync(new URL("../public/app.css", import.meta.url), "utf8");
  assert.match(css, /\.not-found\s*\{[^}]*radial-gradient/);
  assert.match(css, /\.not-found\s+button\.primary\s*\{[^}]*border-radius/);
});
